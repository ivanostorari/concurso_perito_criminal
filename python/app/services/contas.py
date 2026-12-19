"""Cadastro e login de usuários.

O QUE FAZ
    - ``registrar``: cria a conta (e-mail único, senha validada pela RN-08) e devolve o token de sessão.
    - ``autenticar``: confere e-mail e senha e devolve o token de sessão.
    - ``emitir_sessao``: monta a resposta padrão com o token JWT e os dados do usuário.

    Troca e redefinição de senha ficam em ``senhas.py``.

QUANDO MEXER AQUI
    Para pedir mais dados no cadastro (ex.: CPF, telefone): adicione a coluna em ``models.Usuario``,
    o campo em ``schemas.RegistroEntrada`` e grave-o em ``registrar``.
"""
from sqlalchemy import select
from sqlalchemy.orm import Session

from app.config import settings
from app.errors import ConflitoError, NaoAutenticadoError
from app.models import Usuario
from app.schemas import RegistroEntrada, TokenSaida, UsuarioSaida
from app.security import criar_token, gerar_hash_senha, verificar_senha
from app.services.senhas import garantir_senha_valida


def normalizar_email(email: str) -> str:
    """E-mails são gravados e buscados sempre em minúsculas e sem espaços nas pontas."""
    return email.strip().lower()


def emitir_sessao(usuario: Usuario) -> TokenSaida:
    """Gera o token JWT do usuário (com a versão atual da senha) e a resposta enviada ao app."""
    token, expira = criar_token(usuario.id, usuario.papel.value, usuario.versao_token)
    return TokenSaida(access_token=token, expira_em=expira, usuario=UsuarioSaida.model_validate(usuario))


def registrar(db: Session, dados: RegistroEntrada) -> TokenSaida:
    """Cria a conta e já devolve a sessão (o usuário entra direto, sem novo login)."""
    email = normalizar_email(dados.email)
    garantir_senha_valida(dados.senha, email)
    if db.scalar(select(Usuario.id).where(Usuario.email == email)):
        raise ConflitoError("E-mail já cadastrado")
    usuario = Usuario(
        nome=dados.nome.strip(),
        email=email,
        senha_hash=gerar_hash_senha(dados.senha),
        papel=dados.papel,
        aviso_privacidade_versao=settings.aviso_privacidade_versao,
    )
    db.add(usuario)
    db.commit()
    db.refresh(usuario)
    return emitir_sessao(usuario)


def autenticar(db: Session, email: str, senha: str) -> TokenSaida:
    """Login. A mesma mensagem para e-mail inexistente e senha errada: não revela quais e-mails existem."""
    usuario = db.scalar(select(Usuario).where(Usuario.email == normalizar_email(email)))
    if usuario is None or not verificar_senha(senha, usuario.senha_hash):
        raise NaoAutenticadoError("E-mail ou senha inválidos")
    return emitir_sessao(usuario)
