// =====================================================================================================
// Dtos.cs — Contrato da API do lado do app (records)
// -----------------------------------------------------------------------------------------------------
// Mesmos campos de python/app/schemas.py e dotnet/src/Trilha.Api/Dtos.cs. O ApiClient converte
// snake_case ↔ PascalCase sozinho. Enums vêm do projeto Trilha.Domain (compartilhado com a API C#).
// QUANDO MEXER AQUI: campo novo na API → acrescente aqui; campos que o app não usa podem ficar de fora.
// =====================================================================================================
using Trilha.Domain;

namespace Trilha.Mobile.Models;

// Espelho do contrato da API (/api/v1). O JSON vem em snake_case; o ApiClient converte.
// Os enums (Papel, TipoAula, TipoQuestionario, StatusTentativa...) vêm do próprio Trilha.Domain.

public sealed record UsuarioDto(int Id, string Nome, string Email, Papel Papel)
{
    public bool EhProfessor => Papel is Papel.Professor or Papel.Admin;
}

public sealed record TokenDto(string AccessToken, string TokenType, DateTimeOffset ExpiraEm, UsuarioDto Usuario);

public sealed record LoginEntrada(string Email, string Senha);

public sealed record RegistroEntrada(string Nome, string Email, string Senha, Papel Papel);
public sealed record EsqueciSenhaEntrada(string Email);
public sealed record RedefinirSenhaEntrada(string Token, string NovaSenha);
public sealed record AlterarSenhaEntrada(string SenhaAtual, string NovaSenha);
public sealed record MensagemDto(string Mensagem);

// ---------------------------------------------------------------- Cursos
public sealed record CursoResumoDto(int Id, string Titulo, string Descricao, string Categoria, int CargaHoraria, StatusCurso Status, int ProfessorId)
{
    public override string ToString() => Titulo; // o Picker do painel mostra o título
}

public sealed record AulaResumoDto(int Id, string Titulo, TipoAula Tipo, int DuracaoMinutos, int Ordem);

public sealed record ModuloDto(int Id, string Titulo, int Ordem, List<AulaResumoDto> Aulas);

public sealed record CursoDetalheDto(
    int Id, string Titulo, string Descricao, string Categoria, int CargaHoraria, StatusCurso Status, int ProfessorId,
    List<ModuloDto> Modulos, int TotalAulas);

public sealed record AulaDetalheDto(int Id, int ModuloId, string Titulo, TipoAula Tipo, string? VideoUrl, string Conteudo, int DuracaoMinutos, int Ordem);

public sealed record MatriculaDto(
    int Id, CursoResumoDto Curso, DateTime MatriculadoEm, DateTime? ConcluidoEm,
    int AulasConcluidas, int TotalAulas, int Progresso, int MinutosEstudados, List<int> AulasConcluidasIds)
{
    public double ProgressoFracao => Progresso / 100.0;
    public string Resumo => $"{AulasConcluidas} de {TotalAulas} aulas · {MinutosEstudados} min de foco";
}

// ---------------------------------------------------------------- Pomodoro
public sealed record SessaoAbertaDto(int Id, DateTimeOffset IniciadaEm, DateTimeOffset TerminaEm);

public sealed record EstadoEstudoDto(
    int AulaId, int MinutosEstudados, int MinimoMinutos, int FaltamMinutos, bool PodeConcluir,
    int CiclosCompletos, int FocoMinutos, int ProximaPausaMinutos, SessaoAbertaDto? SessaoAberta);

// ---------------------------------------------------------------- Materiais
public sealed record MaterialDto(int Id, int CursoId, int? AulaId, string Titulo, string NomeOriginal, long TamanhoBytes, DateTime EnviadoEm)
{
    public string Detalhe => $"{NomeOriginal} · {Math.Max(1, TamanhoBytes / 1024)} KB";
}

// ---------------------------------------------------------------- Avaliações
public sealed record QuestionarioDto(int Id, string Titulo, TipoQuestionario Tipo, double NotaMinima, int MaxTentativas, int? TempoLimiteMinutos, bool ObrigatorioParaCertificado)
{
    public string Detalhe =>
        $"{Tipo} · mínimo {NotaMinima:0.##} · até {MaxTentativas} tentativas" +
        (TempoLimiteMinutos is { } t ? $" · {t} min" : "") +
        (ObrigatorioParaCertificado ? " · vale certificado" : "");
}

public sealed record QuestaoParaAlunoDto(int Id, string Enunciado, List<string> Alternativas);

public sealed record TentativaIniciadaDto(int TentativaId, QuestionarioDto Questionario, DateTimeOffset IniciadaEm, DateTimeOffset? ExpiraEm, List<QuestaoParaAlunoDto> Questoes);

public sealed record EnvioRespostas(Dictionary<int, int> Respostas);

public sealed record CorrecaoDto(int QuestaoId, int? Escolhida, int Correta, bool Acertou, string Explicacao);

public sealed record ResultadoDto(int TentativaId, StatusTentativa Status, int Acertos, int Total, double Nota, bool Aprovado, List<CorrecaoDto> Correcao);

public sealed record TentativaDto(int Id, StatusTentativa Status, DateTime IniciadaEm, DateTime? FinalizadaEm, int Acertos, double Nota);

// ---------------------------------------------------------------- Fórum
public sealed record TopicoResumoDto(int Id, int CursoId, int? AulaId, string Titulo, UsuarioDto Autor, bool Resolvido, DateTime CriadoEm, int TotalRespostas)
{
    public string Situacao => Resolvido ? "Resolvido" : TotalRespostas == 0 ? "Sem resposta" : $"{TotalRespostas} resposta(s)";
}

public sealed record RespostaDto(int Id, UsuarioDto Autor, string Conteudo, bool EhSolucao, DateTime CriadoEm);

public sealed record TopicoDetalheDto(
    int Id, int CursoId, int? AulaId, string Titulo, UsuarioDto Autor, bool Resolvido, DateTime CriadoEm, int TotalRespostas,
    string Conteudo, List<RespostaDto> Respostas);

public sealed record TopicoEntrada(string Titulo, string Conteudo, int? AulaId);

public sealed record RespostaEntrada(string Conteudo);

// ---------------------------------------------------------------- Certificado
public sealed record CertificadoDto(string Codigo, string NomeAluno, string TituloCurso, int CargaHoraria, double? NotaFinal, DateTime EmitidoEm);

// ---------------------------------------------------------------- Painel do professor
public sealed record DesempenhoDto(int QuestionarioId, string Titulo, TipoQuestionario Tipo, int Tentativas, double? MediaNota, double? TaxaAprovacao)
{
    public string Detalhe =>
        $"{Tentativas} tentativas · média {(MediaNota is { } m ? m.ToString("0.#") : "—")} · aprovação {(TaxaAprovacao is { } t ? t.ToString("0") + "%" : "—")}";
}

public sealed record AlunoPainelDto(int AlunoId, string Nome, int Progresso, bool Concluido, int MinutosFoco)
{
    public double ProgressoFracao => Progresso / 100.0;
    public string Detalhe => $"{Progresso}% · {MinutosFoco} min de foco";
}

public sealed record PainelDto(
    int CursoId, string Titulo, int Matriculados, int Concluintes, double ProgressoMedio, int CertificadosEmitidos,
    int TopicosSemResposta, List<DesempenhoDto> Questionarios, List<AlunoPainelDto> Alunos);
