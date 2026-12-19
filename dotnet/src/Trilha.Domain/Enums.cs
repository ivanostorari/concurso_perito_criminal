// =====================================================================================================
// Enums.cs — Listas fixas de valores do domínio
// -----------------------------------------------------------------------------------------------------
// Gravados no banco e enviados no JSON como TEXTO ("Aluno", "Publicado"...), nunca como número:
// assim reordenar os valores aqui não corrompe dados antigos. Mesmos valores de app/models.py.
// O app MAUI reaproveita este arquivo (referência ao projeto Trilha.Domain).
// =====================================================================================================
namespace Trilha.Domain;

/// <summary>Perfil de acesso. Admin não pode ser escolhido no cadastro público.</summary>
public enum Papel { Aluno, Professor, Admin }

/// <summary>Ciclo de vida do curso: só Publicado aparece no catálogo e aceita matrícula.</summary>
public enum StatusCurso { Rascunho, Publicado, Arquivado }

/// <summary>Video exige VideoUrl; Texto usa só o campo Conteudo.</summary>
public enum TipoAula { Video, Texto }

/// <summary>Quiz é formativo (gabarito sempre); Simulado tem tempo-limite e gabarito restrito (RN-04).</summary>
public enum TipoQuestionario { Quiz, Simulado }

/// <summary>EmAndamento → Finalizada (enviada no prazo) ou Expirada (passou do prazo, nota 0).</summary>
public enum StatusTentativa { EmAndamento, Finalizada, Expirada }
