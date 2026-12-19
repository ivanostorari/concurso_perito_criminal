"""Proteções transversais da API: limite de tentativas e cabeçalhos de segurança.

O QUE FAZ
    - ``limitar`` / ``liberar``: contador de tentativas por chave (ex.: IP + e-mail no login). Passou do limite
      dentro da janela, a API responde 429 com ``Retry-After``. Dificulta adivinhar senhas por força bruta e
      usar "esqueci minha senha" ou o cadastro para abuso.
    - ``CabecalhosDeSeguranca``: middleware que acrescenta os cabeçalhos de segurança a todas as respostas.

LIMITAÇÃO
    O contador fica na memória do processo. Com mais de um processo ou servidor, cada um conta separado;
    nesse caso troque ``_tentativas`` por Redis (a interface de ``limitar``/``liberar`` não muda).

QUANDO MEXER AQUI
    Limites e janela: ``config.py`` (``limite_*``). Novo cabeçalho: dicionário ``CABECALHOS``.
"""
import time
from collections import defaultdict, deque
from threading import Lock

from fastapi import HTTPException, Request, status
from starlette.middleware.base import BaseHTTPMiddleware

from app.config import settings

_tentativas: dict[str, deque[float]] = defaultdict(deque)
_trava = Lock()


def ip_do_cliente(request: Request) -> str:
    """IP de quem chamou. Atrás de proxy/balanceador confiável, configure o uvicorn com ``--proxy-headers``."""
    return request.client.host if request.client else "desconhecido"


def limitar(chave: str, limite: int, janela_segundos: int, contar: bool = True) -> None:
    """Lança 429 se ``chave`` já tem ``limite`` tentativas na janela; senão registra mais uma (se ``contar``).

    ``contar=False`` só consulta. O login usa assim ANTES de conferir a senha: com o limite estourado nem a
    senha certa passa, senão o bloqueio não impediria ninguém de continuar adivinhando.
    """
    agora = time.monotonic()
    with _trava:
        fila = _tentativas[chave]
        while fila and agora - fila[0] > janela_segundos:
            fila.popleft()
        if len(fila) >= limite:
            espera = max(1, int(janela_segundos - (agora - fila[0])))
            raise HTTPException(
                status.HTTP_429_TOO_MANY_REQUESTS,
                "Muitas tentativas. Aguarde alguns minutos e tente de novo.",
                headers={"Retry-After": str(espera)},
            )
        if contar:
            fila.append(agora)


def registrar_tentativa(chave: str) -> None:
    """Soma uma tentativa em ``chave`` sem checar o limite (ex.: senha errada)."""
    with _trava:
        _tentativas[chave].append(time.monotonic())


def liberar(chave: str) -> None:
    """Zera o contador de ``chave`` (ex.: depois de um login correto)."""
    with _trava:
        _tentativas.pop(chave, None)


def zerar_contadores() -> None:
    """Usado pelos testes automatizados para um teste não interferir no outro."""
    with _trava:
        _tentativas.clear()


CABECALHOS = {
    "X-Content-Type-Options": "nosniff",          # o navegador não "adivinha" o tipo do arquivo
    "X-Frame-Options": "DENY",                    # a API não pode ser embutida em outra página
    "Referrer-Policy": "no-referrer",
    "Permissions-Policy": "camera=(), microphone=(), geolocation=()",
    "Cross-Origin-Resource-Policy": "same-site",
}
# A documentação interativa (/docs, /redoc) carrega scripts de uma CDN; nas demais rotas nada deve ser executado
CSP_API = "default-src 'none'; frame-ancestors 'none'"
ROTAS_DE_DOCUMENTACAO = ("/docs", "/redoc", "/openapi.json")


class CabecalhosDeSeguranca(BaseHTTPMiddleware):
    async def dispatch(self, request: Request, call_next):
        resposta = await call_next(request)
        for nome, valor in CABECALHOS.items():
            resposta.headers.setdefault(nome, valor)
        if not request.url.path.startswith(ROTAS_DE_DOCUMENTACAO):
            resposta.headers.setdefault("Content-Security-Policy", CSP_API)
            # Respostas da API trazem dados pessoais: não devem ficar em cache de navegador ou de proxy
            resposta.headers.setdefault("Cache-Control", "no-store")
        if settings.em_producao:
            resposta.headers.setdefault("Strict-Transport-Security", "max-age=63072000; includeSubDomains")
        return resposta
