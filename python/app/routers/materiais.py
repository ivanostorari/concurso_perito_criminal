"""Rotas de materiais em PDF.

| Método | Caminho                     | Quem                | O que faz                                    |
|--------|-----------------------------|---------------------|----------------------------------------------|
| POST   | /cursos/{id}/materiais      | gestor              | Envia PDF (multipart: arquivo, titulo, aula_id) |
| GET    | /cursos/{id}/materiais      | gestor/matriculado  | Lista (?aula_id=)                            |
| GET    | /materiais/{id}/download    | gestor/matriculado  | Baixa o PDF com o nome original              |
"""
from typing import Annotated

from fastapi import APIRouter, File, Form, UploadFile, status
from fastapi.responses import FileResponse
from sqlalchemy import select

from app.deps import DbSession, ProfessorOuAdmin, UsuarioAtual
from app.models import Material
from app.schemas import MaterialSaida
from app.services import materiais
from app.services.acesso import garantir_acesso_conteudo, obter, obter_curso

router = APIRouter(tags=["Materiais (PDF)"])


@router.post("/cursos/{curso_id}/materiais", response_model=MaterialSaida, status_code=status.HTTP_201_CREATED)
async def enviar_material(
    curso_id: int,
    db: DbSession,
    professor: ProfessorOuAdmin,
    arquivo: Annotated[UploadFile, File(description="Arquivo PDF")],
    titulo: Annotated[str, Form(min_length=2, max_length=160)],
    aula_id: Annotated[int | None, Form()] = None,
):
    return await materiais.enviar(db, professor, obter_curso(db, curso_id), arquivo, titulo, aula_id)


@router.get("/cursos/{curso_id}/materiais", response_model=list[MaterialSaida])
def listar(curso_id: int, db: DbSession, usuario: UsuarioAtual, aula_id: int | None = None):
    curso = obter_curso(db, curso_id)
    garantir_acesso_conteudo(db, usuario, curso)
    consulta = select(Material).where(Material.curso_id == curso.id)
    if aula_id is not None:
        consulta = consulta.where(Material.aula_id == aula_id)
    return db.scalars(consulta.order_by(Material.enviado_em)).all()


@router.get("/materiais/{material_id}/download")
def baixar(material_id: int, db: DbSession, usuario: UsuarioAtual):
    material = obter(db, Material, material_id, "Material não encontrado")
    garantir_acesso_conteudo(db, usuario, material.curso)
    return FileResponse(
        materiais.caminho_fisico(material), media_type="application/pdf", filename=material.nome_original
    )
