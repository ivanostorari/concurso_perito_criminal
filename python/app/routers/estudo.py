"""Rotas do cronômetro Pomodoro por aula (RN-07).

| Método | Caminho                        | O que faz                                                   |
|--------|--------------------------------|-------------------------------------------------------------|
| GET    | /aulas/{id}/estudo             | Minutos já estudados, quanto falta e o ciclo em andamento   |
| POST   | /aulas/{id}/pomodoro           | Inicia (ou retoma) um ciclo de foco de 25 min               |
| POST   | /pomodoro/{sessao}/finalizar   | Encerra o ciclo e credita os minutos reais                  |

Todas exigem login e matrícula no curso da aula. A lógica fica em ``services/estudo.py``.
"""
from fastapi import APIRouter

from app.deps import DbSession, UsuarioAtual
from app.schemas import EstadoEstudo
from app.services import estudo
from app.services.acesso import obter_aula

router = APIRouter(tags=["Pomodoro e tempo de estudo"])


@router.get("/aulas/{aula_id}/estudo", response_model=EstadoEstudo)
def consultar(aula_id: int, db: DbSession, usuario: UsuarioAtual):
    return estudo.consultar(db, usuario, obter_aula(db, aula_id))


@router.post("/aulas/{aula_id}/pomodoro", response_model=EstadoEstudo)
def iniciar(aula_id: int, db: DbSession, usuario: UsuarioAtual):
    return estudo.iniciar(db, usuario, obter_aula(db, aula_id))


@router.post("/pomodoro/{sessao_id}/finalizar", response_model=EstadoEstudo)
def finalizar(sessao_id: int, db: DbSession, usuario: UsuarioAtual):
    return estudo.finalizar(db, usuario, sessao_id)
