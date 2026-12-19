// =====================================================================================================
// Dtos.cs — Contrato JSON da API (entrada e saída)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Records *Entrada: validados por DataAnnotations antes de chegar ao controller (erro → 422).
//   Records *Saida/*Resumo/*Detalhe: o que a API devolve; o método estático De(entidade) faz a conversão.
//   O Program.cs serializa em snake_case, então "NotaMinima" vira "nota_minima" — igual à API Python.
// QUANDO MEXER AQUI: mudou um campo? Atualize também python/app/schemas.py e mobile/.../Models/Dtos.cs.
// =====================================================================================================
using System.ComponentModel.DataAnnotations;
using Trilha.Domain;

namespace Trilha.Api;

// DTOs de entrada/saída. O JSON é serializado em snake_case (ver Program.cs),
// o que deixa o contrato idêntico ao da versão Python.

// ---------------------------------------------------------------- Auth
public sealed class RegistroEntrada : IValidatableObject
{
    [Required, StringLength(120, MinimumLength = 2)] public string Nome { get; init; } = "";
    [Required, EmailAddress, StringLength(180)] public string Email { get; init; } = "";
    [Required, StringLength(128, MinimumLength = 8)] public string Senha { get; init; } = "";
    public Papel Papel { get; init; } = Papel.Aluno;

    public IEnumerable<ValidationResult> Validate(ValidationContext _)
    {
        if (Papel == Papel.Admin)
            yield return new ValidationResult("Não é possível se cadastrar como Admin", [nameof(Papel)]);
    }
}

public sealed class EsqueciSenhaEntrada
{
    [Required, EmailAddress] public string Email { get; init; } = "";
}

public sealed class RedefinirSenhaEntrada
{
    [Required, StringLength(200, MinimumLength = 20)] public string Token { get; init; } = "";
    [Required, MaxLength(128)] public string NovaSenha { get; init; } = "";
}

public sealed class AlterarSenhaEntrada
{
    [Required] public string SenhaAtual { get; init; } = "";
    [Required, MaxLength(128)] public string NovaSenha { get; init; } = "";
}

public sealed record MensagemSaida(string Mensagem);

public sealed class ExcluirContaEntrada
{
    [Required, MaxLength(128)] public string Senha { get; init; } = "";
}

public sealed class LoginEntrada
{
    [Required, EmailAddress] public string Email { get; init; } = "";
    [Required] public string Senha { get; init; } = "";
}

public sealed record UsuarioSaida(int Id, string Nome, string Email, Papel Papel)
{
    public static UsuarioSaida De(Usuario u) => new(u.Id, u.Nome, u.Email, u.Papel);
}

public sealed record TokenSaida(string AccessToken, string TokenType, DateTime ExpiraEm, UsuarioSaida Usuario);

// ---------------------------------------------------------------- Cursos
public sealed class CursoEntrada
{
    [Required, StringLength(160, MinimumLength = 3)] public string Titulo { get; init; } = "";
    public string Descricao { get; init; } = "";
    [Required, StringLength(60, MinimumLength = 2)] public string Categoria { get; init; } = "";
    [Range(0, 2000)] public int CargaHoraria { get; init; }
}

public sealed class ModuloEntrada
{
    [Required, StringLength(160, MinimumLength = 2)] public string Titulo { get; init; } = "";
    [Range(1, int.MaxValue)] public int Ordem { get; init; } = 1;
}

public sealed class AulaEntrada : IValidatableObject
{
    [Required, StringLength(160, MinimumLength = 2)] public string Titulo { get; init; } = "";
    public TipoAula Tipo { get; init; } = TipoAula.Video;
    [Url] public string? VideoUrl { get; init; }
    public string Conteudo { get; init; } = "";
    [Range(0, int.MaxValue)] public int DuracaoMinutos { get; init; }
    [Range(1, int.MaxValue)] public int Ordem { get; init; } = 1;

    public IEnumerable<ValidationResult> Validate(ValidationContext _)
    {
        if (Tipo == TipoAula.Video && string.IsNullOrWhiteSpace(VideoUrl))
            yield return new ValidationResult("Aula do tipo Video exige video_url", [nameof(VideoUrl)]);
    }
}

public sealed record AulaResumo(int Id, string Titulo, TipoAula Tipo, int DuracaoMinutos, int Ordem)
{
    public static AulaResumo De(Aula a) => new(a.Id, a.Titulo, a.Tipo, a.DuracaoMinutos, a.Ordem);
}

