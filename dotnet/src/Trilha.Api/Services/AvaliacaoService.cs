// =====================================================================================================
// AvaliacaoService.cs — Quizzes e simulados (RN-02, RN-03, RN-04)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   IniciarAsync → entrega as questões SEM gabarito (retoma a tentativa aberta, se ainda no prazo).
//   EnviarAsync  → corrige e grava a nota; fora do prazo a tentativa vira Expirada com nota 0.
//                  O gabarito só volta se a RN-04 permitir.
//   | Tipo     | Tempo-limite | Gabarito após enviar                       |
//   |----------|--------------|--------------------------------------------|
//   | Quiz     | opcional     | sempre                                     |
//   | Simulado | obrigatório  | só se aprovado ou sem tentativas restantes |
// Espelho de python/app/services/avaliacao.py. Fórmulas: Trilha.Domain/Regras.cs.
// =====================================================================================================
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trilha.Api.Infra;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Services;

/// <summary>Quizzes e simulados: criação, início de tentativa, envio e correção.</summary>
public sealed class AvaliacaoService(TrilhaDbContext db, AcessoService acesso, IOptions<TrilhaOptions> opcoes)
{
    private readonly int _tolerancia = opcoes.Value.ToleranciaEnvioSegundos;

    public async Task<Questionario> ObterAsync(int id) =>
        await db.Questionarios
            .Include(q => q.Curso)
            .Include(q => q.Questoes.OrderBy(x => x.Ordem))
            .FirstOrDefaultAsync(q => q.Id == id)
        ?? throw new NaoEncontradoException("Questionário não encontrado");

    public async Task<Questionario> CriarAsync(Usuario professor, Curso curso, QuestionarioEntrada dados)
    {
        AcessoService.GarantirGestor(professor, curso);
        var q = new Questionario
        {
            CursoId = curso.Id,
            Titulo = dados.Titulo,
            Tipo = dados.Tipo,
            NotaMinima = dados.NotaMinima,
            MaxTentativas = dados.MaxTentativas,
            TempoLimiteMinutos = dados.TempoLimiteMinutos,
            ObrigatorioParaCertificado = dados.ObrigatorioParaCertificado,
            Questoes = dados.Questoes.Select((x, i) => new Questao
            {
                Enunciado = x.Enunciado,
                Alternativas = x.Alternativas,
                IndiceCorreto = x.IndiceCorreto,
                Explicacao = x.Explicacao,
                Ordem = i + 1,
            }).ToList(),
        };
        db.Questionarios.Add(q);
        await db.SaveChangesAsync();
        return q;
    }

    private Task<int> TentativasUsadasAsync(int questionarioId, int alunoId) =>
        db.Tentativas.CountAsync(t => t.QuestionarioId == questionarioId && t.AlunoId == alunoId);

    /// <summary>Marca como Expirada (nota 0) se a tentativa aberta passou do prazo + tolerância.</summary>
    private bool ExpirarSeVencida(Tentativa t, Questionario q)
    {
        if (t.Status != StatusTentativa.EmAndamento) return false;
        if (Regras.EnvioDentroDoPrazo(t.IniciadaEm, q.TempoLimiteMinutos, DateTime.UtcNow, _tolerancia)) return false;
        t.Status = StatusTentativa.Expirada;
        t.FinalizadaEm = DateTime.UtcNow;
        t.Nota = 0;
        t.Acertos = 0;
        return true;
    }

    private static TentativaIniciada MontarIniciada(Tentativa t, Questionario q) => new(
        t.Id,
        QuestionarioResumo.De(q),
        t.IniciadaEm,
        Regras.PrazoFinal(t.IniciadaEm, q.TempoLimiteMinutos),
        q.Questoes.Select(x => new QuestaoParaAluno(x.Id, x.Enunciado, x.Alternativas)).ToList());

    public async Task<TentativaIniciada> IniciarAsync(Usuario aluno, Questionario q)
    {
        await acesso.GarantirMatriculaAsync(aluno, q.CursoId);

        // Se já existe tentativa aberta e no prazo, retoma em vez de gastar outra
        var aberta = await db.Tentativas.FirstOrDefaultAsync(t =>
            t.QuestionarioId == q.Id && t.AlunoId == aluno.Id && t.Status == StatusTentativa.EmAndamento);
        if (aberta is not null)
        {
            if (!ExpirarSeVencida(aberta, q)) return MontarIniciada(aberta, q);
            await db.SaveChangesAsync();
        }

        if (await TentativasUsadasAsync(q.Id, aluno.Id) >= q.MaxTentativas)
            throw new RegraVioladaException($"Limite de {q.MaxTentativas} tentativas atingido");

        var nova = new Tentativa { QuestionarioId = q.Id, AlunoId = aluno.Id };
        db.Tentativas.Add(nova);
        await db.SaveChangesAsync();
        return MontarIniciada(nova, q);
    }

    public async Task<ResultadoTentativa> EnviarAsync(Usuario aluno, int tentativaId, Dictionary<int, int> respostas)
    {
        var t = await db.Tentativas.FindAsync(tentativaId) ?? throw new NaoEncontradoException("Tentativa não encontrada");
        if (t.AlunoId != aluno.Id) throw new AcessoNegadoException("Esta tentativa pertence a outro aluno");
        if (t.Status != StatusTentativa.EmAndamento) throw new RegraVioladaException("Esta tentativa já foi encerrada");

        var q = await ObterAsync(t.QuestionarioId);
        var gabarito = q.Questoes.Select(x => new Regras.QuestaoGabarito(x.Id, x.IndiceCorreto, x.Explicacao)).ToList();

        Regras.ResultadoCorrecao resultado;
        if (ExpirarSeVencida(t, q))
        {
            resultado = Regras.Corrigir(gabarito, new Dictionary<int, int>()); // nada é aproveitado
        }
        else
        {
            resultado = Regras.Corrigir(gabarito, respostas);
            t.Status = StatusTentativa.Finalizada;
            t.FinalizadaEm = DateTime.UtcNow;
            t.Respostas = respostas;
            t.Acertos = resultado.Acertos;
            t.Nota = resultado.Nota;
        }
        await db.SaveChangesAsync();

        var aprovado = t.Status == StatusTentativa.Finalizada && t.Nota >= q.NotaMinima;
        var revelar = Regras.PodeRevelarGabarito(
            q.Tipo == TipoQuestionario.Simulado, aprovado, await TentativasUsadasAsync(q.Id, aluno.Id), q.MaxTentativas);

        List<CorrecaoQuestao> correcao = revelar
            ? resultado.Itens.Select(i => new CorrecaoQuestao(i.QuestaoId, i.Escolhida, i.Correta, i.Acertou, i.Explicacao)).ToList()
            : [];
        return new ResultadoTentativa(t.Id, t.Status, t.Acertos, resultado.Total, t.Nota, aprovado, correcao);
    }

    public async Task<double?> MelhorNotaAsync(int questionarioId, int alunoId) =>
        await db.Tentativas
            .Where(t => t.QuestionarioId == questionarioId && t.AlunoId == alunoId && t.Status == StatusTentativa.Finalizada)
            .MaxAsync(t => (double?)t.Nota);

    public Task<List<Tentativa>> MinhasAsync(Usuario aluno, int questionarioId) =>
        db.Tentativas
            .Where(t => t.QuestionarioId == questionarioId && t.AlunoId == aluno.Id)
            .OrderByDescending(t => t.IniciadaEm)
            .ToListAsync();
}
