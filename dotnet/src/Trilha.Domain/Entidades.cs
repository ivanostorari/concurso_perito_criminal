// =====================================================================================================
// Entidades.cs — Entidades do domínio (= tabelas do banco)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Cada classe vira uma tabela pelo EF Core (mapeamento em Trilha.Infrastructure/TrilhaDbContext.cs).
//   Propriedades "Xxx?" de navegação (ex.: Curso.Professor) são preenchidas com Include(...).
//   Mesmo modelo da versão Python (app/models.py), 15 tabelas:
//
//     Usuario ─┬─ TokenRedefinicao                        (RN-08)
//              ├─ Curso ─┬─ Modulo ── Aula
//              │         ├─ Material (PDF)                (RN-06)
//              │         └─ Questionario ── Questao
//              ├─ Matricula ─┬─ ProgressoAula             (RN-01)
//              │             ├─ SessaoEstudo (Pomodoro)   (RN-07)
//              │             └─ Certificado               (RN-05)
//              ├─ Tentativa                               (RN-02/03/04)
//              └─ Topico ── Resposta (fórum)
//
//   Todas as datas são UTC (DateTime.UtcNow). Setters públicos simplificam o EF Core neste modelo didático.
//
// QUANDO MEXER AQUI
//   1. Altere a propriedade aqui. 2. Ajuste o TrilhaDbContext se precisar de índice/tamanho.
//   3. Faça o mesmo em python/app/models.py (paridade). 4. Gere uma migração ou recrie trilha.db.
// =====================================================================================================
namespace Trilha.Domain;

/// <summary>Conta de acesso. <see cref="Papel"/> define o que a pessoa pode fazer (ver AcessoService).</summary>
public class Usuario
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public string Email { get; set; } = "";
    public string SenhaHash { get; set; } = "";
    public Papel Papel { get; set; } = Papel.Aluno;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    /// <summary>Incrementada a cada troca de senha: tokens JWT emitidos antes deixam de valer.</summary>
    public int VersaoToken { get; set; }
    /// <summary>Versão do aviso de privacidade em vigor quando a conta foi criada (LGPD).</summary>
    public string? AvisoPrivacidadeVersao { get; set; }
}

/// <summary>Pedido de redefinição de senha. Só o HASH do token fica no banco.</summary>
public class TokenRedefinicao
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime ExpiraEm { get; set; }
    public DateTime? UsadoEm { get; set; }
}

