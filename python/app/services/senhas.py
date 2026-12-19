"""Troca de senha e redefinição por e-mail (RN-08).

O QUE FAZ
    - ``solicitar_redefinicao``: "Esqueci minha senha". Gera um token, guarda o hash e envia o link.
    - ``redefinir``: troca a senha usando o token recebido por e-mail.
    - ``alterar``: troca a senha de quem está logado (pede a senha atual).

DECISÕES DE SEGURANÇA
    - O token é aleatório (256 bits), vale 30 minutos e serve uma única vez.
    - No banco fica só o SHA-256 do token: quem tiver acesso ao banco não consegue usá-lo.
    - A resposta de "esqueci a senha" é sempre a mesma, exista ou não a conta (não revela e-mails).
    - No máximo um e-mail por minuto por conta (o sistema não vira ferramenta de spam).
    - Trocar ou redefinir a senha incrementa ``versao_token``: sessões abertas em outros aparelhos caem.

QUANDO MEXER AQUI
    Textos dos e-mails: funções ``_email_*`` no fim do arquivo. Tempos: ``config.py`` (``redefinicao_*``).
"""
import logging
import secrets
from datetime import timedelta

from sqlalchemy import select, update
from sqlalchemy.orm import Session

from app.config import settings
from app.errors import RegraVioladaError
from app.models import TokenRedefinicao, Usuario, agora
from app.security import gerar_hash_senha, verificar_senha
from app.services import email, regras

log = logging.getLogger("trilha.senhas")

MENSAGEM_PADRAO = (
    "Se houver uma conta com esse e-mail, enviamos um link para criar uma nova senha. "
    "Confira a caixa de entrada e o spam; o link vale por 30 minutos."
)
LINK_INVALIDO = "Link de redefinição inválido ou expirado. Peça um novo em “Esqueci minha senha”."


def garantir_senha_valida(senha: str, email_usuario: str) -> None:
    """Aplica a RN-08 e lança 422 com a mensagem da regra se a senha for fraca."""
    erro = regras.validar_senha(senha, email_usuario)
    if erro:
        raise RegraVioladaError(erro)


# ================================================================ Operações públicas
def solicitar_redefinicao(db: Session, email_informado: str) -> str:
    """Passo 1 do "Esqueci minha senha". Sempre devolve ``MENSAGEM_PADRAO``, aconteça o que acontecer."""
    usuario = db.scalar(select(Usuario).where(Usuario.email == email_informado.strip().lower()))
    if usuario is None:
        log.info("Pedido de redefinição para e-mail sem conta")
        return MENSAGEM_PADRAO

    if _pedido_recente(db, usuario.id):
        return MENSAGEM_PADRAO  # já mandamos um e-mail há menos de um minuto

    _invalidar_pendentes(db, usuario.id)  # só o link mais novo vale
    token = secrets.token_urlsafe(32)     # 32 bytes = 256 bits de aleatoriedade
    db.add(TokenRedefinicao(
        usuario_id=usuario.id,
        token_hash=regras.hash_token(token),
        expira_em=agora() + timedelta(minutes=settings.redefinicao_minutos),
    ))
    db.commit()

    _email_link_redefinicao(usuario, token)
    return MENSAGEM_PADRAO


def redefinir(db: Session, token: str, nova_senha: str) -> None:
    """Passo 2 do "Esqueci minha senha": troca a senha se o token for válido, não usado e não vencido."""
    registro = db.scalar(
        select(TokenRedefinicao).where(TokenRedefinicao.token_hash == regras.hash_token(token.strip()))
    )
    if registro is None or not regras.token_utilizavel(regras.como_utc(registro.expira_em), registro.usado_em, agora()):
        raise RegraVioladaError(LINK_INVALIDO)

    usuario = db.get(Usuario, registro.usuario_id)
    _gravar_nova_senha(db, usuario, nova_senha)  # também marca este token como usado
    _email_senha_alterada(usuario)


def alterar(db: Session, usuario: Usuario, senha_atual: str, nova_senha: str) -> Usuario:
    """Troca a senha de quem está logado. Quem chama deve emitir um token novo em seguida."""
    if not verificar_senha(senha_atual, usuario.senha_hash):
        raise RegraVioladaError("A senha atual está incorreta")
    if senha_atual == nova_senha:
        raise RegraVioladaError("A nova senha precisa ser diferente da atual")
    _gravar_nova_senha(db, usuario, nova_senha)
    return usuario


# ================================================================ Auxiliares
def _gravar_nova_senha(db: Session, usuario: Usuario, nova_senha: str) -> None:
    """Valida, grava o hash, derruba as sessões antigas e cancela links de redefinição pendentes."""
    garantir_senha_valida(nova_senha, usuario.email)
    usuario.senha_hash = gerar_hash_senha(nova_senha)
    usuario.versao_token += 1  # tokens JWT com a versão anterior passam a ser recusados
    _invalidar_pendentes(db, usuario.id)
    db.commit()


def _pedido_recente(db: Session, usuario_id: int) -> bool:
    """True se já houve pedido de redefinição desta conta dentro do intervalo mínimo."""
    ultimo = db.scalar(
        select(TokenRedefinicao.criado_em)
        .where(TokenRedefinicao.usuario_id == usuario_id)
        .order_by(TokenRedefinicao.criado_em.desc())
        .limit(1)
    )
    intervalo = timedelta(seconds=settings.redefinicao_intervalo_segundos)
    return ultimo is not None and agora() - regras.como_utc(ultimo) < intervalo


def _invalidar_pendentes(db: Session, usuario_id: int) -> None:
    """Marca como usados todos os tokens ainda não usados da conta."""
    db.execute(
        update(TokenRedefinicao)
        .where(TokenRedefinicao.usuario_id == usuario_id, TokenRedefinicao.usado_em.is_(None))
        .values(usado_em=agora())
    )


def _email_link_redefinicao(usuario: Usuario, token: str) -> None:
    email.enviar(
        usuario.email,
        f"{settings.nome_plataforma} — redefinição de senha",
        f"Olá, {usuario.nome}.\n\n"
        f"Recebemos um pedido para criar uma nova senha na {settings.nome_plataforma}.\n"
        f"Abra o link abaixo em até {settings.redefinicao_minutos} minutos:\n\n"
        f"{settings.url_redefinicao}{token}\n\n"
        f"No aplicativo, cole este código na tela \"Criar nova senha\":\n{token}\n\n"
        f"Se não foi você, ignore este e-mail: sua senha atual continua valendo.",
    )


def _email_senha_alterada(usuario: Usuario) -> None:
    email.enviar(
        usuario.email,
        f"{settings.nome_plataforma} — sua senha foi alterada",
        f"Olá, {usuario.nome}.\n\nA senha da sua conta na {settings.nome_plataforma} acabou de ser alterada. "
        f"Se não foi você, peça uma nova redefinição e avise o suporte.",
    )
