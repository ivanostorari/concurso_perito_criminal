"""Exceções de domínio.

O QUE FAZ
    Os serviços (``app/services``) não conhecem HTTP: quando algo dá errado, lançam uma destas
    exceções. O tratador em ``main.py`` as converte em resposta JSON com o código HTTP da classe.

    | Exceção              | HTTP | Quando usar                                                   |
    |----------------------|------|---------------------------------------------------------------|
    | NaoAutenticadoError  | 401  | E-mail ou senha errados no login                              |
    | RegraVioladaError    | 422  | Uma regra de negócio impede a ação (ex.: limite de tentativas) |
    | NaoEncontradoError   | 404  | O recurso não existe (ou não pode ser visto por este usuário)  |
    | AcessoNegadoError    | 403  | Existe, mas este usuário não pode fazer isso                    |
    | ConflitoError        | 409  | Duplicidade (ex.: e-mail já cadastrado, já matriculado)        |

QUANDO MEXER AQUI
    Para um novo código HTTP, crie outra subclasse de ``ErroDominio`` com ``status_code``.
    A versão C# tem as mesmas classes em ``Trilha.Domain/Excecoes.cs``.
"""


class ErroDominio(Exception):
    """Base de todas as exceções de domínio. ``mensagem`` vai para o usuário: escreva em português claro."""

    status_code = 400

    def __init__(self, mensagem: str):
        super().__init__(mensagem)
        self.mensagem = mensagem


class NaoAutenticadoError(ErroDominio):
    """Credenciais erradas no login (401)."""

    status_code = 401


class RegraVioladaError(ErroDominio):
    """Uma regra de negócio impede a operação (ex.: limite de tentativas)."""

    status_code = 422


class NaoEncontradoError(ErroDominio):
    """O recurso não existe, ou existe mas não deve ser revelado (ex.: curso em rascunho)."""

    status_code = 404


class AcessoNegadoError(ErroDominio):
    """O usuário está autenticado, mas não tem permissão para esta ação."""

    status_code = 403


class ConflitoError(ErroDominio):
    """A ação criaria uma duplicidade."""

    status_code = 409