/// <summary>Curso com módulos e aulas. Nasce em Rascunho; só entra no catálogo depois de publicado.</summary>
public class Curso
{
    public int Id { get; set; }
    public string Titulo { get; set; } = "";
    public string Descricao { get; set; } = "";
    public string Categoria { get; set; } = "";
    public int CargaHoraria { get; set; }
    public StatusCurso Status { get; set; } = StatusCurso.Rascunho;
    public int ProfessorId { get; set; }
    public Usuario? Professor { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public List<Modulo> Modulos { get; set; } = [];
    public List<Material> Materiais { get; set; } = [];
    public List<Questionario> Questionarios { get; set; } = [];

    public IEnumerable<Aula> Aulas => Modulos.SelectMany(m => m.Aulas);
}

/// <summary>Agrupamento de aulas dentro do curso, ordenado por <see cref="Ordem"/>.</summary>
public class Modulo
{
    public int Id { get; set; }
    public int CursoId { get; set; }
    public Curso? Curso { get; set; }
    public string Titulo { get; set; } = "";
    public int Ordem { get; set; } = 1;
    public List<Aula> Aulas { get; set; } = [];
}

/// <summary>Videoaula ou aula de texto. Só pode ser concluída com 20 min de Pomodoro (RN-07).</summary>
public class Aula
{
    public int Id { get; set; }
    public int ModuloId { get; set; }
    public Modulo? Modulo { get; set; }
    public string Titulo { get; set; } = "";
    public TipoAula Tipo { get; set; } = TipoAula.Video;
    public string? VideoUrl { get; set; }
    public string Conteudo { get; set; } = "";
    public int DuracaoMinutos { get; set; }
    public int Ordem { get; set; } = 1;
}

/// <summary>Material de apoio em PDF, vinculado ao curso e opcionalmente a uma aula.</summary>
public class Material
{
    public int Id { get; set; }
    public int CursoId { get; set; }
    public Curso? Curso { get; set; }
    public int? AulaId { get; set; }
    public string Titulo { get; set; } = "";
    public string NomeOriginal { get; set; } = "";
    /// <summary>Nome interno (GUID). Nunca usamos o nome enviado pelo usuário no disco.</summary>
    public string CaminhoArquivo { get; set; } = "";
    public long TamanhoBytes { get; set; }
    public DateTime EnviadoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>Vínculo aluno ↔ curso. Progresso, Pomodoro e certificado pendem da matrícula.</summary>
public class Matricula
{
    public int Id { get; set; }
    public int AlunoId { get; set; }
    public Usuario? Aluno { get; set; }
    public int CursoId { get; set; }
    public Curso? Curso { get; set; }
    public DateTime MatriculadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? ConcluidoEm { get; set; }
    public List<ProgressoAula> AulasConcluidas { get; set; } = [];
}

/// <summary>Registro de "aula concluída" (único por matrícula + aula).</summary>
public class ProgressoAula
{
    public int Id { get; set; }
    public int MatriculaId { get; set; }
    public int AulaId { get; set; }
    public DateTime ConcluidaEm { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Um ciclo de foco do Pomodoro numa aula. Início e fim são gravados pelo SERVIDOR,
/// então o aluno não consegue "inventar" minutos pelo navegador.
/// </summary>
public class SessaoEstudo
{
    public int Id { get; set; }
    public int MatriculaId { get; set; }
    public Matricula? Matricula { get; set; }
    public int AulaId { get; set; }
    public DateTime IniciadaEm { get; set; } = DateTime.UtcNow;
    public DateTime? FinalizadaEm { get; set; }
    public int DuracaoPlanejadaMinutos { get; set; }
    public int MinutosCreditados { get; set; }
}

/// <summary>Quiz (formativo) ou Simulado (com tempo-limite). Ver regras RN-02 a RN-04.</summary>
public class Questionario
{
    public int Id { get; set; }
    public int CursoId { get; set; }
    public Curso? Curso { get; set; }
    public string Titulo { get; set; } = "";
    public TipoQuestionario Tipo { get; set; } = TipoQuestionario.Quiz;
    public double NotaMinima { get; set; } = 70;
    public int MaxTentativas { get; set; } = 3;
    public int? TempoLimiteMinutos { get; set; }
    public bool ObrigatorioParaCertificado { get; set; } = true;
    public List<Questao> Questoes { get; set; } = [];
}

/// <summary>Questão de múltipla escolha; <see cref="IndiceCorreto"/> nunca é enviado ao aluno antes da correção.</summary>
public class Questao
{
    public int Id { get; set; }
    public int QuestionarioId { get; set; }
    public string Enunciado { get; set; } = "";
    public List<string> Alternativas { get; set; } = [];
    public int IndiceCorreto { get; set; }
    public string Explicacao { get; set; } = "";
    public int Ordem { get; set; } = 1;
}

/// <summary>Uma resolução de questionário por um aluno: EmAndamento → Finalizada ou Expirada.</summary>
public class Tentativa
{
    public int Id { get; set; }
    public int QuestionarioId { get; set; }
    public Questionario? Questionario { get; set; }
    public int AlunoId { get; set; }
    public DateTime IniciadaEm { get; set; } = DateTime.UtcNow;
    public DateTime? FinalizadaEm { get; set; }
    public StatusTentativa Status { get; set; } = StatusTentativa.EmAndamento;
    /// <summary>questao_id → índice escolhido (gravado como JSON).</summary>
    public Dictionary<int, int> Respostas { get; set; } = [];
    public int Acertos { get; set; }
    public double Nota { get; set; }
}

/// <summary>Dúvida aberta no fórum do curso (opcionalmente ligada a uma aula).</summary>
public class Topico
{
    public int Id { get; set; }
    public int CursoId { get; set; }
    public int? AulaId { get; set; }
    public int AutorId { get; set; }
    public Usuario? Autor { get; set; }
    public string Titulo { get; set; } = "";
    public string Conteudo { get; set; } = "";
    public bool Resolvido { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public List<Resposta> Respostas { get; set; } = [];
}

/// <summary>Resposta a um tópico; no máximo uma por tópico tem <see cref="EhSolucao"/> = true.</summary>
public class Resposta
{
    public int Id { get; set; }
    public int TopicoId { get; set; }
    public Topico? Topico { get; set; }
    public int AutorId { get; set; }
    public Usuario? Autor { get; set; }
    public string Conteudo { get; set; } = "";
    public bool EhSolucao { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>Documento imutável: nome, curso e carga horária são copiados no momento da emissão.</summary>
public class Certificado
{
    public int Id { get; set; }
    public int MatriculaId { get; set; }
    public Matricula? Matricula { get; set; }
    public string Codigo { get; set; } = "";
    public DateTime EmitidoEm { get; set; } = DateTime.UtcNow;
    public string NomeAluno { get; set; } = "";
    public string TituloCurso { get; set; } = "";
    public int CargaHoraria { get; set; }
    public double? NotaFinal { get; set; }
}
