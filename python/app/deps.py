"""Dependências do FastAPI (injetadas nos parâmetros das rotas).

O QUE FAZ
    | Tipo para usar na rota | O que entrega                                             | Sem token / token ruim |
    |------------------------|-----------------------------------------------------------|------------------------|
    | ``DbSession``          | Sessão do banco aberta para esta requisição               | —                      |
    | ``UsuarioAtual``       | O usuário logado                                          | 401                    |
    | ``UsuarioOpcional``    | O usuário logado, ou None                                 | None                   |
    | ``ProfessorOuAdmin``   | O usuário logado, garantindo papel Professor ou Admin     | 401 / 403              |

EXEMPLO
    @router.get("/algo")
    def minha_rota(db: DbSession, usuario: UsuarioAtual): ...

QUANDO MEXER AQUI
    Para restringir uma rota a outro conjunto de papéis, crie um alias como ``ProfessorOuAdmin``
    usando ``exigir_papel(...)``.
"""
from typing import Annotated

import jwt
from fastapi import Depends, HTTPException, status
from fastapi.security import HTTPAuthorizationCredentials, HTTPBearer
from sqlalchemy.orm import Session

from app.database import get_db
from app.models import Papel, Usuario
from app.security import decodificar_token

# auto_error=False: nós mesmos decidimos se a falta de token é erro (UsuarioAtual) ou não (UsuarioOpcional)
bearer = HTTPBearer(auto_error=False)

DbSession = Annotated[Session, Depends(get_db)]
Credenciais = Annotated[HTTPAuthorizationCredentials | None, Depends(bearer)]


def _usuario_do_token(db: Session, credenciais: HTTPAuthorizationCredentials | None) -> Usuario | None:
    """Lê o token do cabeçalho e devolve o usuário dono dele, ou None se algo não bater.

    Recusa (devolve None) quando:
      - não há token, ou a assinatura/expiração é inválida;
      - o usuário foi removido;
      - a senha foi trocada depois da emissão (claim ``ver`` diferente de ``versao_token``).
    """
    if credenciais is None:
        return None
    try:
        payload = decodificar_token(credenciais.credentials)
        usuario = db.get(Usuario, int(payload["sub"]))
    except (jwt.PyJWTError, KeyError, ValueError):
        return None
    if usuario is None or payload.get("ver", 0) != usuario.versao_token:
        return None
    return usuario


def usuario_atual(db: DbSession, credenciais: Credenciais) -> Usuario:
    """Exige login. Responde 401 com ``WWW-Authenticate: Bearer`` se não houver usuário válido."""
    usuario = _usuario_do_token(db, credenciais)
    if usuario is None:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="Token ausente ou inválido",
            headers={"WWW-Authenticate": "Bearer"},
        )
    return usuario


def usuario_opcional(db: DbSession, credenciais: Credenciais) -> Usuario | None:
    """Para rotas públicas que mostram mais coisas a quem está logado (ex.: rascunhos do professor)."""
    return _usuario_do_token(db, credenciais)


UsuarioAtual = Annotated[Usuario, Depends(usuario_atual)]
UsuarioOpcional = Annotated[Usuario | None, Depends(usuario_opcional)]


def exigir_papel(*papeis: Papel):
    """Fábrica de dependência: aceita o usuário logado só se o papel dele estiver em ``papeis``."""

    def _checar(usuario: UsuarioAtual) -> Usuario:
        if usuario.papel not in papeis:
            raise HTTPException(status.HTTP_403_FORBIDDEN, "Seu perfil não tem permissão para esta ação")
        return usuario

    return _checar


ProfessorOuAdmin = Annotated[Usuario, Depends(exigir_papel(Papel.PROFESSOR, Papel.ADMIN))]
