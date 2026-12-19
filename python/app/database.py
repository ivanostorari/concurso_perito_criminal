"""Conexão com o banco de dados (SQLAlchemy 2.0).

O QUE FAZ
    - ``engine``: a conexão com o banco indicado em ``settings.database_url`` (SQLite por padrão).
    - ``SessionLocal``: fábrica de sessões; cada requisição HTTP recebe a sua via ``get_db``.
    - ``Base``: classe-mãe de todas as entidades em ``models.py``.

QUANDO MEXER AQUI
    - Para trocar para PostgreSQL basta mudar ``TRILHA_DATABASE_URL`` (ex.:
      ``postgresql+psycopg://usuario:senha@host/banco``) e instalar o driver. Nada mais muda.
"""
from collections.abc import Generator

from sqlalchemy import create_engine, event
from sqlalchemy.orm import DeclarativeBase, Session, sessionmaker

from app.config import settings


class Base(DeclarativeBase):
    """Todas as tabelas herdam desta classe; ``Base.metadata`` conhece o esquema inteiro."""


def criar_engine(url: str):
    """Cria o engine com os ajustes que o SQLite precisa."""
    eh_sqlite = url.startswith("sqlite")
    # O SQLite, por padrão, recusa uso por threads diferentes; o FastAPI usa várias
    connect_args = {"check_same_thread": False} if eh_sqlite else {}
    engine = create_engine(url, connect_args=connect_args)

    if eh_sqlite:
        # O SQLite só respeita chaves estrangeiras (e ON DELETE CASCADE) com este PRAGMA ligado
        @event.listens_for(engine, "connect")
        def _ligar_chaves_estrangeiras(dbapi_conn, _):
            cursor = dbapi_conn.cursor()
            cursor.execute("PRAGMA foreign_keys=ON")
            cursor.close()

    return engine


engine = criar_engine(settings.database_url)
# expire_on_commit=False: os objetos continuam legíveis depois do commit (útil para montar a resposta)
SessionLocal = sessionmaker(bind=engine, autoflush=False, expire_on_commit=False)


def get_db() -> Generator[Session, None, None]:
    """Dependência do FastAPI: abre uma sessão por requisição e fecha no fim, mesmo se der erro."""
    db = SessionLocal()
    try:
        yield db
    finally:
        db.close()
