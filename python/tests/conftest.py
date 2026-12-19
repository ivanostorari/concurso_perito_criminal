import os
import tempfile
from pathlib import Path

# Configura o ambiente ANTES de importar a aplicação (o engine é criado na importação)
_tmp = Path(tempfile.mkdtemp(prefix="trilha-testes-"))
os.environ["TRILHA_DATABASE_URL"] = f"sqlite:///{_tmp / 'teste.db'}"
os.environ["TRILHA_PASTA_MATERIAIS"] = str(_tmp / "materiais")
os.environ["TRILHA_CRIAR_DADOS_EXEMPLO"] = "false"

import pytest  # noqa: E402
from fastapi.testclient import TestClient  # noqa: E402

from app.database import Base, SessionLocal, engine  # noqa: E402
from app.main import app  # noqa: E402
from app.protecao import zerar_contadores  # noqa: E402
from app.seed import SENHA_PADRAO, popular  # noqa: E402

API = "/api/v1"


@pytest.fixture()
def client():
    zerar_contadores()  # o limite de tentativas de um teste não pode vazar para o seguinte
    Base.metadata.drop_all(bind=engine)
    Base.metadata.create_all(bind=engine)
    with SessionLocal() as db:
        popular(db)
    with TestClient(app) as c:
        yield c


def login(client: TestClient, email: str) -> dict[str, str]:
    r = client.post(f"{API}/auth/login", json={"email": email, "senha": SENHA_PADRAO})
    assert r.status_code == 200, r.text
    return {"Authorization": f"Bearer {r.json()['access_token']}"}


@pytest.fixture()
def ana(client):
    return login(client, "ana@trilha.dev")


@pytest.fixture()
def bruno(client):
    return login(client, "bruno@trilha.dev")


@pytest.fixture()
def prof(client):
    return login(client, "prof@trilha.dev")
