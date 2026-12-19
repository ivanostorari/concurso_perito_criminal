// =====================================================================================================
// PrivacidadeService.cs — Privacidade e direitos do titular (LGPD, Lei nº 13.709/2018)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   - Aviso: o aviso de privacidade em formato de dados (o app monta a tela a partir dele).
//   - ExportarAsync: cópia de tudo o que a plataforma guarda sobre o usuário (art. 18, II e V).
//   - ExcluirContaAsync: elimina a conta e os dados pessoais ligados a ela (art. 18, VI).
//
// O QUE A EXCLUSÃO FAZ
//   Apaga: conta, tokens de redefinição, matrículas (com progresso e sessões de estudo), tentativas,
//   certificados e as mensagens do usuário no fórum (os tópicos que ele abriu saem com as respostas).
//   Não apaga cursos: professor com cursos precisa transferi-los ou removê-los antes (409).
//
// QUANDO MEXER AQUI
//   Tabela nova com dado pessoal: inclua na exportação e na exclusão, atualize DadosTratados e
//   Trilha:AvisoPrivacidadeVersao. Equivalente a python/app/services/privacidade.py.
// =====================================================================================================
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trilha.Api.Infra;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Services;

public sealed class PrivacidadeService(TrilhaDbContext db, IOptions<TrilhaOptions> opcoes)
{
    private const string Contrato = "Execução de contrato (art. 7º, V)";

    private static readonly object[] DadosTratados =
    [
        new { dado = "Nome e e-mail", finalidade = "Identificar a conta e permitir o acesso", base_legal = Contrato },
        new { dado = "Senha", finalidade = "Autenticação. Guardamos só um código derivado (PBKDF2), nunca a senha", base_legal = Contrato },
        new { dado = "Matrículas, aulas concluídas, tempo de estudo, tentativas e notas", finalidade = "Acompanhar o progresso e emitir certificados", base_legal = Contrato },
        new { dado = "Mensagens no fórum", finalidade = "Tirar dúvidas entre alunos e professores do curso", base_legal = Contrato },
        new { dado = "Endereço IP e data dos acessos", finalidade = "Segurança e limite de tentativas de login",
              base_legal = "Legítimo interesse (art. 7º, IX) e Marco Civil da Internet, art. 15" },
    ];

    private static readonly object[] Direitos =
    [
        new { direito = "Acesso e portabilidade", como = "GET /api/v1/auth/meus-dados" },
        new { direito = "Correção", como = "Peça pelo canal de contato; a troca de senha é feita em POST /api/v1/auth/alterar-senha" },
        new { direito = "Eliminação", como = "DELETE /api/v1/auth/minha-conta" },
        new { direito = "Informação e reclamação", como = "Canal de contato abaixo; persistindo, a ANPD (gov.br/anpd)" },
    ];

    /// <summary>Aviso de privacidade. Público: quem ainda não tem conta precisa poder ler antes de se cadastrar.</summary>
    public object Aviso()
    {
        var o = opcoes.Value;
        return new
        {
            versao = o.AvisoPrivacidadeVersao,
            controlador = string.IsNullOrWhiteSpace(o.ControladorNome) ? "Não informado (configure Trilha:ControladorNome)" : o.ControladorNome,
            contato = string.IsNullOrWhiteSpace(o.ContatoPrivacidade) ? "Não informado (configure Trilha:ContatoPrivacidade)" : o.ContatoPrivacidade,
            dados_tratados = DadosTratados,
            dados_sensiveis = "A plataforma não pede nem trata dados pessoais sensíveis.",
            compartilhamento = "Os dados não são vendidos nem cedidos. Professores veem o progresso dos alunos dos próprios cursos.",
            retencao = "Enquanto a conta existir. Ao excluir a conta, os dados pessoais são apagados na hora.",
            direitos = Direitos,
        };
    }

