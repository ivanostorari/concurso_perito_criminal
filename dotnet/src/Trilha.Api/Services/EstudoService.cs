// =====================================================================================================
// EstudoService.cs — Cronômetro Pomodoro por aula e tempo mínimo de estudo (RN-07)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   O tempo é medido pelo SERVIDOR: IniciarAsync grava o início do ciclo (25 min), o app só faz a contagem
//   regressiva a partir de termina_em, e FinalizarAsync credita os minutos reais (no máximo 25).
//   A aula só pode ser concluída com MinutosMinimosPorAula (20) creditados.
//   Regras: no máximo UM ciclo aberto por aluno; ciclo esquecido aberto é fechado sozinho.
// Espelho de python/app/services/estudo.py. Tempos em TrilhaOptions (Pomodoro*).
// =====================================================================================================
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trilha.Api.Infra;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Services;

/// <summary>
/// Cronômetro Pomodoro por aula e tempo mínimo de estudo (RN-07). Espelho de app/services/estudo.py.
/// O aluno inicia um ciclo de foco, o servidor grava o início; ao terminar (ou interromper) o servidor
/// credita os minutos reais, limitados ao ciclo. A aula só é concluída com o mínimo creditado.
/// </summary>
public sealed class EstudoService(TrilhaDbContext db, AcessoService acesso, IOptions<TrilhaOptions> opcoes)
{
    private readonly TrilhaOptions _op = opcoes.Value;

    private static void Fechar(SessaoEstudo s)
    {
        var fim = DateTime.UtcNow;
        s.FinalizadaEm = fim;
        s.MinutosCreditados = Regras.MinutosCreditados(s.IniciadaEm, fim, s.DuracaoPlanejadaMinutos);
    }

    private Task<SessaoEstudo?> AbertaAsync(int matriculaId) =>
        db.SessoesEstudo.FirstOrDefaultAsync(s => s.MatriculaId == matriculaId && s.FinalizadaEm == null);

    private bool Vencida(SessaoEstudo s) =>
        Regras.CicloVencido(s.IniciadaEm, s.DuracaoPlanejadaMinutos, DateTime.UtcNow, _op.ToleranciaEnvioSegundos);

    public Task<int> MinutosNaAulaAsync(int matriculaId, int aulaId) =>
        db.SessoesEstudo.Where(s => s.MatriculaId == matriculaId && s.AulaId == aulaId).SumAsync(s => s.MinutosCreditados);

    public Task<int> MinutosNaMatriculaAsync(int matriculaId) =>
        db.SessoesEstudo.Where(s => s.MatriculaId == matriculaId).SumAsync(s => s.MinutosCreditados);

    public async Task<EstadoEstudo> EstadoAsync(Matricula matricula, int aulaId)
    {
        var minutos = await MinutosNaAulaAsync(matricula.Id, aulaId);
        var minimo = _op.MinutosMinimosPorAula;
        var ciclos = await db.SessoesEstudo.CountAsync(s =>
            s.MatriculaId == matricula.Id && s.AulaId == aulaId && s.MinutosCreditados >= s.DuracaoPlanejadaMinutos);
        var aberta = await AbertaAsync(matricula.Id);
        var sessao = aberta is not null && aberta.AulaId == aulaId
            ? new SessaoAberta(aberta.Id, aberta.IniciadaEm, aberta.IniciadaEm.AddMinutes(aberta.DuracaoPlanejadaMinutos))
            : null;

        return new EstadoEstudo(
            aulaId, minutos, minimo, Math.Max(0, minimo - minutos), Regras.PendenciaEstudo(minutos, minimo) is null,
            ciclos, _op.PomodoroFocoMinutos,
            Regras.PausaSeguinte(ciclos, _op.PomodoroPausaCurtaMinutos, _op.PomodoroPausaLongaMinutos, _op.PomodoroCiclosAtePausaLonga),
            sessao);
    }

    public async Task<EstadoEstudo> ConsultarAsync(Usuario aluno, Aula aula)
    {
        var matricula = await acesso.GarantirMatriculaAsync(aluno, aula.Modulo!.CursoId);
        var aberta = await AbertaAsync(matricula.Id);
        if (aberta is not null && Vencida(aberta))
        {
            Fechar(aberta); // ciclo esquecido aberto: credita no máximo os minutos planejados
            await db.SaveChangesAsync();
        }
        return await EstadoAsync(matricula, aula.Id);
    }

    /// <summary>
    /// No máximo UM ciclo aberto por aluno. Iniciar de novo na mesma aula retoma o ciclo;
    /// iniciar em outra aula encerra o anterior (creditando o que foi feito) e abre um novo.
    /// </summary>
    public async Task<EstadoEstudo> IniciarAsync(Usuario aluno, Aula aula)
    {
        var matricula = await acesso.GarantirMatriculaAsync(aluno, aula.Modulo!.CursoId);
        var aberta = await AbertaAsync(matricula.Id);
        if (aberta is not null)
        {
            if (aberta.AulaId == aula.Id && !Vencida(aberta))
                return await EstadoAsync(matricula, aula.Id);
            Fechar(aberta);
        }

        db.SessoesEstudo.Add(new SessaoEstudo
        {
            MatriculaId = matricula.Id, AulaId = aula.Id, DuracaoPlanejadaMinutos = _op.PomodoroFocoMinutos,
        });
        await db.SaveChangesAsync();
        return await EstadoAsync(matricula, aula.Id);
    }

    public async Task<EstadoEstudo> FinalizarAsync(Usuario aluno, int sessaoId)
    {
        var sessao = await db.SessoesEstudo.Include(s => s.Matricula).FirstOrDefaultAsync(s => s.Id == sessaoId)
                     ?? throw new NaoEncontradoException("Ciclo de estudo não encontrado");
        if (sessao.Matricula!.AlunoId != aluno.Id) throw new AcessoNegadoException("Este ciclo pertence a outro aluno");
        if (sessao.FinalizadaEm is not null) throw new RegraVioladaException("Este ciclo já foi encerrado");

        Fechar(sessao);
        await db.SaveChangesAsync();
        return await EstadoAsync(sessao.Matricula, sessao.AulaId);
    }
}
