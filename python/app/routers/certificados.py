"""Rotas de certificados e do painel do professor.

| Método | Caminho                               | Quem             | O que faz                                    |
|--------|---------------------------------------|------------------|----------------------------------------------|
| POST   | /cursos/{id}/certificado              | matriculado      | Emite (ou devolve o já emitido)              |
| GET    | /certificados/{codigo}                | PÚBLICO          | Confere a autenticidade pelo código          |
| GET    | /professor/cursos                     | professor/admin  | Cursos do professor (admin vê todos)         |
| GET    | /professor/cursos/{id}/painel         | gestor           | Indicadores da turma                         |
"""
from fastapi import APIRouter, status
from sqlalchemy import select

from app.deps import DbSession, ProfessorOuAdmin, UsuarioAtual
from app.models import Curso, Papel
from app.schemas import CertificadoSaida, CursoResumo, PainelCurso
from app.services import certificados, painel
from app.services.acesso import garantir_gestor, obter_curso

router = APIRouter()


@router.post(
    "/cursos/{curso_id}/certificado",
    response_model=CertificadoSaida,
    status_code=status.HTTP_201_CREATED,
    tags=["Certificados"],
)
def emitir(curso_id: int, db: DbSession, usuario: UsuarioAtual):
    return certificados.emitir(db, usuario, obter_curso(db, curso_id))


@router.get("/certificados/{codigo}", response_model=CertificadoSaida, tags=["Certificados"])
def verificar(codigo: str, db: DbSession):
    """Rota PÚBLICA: qualquer pessoa (ex.: um recrutador) confere a autenticidade pelo código."""
    return certificados.verificar(db, codigo)


@router.get("/professor/cursos", response_model=list[CursoResumo], tags=["Painel do professor"])
def meus_cursos(db: DbSession, professor: ProfessorOuAdmin):
    consulta = select(Curso).order_by(Curso.criado_em.desc())
    if professor.papel != Papel.ADMIN:
        consulta = consulta.where(Curso.professor_id == professor.id)
    return db.scalars(consulta).all()


@router.get("/professor/cursos/{curso_id}/painel", response_model=PainelCurso, tags=["Painel do professor"])
def painel_curso(curso_id: int, db: DbSession, professor: ProfessorOuAdmin):
    curso = obter_curso(db, curso_id)
    garantir_gestor(professor, curso)
    return painel.montar_painel(db, curso)