    /// <summary>Tudo o que o banco guarda sobre o usuário. Nunca inclui o hash da senha nem tokens.</summary>
    public async Task<object> ExportarAsync(Usuario u)
    {
        var matriculas = await db.Matriculas.Include(m => m.Curso).Include(m => m.AulasConcluidas).Where(m => m.AlunoId == u.Id).ToListAsync();
        var ids = matriculas.Select(m => m.Id).ToList();
        var sessoes = await db.SessoesEstudo.Where(s => ids.Contains(s.MatriculaId)).ToListAsync();
        var certificados = await db.Certificados.Where(c => ids.Contains(c.MatriculaId)).ToListAsync();
        var tentativas = await db.Tentativas.Include(t => t.Questionario).Where(t => t.AlunoId == u.Id).ToListAsync();
        var topicos = await db.Topicos.Where(t => t.AutorId == u.Id).ToListAsync();
        var respostas = await db.Respostas.Where(r => r.AutorId == u.Id).ToListAsync();
        return new
        {
            gerado_em = DateTime.UtcNow,
            aviso_de_privacidade = opcoes.Value.AvisoPrivacidadeVersao,
            conta = new { id = u.Id, nome = u.Nome, email = u.Email, papel = u.Papel.ToString(), criada_em = u.CriadoEm,
                          aviso_de_privacidade_no_cadastro = u.AvisoPrivacidadeVersao },
            matriculas = matriculas.Select(m => new
            {
                curso = m.Curso!.Titulo, matriculado_em = m.MatriculadoEm, concluido_em = m.ConcluidoEm,
                aulas_concluidas = m.AulasConcluidas.Select(p => new { aula_id = p.AulaId, concluida_em = p.ConcluidaEm }),
            }),
            sessoes_de_estudo = sessoes.Select(s => new { aula_id = s.AulaId, iniciada_em = s.IniciadaEm, finalizada_em = s.FinalizadaEm, minutos_creditados = s.MinutosCreditados }),
            tentativas = tentativas.Select(t => new { questionario = t.Questionario!.Titulo, iniciada_em = t.IniciadaEm, status = t.Status.ToString(), respostas = t.Respostas, acertos = t.Acertos, nota = t.Nota }),
            certificados = certificados.Select(c => new { codigo = c.Codigo, curso = c.TituloCurso, emitido_em = c.EmitidoEm, nota_final = c.NotaFinal }),
            forum = new
            {
                topicos = topicos.Select(t => new { titulo = t.Titulo, conteudo = t.Conteudo, criado_em = t.CriadoEm }),
                respostas = respostas.Select(r => new { topico_id = r.TopicoId, conteudo = r.Conteudo, criado_em = r.CriadoEm }),
            },
        };
    }

    /// <summary>Elimina a conta. Pede a senha de novo: um token roubado não basta para apagar tudo.</summary>
    public async Task ExcluirContaAsync(Usuario u, string senha)
    {
        if (!HashSenha.Verificar(senha, u.SenhaHash))
            throw new RegraVioladaException("Senha incorreta");
        if (await db.Cursos.AnyAsync(c => c.ProfessorId == u.Id))
            throw new ConflitoException("Você é professor de cursos. Transfira ou remova os cursos antes de excluir a conta.");

        var ids = await db.Matriculas.Where(m => m.AlunoId == u.Id).Select(m => m.Id).ToListAsync();
        db.Certificados.RemoveRange(await db.Certificados.Where(c => ids.Contains(c.MatriculaId)).ToListAsync());
        db.SessoesEstudo.RemoveRange(await db.SessoesEstudo.Where(s => ids.Contains(s.MatriculaId)).ToListAsync());
        db.ProgressoAulas.RemoveRange(await db.ProgressoAulas.Where(p => ids.Contains(p.MatriculaId)).ToListAsync());
        db.Matriculas.RemoveRange(await db.Matriculas.Where(m => m.AlunoId == u.Id).ToListAsync());
        db.Respostas.RemoveRange(await db.Respostas.Where(r => r.AutorId == u.Id).ToListAsync());
        var topicos = await db.Topicos.Include(t => t.Respostas).Where(t => t.AutorId == u.Id).ToListAsync();
        db.Respostas.RemoveRange(topicos.SelectMany(t => t.Respostas));
        db.Topicos.RemoveRange(topicos);
        db.Tentativas.RemoveRange(await db.Tentativas.Where(t => t.AlunoId == u.Id).ToListAsync());
        db.TokensRedefinicao.RemoveRange(await db.TokensRedefinicao.Where(t => t.UsuarioId == u.Id).ToListAsync());
        db.Usuarios.Remove(u);
        await db.SaveChangesAsync(); // uma transação só: ou apaga tudo, ou nada
    }
}