public sealed record AulaDetalhe(int Id, int ModuloId, string Titulo, TipoAula Tipo, string? VideoUrl, string Conteudo, int DuracaoMinutos, int Ordem)
{
    public static AulaDetalhe De(Aula a) => new(a.Id, a.ModuloId, a.Titulo, a.Tipo, a.VideoUrl, a.Conteudo, a.DuracaoMinutos, a.Ordem);
}

public sealed record ModuloSaida(int Id, string Titulo, int Ordem, IReadOnlyList<AulaResumo> Aulas)
{
    public static ModuloSaida De(Modulo m) =>
        new(m.Id, m.Titulo, m.Ordem, m.Aulas.OrderBy(a => a.Ordem).Select(AulaResumo.De).ToList());
}

public sealed record CursoResumo(int Id, string Titulo, string Descricao, string Categoria, int CargaHoraria, StatusCurso Status, int ProfessorId)
{
    public static CursoResumo De(Curso c) => new(c.Id, c.Titulo, c.Descricao, c.Categoria, c.CargaHoraria, c.Status, c.ProfessorId);
}

public sealed record CursoDetalhe(
    int Id, string Titulo, string Descricao, string Categoria, int CargaHoraria, StatusCurso Status, int ProfessorId,
    IReadOnlyList<ModuloSaida> Modulos, int TotalAulas)
{
    public static CursoDetalhe De(Curso c) => new(
        c.Id, c.Titulo, c.Descricao, c.Categoria, c.CargaHoraria, c.Status, c.ProfessorId,
        c.Modulos.OrderBy(m => m.Ordem).Select(ModuloSaida.De).ToList(), c.Aulas.Count());
}

// ---------------------------------------------------------------- Materiais
public sealed record MaterialSaida(int Id, int CursoId, int? AulaId, string Titulo, string NomeOriginal, long TamanhoBytes, DateTime EnviadoEm)
{
    public static MaterialSaida De(Material m) => new(m.Id, m.CursoId, m.AulaId, m.Titulo, m.NomeOriginal, m.TamanhoBytes, m.EnviadoEm);
}

// ---------------------------------------------------------------- Matrícula
public sealed record MatriculaSaida(int Id, CursoResumo Curso, DateTime MatriculadoEm, DateTime? ConcluidoEm, int AulasConcluidas, int TotalAulas, int Progresso, int MinutosEstudados, IReadOnlyList<int> AulasConcluidasIds);

// ---------------------------------------------------------------- Pomodoro
public sealed record SessaoAberta(int Id, DateTime IniciadaEm, DateTime TerminaEm);

/// <summary>Situação do aluno numa aula: quanto já estudou, quanto falta e o ciclo em andamento.</summary>
public sealed record EstadoEstudo(
    int AulaId, int MinutosEstudados, int MinimoMinutos, int FaltamMinutos, bool PodeConcluir,
    int CiclosCompletos, int FocoMinutos, int ProximaPausaMinutos, SessaoAberta? SessaoAberta);

// ---------------------------------------------------------------- Questionários
public sealed class QuestaoEntrada : IValidatableObject
{
    [Required, MinLength(3)] public string Enunciado { get; init; } = "";
    [Required, MinLength(2), MaxLength(6)] public List<string> Alternativas { get; init; } = [];
    [Range(0, int.MaxValue)] public int IndiceCorreto { get; init; }
    public string Explicacao { get; init; } = "";

    public IEnumerable<ValidationResult> Validate(ValidationContext _)
    {
        if (IndiceCorreto >= Alternativas.Count)
            yield return new ValidationResult("indice_correto fora do intervalo de alternativas", [nameof(IndiceCorreto)]);
    }
}

public sealed class QuestionarioEntrada : IValidatableObject
{
    [Required, StringLength(160, MinimumLength = 3)] public string Titulo { get; init; } = "";
    public TipoQuestionario Tipo { get; init; } = TipoQuestionario.Quiz;
    [Range(0, 100)] public double NotaMinima { get; init; } = 70;
    [Range(1, 20)] public int MaxTentativas { get; init; } = 3;
    [Range(1, 600)] public int? TempoLimiteMinutos { get; init; }
    public bool ObrigatorioParaCertificado { get; init; } = true;
    [Required, MinLength(1)] public List<QuestaoEntrada> Questoes { get; init; } = [];

    // Cada QuestaoEntrada da lista é validada pelo próprio pipeline do MVC (que percorre coleções)
    public IEnumerable<ValidationResult> Validate(ValidationContext _)
    {
        if (Tipo == TipoQuestionario.Simulado && TempoLimiteMinutos is null)
            yield return new ValidationResult("Simulado exige tempo_limite_minutos", [nameof(TempoLimiteMinutos)]);
    }
}

