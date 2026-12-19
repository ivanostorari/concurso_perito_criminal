// =====================================================================================================
// Excecoes.cs — Exceções de domínio
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Os serviços não conhecem HTTP: quando algo dá errado lançam uma destas exceções, e o
//   TratadorErrosDominio (Trilha.Api/Infra) as converte em resposta { "detail": "mensagem" } com o
//   código HTTP de cada classe. Mesmo comportamento da API Python (app/errors.py).
//
//   | Exceção                    | HTTP | Quando usar                                         |
//   |----------------------------|------|-----------------------------------------------------|
//   | NaoAutenticadoException    | 401  | E-mail ou senha errados no login                     |
//   | AcessoNegadoException      | 403  | Logado, mas sem permissão para esta ação             |
//   | NaoEncontradoException     | 404  | O recurso não existe (ou não deve ser revelado)      |
//   | ConflitoException          | 409  | Duplicidade (e-mail já cadastrado, já matriculado)   |
//   | RegraVioladaException      | 422  | Uma regra de negócio impede a ação                   |
//
// QUANDO MEXER AQUI
//   Novo código HTTP: crie outra classe herdando de ErroDominioException. A mensagem vai direto para o
//   usuário, então escreva em português claro.
// =====================================================================================================
namespace Trilha.Domain;

/// <summary>Base das exceções de domínio. O tratador da API traduz <see cref="StatusCode"/> em resposta HTTP.</summary>
public abstract class ErroDominioException(string mensagem, int statusCode) : Exception(mensagem)
{
    public int StatusCode { get; } = statusCode;
}

/// <summary>Credenciais erradas no login. HTTP 401.</summary>
public sealed class NaoAutenticadoException(string mensagem) : ErroDominioException(mensagem, 401);

/// <summary>Usuário autenticado, mas sem permissão. HTTP 403.</summary>
public sealed class AcessoNegadoException(string mensagem) : ErroDominioException(mensagem, 403);

/// <summary>Recurso inexistente ou que não deve ser revelado (ex.: curso em rascunho). HTTP 404.</summary>
public sealed class NaoEncontradoException(string mensagem) : ErroDominioException(mensagem, 404);

/// <summary>A ação criaria uma duplicidade. HTTP 409.</summary>
public sealed class ConflitoException(string mensagem) : ErroDominioException(mensagem, 409);

/// <summary>Uma regra de negócio impede a operação (ex.: limite de tentativas). HTTP 422.</summary>
public sealed class RegraVioladaException(string mensagem) : ErroDominioException(mensagem, 422);
