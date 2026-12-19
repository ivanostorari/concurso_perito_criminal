"""Criptografia: hash de senha e tokens JWT.

O QUE FAZ
    - ``gerar_hash_senha`` / ``verificar_senha``: PBKDF2-SHA256 com 210 mil iterações e salt aleatório.
      Usa só a biblioteca padrão. A senha em si nunca é gravada.
    - ``criar_token`` / ``decodificar_token``: o token JWT que o app envia no cabeçalho
      ``Authorization: Bearer <token>``.

FORMATO DO HASH
    ``pbkdf2_sha256$<iterações>$<salt em base64>$<hash em base64>``
    É idêntico ao da versão C# (``Trilha.Infrastructure/HashSenha.cs``), então as duas APIs podem
    usar o mesmo banco. Guardar o número de iterações no próprio hash permite aumentá-lo no futuro
    sem invalidar senhas antigas.

QUANDO MEXER AQUI
    Raramente. Se aumentar ``ITERACOES``, faça o mesmo no C# para manter a paridade.
"""
import base64
import hashlib
import hmac
import secrets
from datetime import datetime, timedelta, timezone

import jwt

from app.config import settings

ITERACOES = 210_000  # recomendação OWASP para PBKDF2-HMAC-SHA256
ALGORITMO_HASH = "pbkdf2_sha256"


def gerar_hash_senha(senha: str) -> str:
    """Gera o hash que vai para a coluna ``usuarios.senha_hash``."""
    salt = secrets.token_bytes(16)
    dk = hashlib.pbkdf2_hmac("sha256", senha.encode(), salt, ITERACOES, dklen=32)
    return f"{ALGORITMO_HASH}${ITERACOES}${base64.b64encode(salt).decode()}${base64.b64encode(dk).decode()}"


def verificar_senha(senha: str, senha_hash: str) -> bool:
    """True se ``senha`` corresponde ao hash gravado. Nunca lança exceção: hash corrompido = False."""
    try:
        algoritmo, iteracoes, salt_b64, hash_b64 = senha_hash.split("$")
        if algoritmo != ALGORITMO_HASH:
            return False
        salt = base64.b64decode(salt_b64)
        esperado = base64.b64decode(hash_b64)
        dk = hashlib.pbkdf2_hmac("sha256", senha.encode(), salt, int(iteracoes), dklen=len(esperado))
        # compare_digest leva o mesmo tempo acertando ou errando: não vaza informação por tempo de resposta
        return hmac.compare_digest(dk, esperado)
    except (ValueError, TypeError):
        return False


def criar_token(usuario_id: int, papel: str, versao: int = 0) -> tuple[str, datetime]:
    """Emite o JWT da sessão. Devolve ``(token, data de expiração)``.

    Claims:
        sub   → id do usuário (texto, como manda a especificação JWT)
        papel → Aluno, Professor ou Admin
        ver   → ``usuarios.versao_token`` no momento da emissão. Ao trocar a senha a versão sobe e
                todos os tokens antigos passam a ser recusados (ver ``deps.py``).
        exp   → expiração
    """
    expira = datetime.now(timezone.utc) + timedelta(minutes=settings.jwt_expiracao_minutos)
    payload = {"sub": str(usuario_id), "papel": papel, "ver": versao, "exp": expira}
    return jwt.encode(payload, settings.jwt_secret, algorithm=settings.jwt_algoritmo), expira


def decodificar_token(token: str) -> dict:
    """Valida assinatura e expiração. Lança ``jwt.PyJWTError`` se o token for inválido."""
    return jwt.decode(token, settings.jwt_secret, algorithms=[settings.jwt_algoritmo])