public sealed record QuestionarioResumo(int Id, string Titulo, TipoQuestionario Tipo, double NotaMinima, int MaxTentativas, int? TempoLimiteMinutos, bool ObrigatorioParaCertificado)
{
    public static QuestionarioResumo De(Questionario q) =>
        new(q.Id, q.Titulo, q.Tipo, q.NotaMinima, q.MaxTentativas, q.TempoLimiteMinutos, q.ObrigatorioParaCertificado);
}

/// <summary>Questão SEM o gabarito — é o que o aluno recebe ao iniciar a tentativa.</summary>
public sealed record QuestaoParaAluno(int Id, string Enunciado, IReadOnlyList<string> Alternativas);

public sealed record TentativaIniciada(int TentativaId, QuestionarioResumo Questionario, DateTime IniciadaEm, DateTime? ExpiraEm, IReadOnlyList<QuestaoParaAluno> Questoes);

public sealed class EnvioRespostas
{
    /// <summary>questao_id → índice da alternativa escolhida</summary>
    public Dictionary<int, int> Respostas { get; init; } = [];
}

public sealed record CorrecaoQuestao(int QuestaoId, int? Escolhida, int Correta, bool Acertou, string Explicacao);

public sealed record ResultadoTentativa(int TentativaId, StatusTentativa Status, int Acertos, int Total, double Nota, bool Aprovado, IReadOnlyList<CorrecaoQuestao> Correcao);

public sealed record TentativaSaida(int Id, StatusTentativa Status, DateTime IniciadaEm, DateTime? FinalizadaEm, int Acertos, double Nota)
{
    public static TentativaSaida De(Tentativa t) => new(t.Id, t.Status, t.IniciadaEm, t.FinalizadaEm, t.Acertos, t.Nota);
}

// ---------------------------------------------------------------- Fórum
public sealed class TopicoEntrada
{
    [Required, StringLength(200, MinimumLength = 5)] public string Titulo { get; init; } = "";
    [Required, MinLength(5)] public string Conteudo { get; init; } = "";
    public int? AulaId { get; init; }
}

public sealed class RespostaEntrada
{
    [Required, MinLength(2)] public string Conteudo { get; init; } = "";
}

public sealed record RespostaSaida(int Id, UsuarioSaida Autor, string Conteudo, bool EhSolucao, DateTime CriadoEm)
{
    public static RespostaSaida De(Resposta r) => new(r.Id, UsuarioSaida.De(r.Autor!), r.Conteudo, r.EhSolucao, r.CriadoEm);
}

public sealed record TopicoResumo(int Id, int CursoId, int? AulaId, string Titulo, UsuarioSaida Autor, bool Resolvido, DateTime CriadoEm, int TotalRespostas);

public sealed record TopicoDetalhe(
    int Id, int CursoId, int? AulaId, string Titulo, UsuarioSaida Autor, bool Resolvido, DateTime CriadoEm, int TotalRespostas,
    string Conteudo, IReadOnlyList<RespostaSaida> Respostas)
{
    public static TopicoDetalhe De(Topico t) => new(
        t.Id, t.CursoId, t.AulaId, t.Titulo, UsuarioSaida.De(t.Autor!), t.Resolvido, t.CriadoEm, t.Respostas.Count,
        t.Conteudo, t.Respostas.OrderBy(r => r.CriadoEm).Select(RespostaSaida.De).ToList());
}

// ---------------------------------------------------------------- Certificado
public sealed record CertificadoSaida(string Codigo, string NomeAluno, string TituloCurso, int CargaHoraria, double? NotaFinal, DateTime EmitidoEm)
{
    public static CertificadoSaida De(Certificado c) => new(c.Codigo, c.NomeAluno, c.TituloCurso, c.CargaHoraria, c.NotaFinal, c.EmitidoEm);
}

// ---------------------------------------------------------------- Painel do professor
public sealed record DesempenhoQuestionario(int QuestionarioId, string Titulo, TipoQuestionario Tipo, int Tentativas, double? MediaNota, double? TaxaAprovacao);

public sealed record AlunoNoPainel(int AlunoId, string Nome, int Progresso, bool Concluido, int MinutosFoco);

public sealed record PainelCurso(
    int CursoId, string Titulo, int Matriculados, int Concluintes, double ProgressoMedio, int CertificadosEmitidos,
    int TopicosSemResposta, IReadOnlyList<DesempenhoQuestionario> Questionarios, IReadOnlyList<AlunoNoPainel> Alunos);
