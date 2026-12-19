"""Rotas de quizzes e simulados.

| Método | Caminho                            | Quem                | O que faz                                    |
|--------|------------------------------------|---------------------|----------------------------------------------|
| POST   | /cursos/{id}/questionarios         | gestor              | Cria questionário com as questões            |
| GET    | /cursos/{id}/questionarios         | gestor/matriculado  | Lista os do curso                            |
| POST   | /questionarios/{id}/tentativas     | matriculado         | Inicia/retoma tentativa (questões sem gabarito) |
| GET    | /questionarios/{id}/tentativas     | matriculado         | Histórico das minhas tentativas              |
| POST   | /tentativas/{id}/enviar            | dono da tentativa   | Envia respostas e recebe a correção          |
"""
from fastapi import APIRouter, status
from sqlalchemy import select

from app.deps import DbSession, ProfessorOuAdmin, UsuarioAtual
from app.models import Questionario
from app.schemas import (
    EnvioRespostas,
    QuestionarioEntrada,
    QuestionarioResumo,
    ResultadoTentativa,
    TentativaIniciada,
    TentativaSaida,
)
from app.services import avaliacao
from app.services.acesso import garantir_acesso_conteudo, obter_curso

router = APIRouter(tags=["Quizzes e simulados"])


@router.post("/cursos/{curso_id}/questionarios", response_model=QuestionarioResumo, status_code=status.HTTP_201_CREATED)
def criar(curso_id: int, dados: QuestionarioEntrada, db: DbSession, professor: ProfessorOuAdmin):
    return avaliacao.criar_questionario(db, professor, obter_curso(db, curso_id), dados)


@router.get("/cursos/{curso_id}/questionarios", response_model=list[QuestionarioResumo])
def listar(curso_id: int, db: DbSession, usuario: UsuarioAtual):
    curso = obter_curso(db, curso_id)
    garantir_acesso_conteudo(db, usuario, curso)
    return db.scalars(select(Questionario).where(Questionario.curso_id == curso.id)).all()


@router.post("/questionarios/{questionario_id}/tentativas", response_model=TentativaIniciada)
def iniciar(questionario_id: int, db: DbSession, usuario: UsuarioAtual):
    return avaliacao.iniciar_tentativa(db, usuario, avaliacao.obter_questionario(db, questionario_id))


@router.get("/questionarios/{questionario_id}/tentativas", response_model=list[TentativaSaida])
def minhas(questionario_id: int, db: DbSession, usuario: UsuarioAtual):
    return avaliacao.minhas_tentativas(db, usuario, avaliacao.obter_questionario(db, questionario_id))


@router.post("/tentativas/{tentativa_id}/enviar", response_model=ResultadoTentativa)
def enviar(tentativa_id: int, dados: EnvioRespostas, db: DbSession, usuario: UsuarioAtual):
    return avaliacao.enviar_respostas(db, usuario, tentativa_id, dados.respostas)
