"""Ponto de entrada da API (FastAPI).

O QUE FAZ
    1. Cria o objeto ``app`` do FastAPI com título e descrição (aparecem no Swagger em /docs).
    2. No ciclo de vida: cria as tabelas e, se configurado, popula dados de exemplo.
    3. Liga o CORS para o front-end, o tratador de erros de domínio e todas as rotas sob ``/api/v1``.

COMO RODAR
    uvicorn app.main:app --reload        →  http://localhost:8000/docs

QUANDO MEXER AQUI
    - Rota nova em um módulo novo de ``app/routers``: importe o módulo e inclua-o na tupla ``ROTAS``.
    - Novo tipo de exceção de domínio: herde de ``ErroDominio`` (errors.py); este arquivo já a converte.
"""
from contextlib import asynccontextmanager

from fastapi import FastAPI, Request
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse

from app.config import settings
from app.database import Base, SessionLocal, engine
from app.errors import ErroDominio
from app.protecao import CabecalhosDeSeguranca
from app.routers import auth, certificados, cursos, estudo, forum, materiais, questionarios

PREFIXO = "/api/v1"  # versão no caminho: uma v2 pode conviver com a v1 sem quebrar o app

# Ordem só afeta a ordem das seções no Swagger
ROTAS = (auth, cursos, estudo, materiais, questionarios, forum, certificados)


@asynccontextmanager
async def ciclo_de_vida(_: FastAPI):
    """Roda uma vez quando o servidor sobe (antes do ``yield``) e uma vez quando desce (depois)."""
    # create_all só cria o que não existe; para mudar colunas em produção use migrações (Alembic)
    Base.metadata.create_all(bind=engine)
    if settings.criar_dados_exemplo:
        from app.seed import popular  # import tardio: o seed só é carregado quando for usado

        with SessionLocal() as db:
            popular(db)
    yield


app = FastAPI(
    title=settings.nome_plataforma,
    version="1.1.0",
    description=(
        "API de referência: cursos, videoaulas com Pomodoro, PDFs, quizzes, simulados, fórum, "
        "certificados, painel do professor, cadastro, login e redefinição de senha."
    ),
    lifespan=ciclo_de_vida,
    # Em produção a documentação interativa fica desligada: menos superfície para quem procura brechas
    docs_url=None if settings.em_producao else "/docs",
    redoc_url=None if settings.em_producao else "/redoc",
    openapi_url=None if settings.em_producao else "/openapi.json",
)

app.add_middleware(CabecalhosDeSeguranca)

app.add_middleware(
    CORSMiddleware,
    allow_origins=settings.cors_origens,
    allow_methods=["GET", "POST", "PUT", "PATCH", "DELETE"],
    allow_headers=["Authorization", "Content-Type"],
    allow_credentials=False,  # a sessão vai no cabeçalho Authorization, não em cookie
)


@app.exception_handler(ErroDominio)
async def tratar_erro_dominio(_: Request, exc: ErroDominio):
    """Converte qualquer ErroDominio lançado pelos serviços na resposta JSON padrão ``{"detail": ...}``.

    É o mesmo formato que o FastAPI usa para HTTPException, então o app trata todos os erros igual.
    """
    return JSONResponse(status_code=exc.status_code, content={"detail": exc.mensagem})


for modulo in ROTAS:
    app.include_router(modulo.router, prefix=PREFIXO)


@app.get("/health", tags=["Infra"])
def health():
    """Usado por balanceadores e pelo Docker para saber se a API está de pé."""
    return {"status": "ok"}
