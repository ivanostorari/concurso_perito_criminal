"""Rotas de catálogo, gestão de cursos/módulos/aulas e matrículas.

| Método | Caminho                          | Quem                | O que faz                                        |
|--------|----------------------------------|---------------------|--------------------------------------------------|
| GET    | /cursos                          | público             | Catálogo de publicados (?busca= &categoria=)     |
| GET    | /cursos/{id}                     | público*            | Detalhe com módulos e aulas (*rascunho: gestor)  |
| POST   | /cursos                          | professor/admin     | Cria curso (nasce em Rascunho)                   |
| PUT    | /cursos/{id}                     | gestor              | Edita dados do curso                             |
| POST   | /cursos/{id}/publicar            | gestor              | Publica (exige ao menos uma aula)                |
| POST   | /cursos/{id}/arquivar            | gestor              | Tira do catálogo; matriculados continuam         |
| POST   | /cursos/{id}/modulos             | gestor              | Cria módulo                                      |
| POST   | /modulos/{id}/aulas              | gestor              | Cria aula no módulo                              |
| GET    | /aulas/{id}                      | gestor/matriculado  | Conteúdo da aula                                 |
| POST   | /aulas/{id}/concluir             | matriculado         | Conclui a aula (exige 20 min de Pomodoro)        |
| POST   | /cursos/{id}/matricula           | logado              | Matricula no curso                               |
| GET    | /me/matriculas                   | logado              | "Meus estudos"                                   |
"""
from fastapi import APIRouter, status
from sqlalchemy import or_, select

from app.deps import DbSession, ProfessorOuAdmin, UsuarioAtual, UsuarioOpcional
from app.errors import RegraVioladaError
from app.models import Aula, Curso, Modulo, StatusCurso
from app.schemas import (
    AulaDetalhe,
    AulaEntrada,
    CursoDetalhe,
    CursoEntrada,
    CursoResumo,
    MatriculaSaida,
    ModuloEntrada,
    ModuloSaida,
)
from app.services import aprendizagem
from app.services.acesso import (
    garantir_acesso_conteudo,
    garantir_gestor,
    garantir_visivel,
    obter,
    obter_aula,
    obter_curso,
)

router = APIRouter(tags=["Cursos e aulas"])


def _detalhe(curso: Curso) -> CursoDetalhe:
    """Converte a entidade no DTO de detalhe, preenchendo o total de aulas."""
    d = CursoDetalhe.model_validate(curso)
    d.total_aulas = len(curso.aulas)
    return d


def _curso_do_gestor(db, curso_id: int, usuario) -> Curso:
    """Busca o curso e garante que quem chama pode editá-lo (atalho usado nas rotas de gestão)."""
    curso = obter_curso(db, curso_id)
    garantir_gestor(usuario, curso)
    return curso


# ================================================================ Catálogo
@router.get("/cursos", response_model=list[CursoResumo])
def catalogo(db: DbSession, busca: str | None = None, categoria: str | None = None):
    consulta = select(Curso).where(Curso.status == StatusCurso.PUBLICADO)
    if busca:
        termo = f"%{busca}%"
        consulta = consulta.where(or_(Curso.titulo.ilike(termo), Curso.descricao.ilike(termo)))
    if categoria:
        consulta = consulta.where(Curso.categoria == categoria)
    return db.scalars(consulta.order_by(Curso.titulo)).all()


@router.get("/cursos/{curso_id}", response_model=CursoDetalhe)
def detalhar(curso_id: int, db: DbSession, usuario: UsuarioOpcional):
    curso = obter_curso(db, curso_id)
    garantir_visivel(usuario, curso)
    return _detalhe(curso)


# ================================================================ Gestão (professor)
@router.post("/cursos", response_model=CursoDetalhe, status_code=status.HTTP_201_CREATED)
def criar(dados: CursoEntrada, db: DbSession, professor: ProfessorOuAdmin):
    curso = Curso(**dados.model_dump(), professor_id=professor.id)
    db.add(curso)
    db.commit()
    db.refresh(curso)
    return _detalhe(curso)


@router.put("/cursos/{curso_id}", response_model=CursoDetalhe)
def atualizar(curso_id: int, dados: CursoEntrada, db: DbSession, professor: ProfessorOuAdmin):
    curso = _curso_do_gestor(db, curso_id, professor)
    for campo, valor in dados.model_dump().items():
        setattr(curso, campo, valor)
    db.commit()
    return _detalhe(curso)


@router.post("/cursos/{curso_id}/publicar", response_model=CursoDetalhe)
def publicar(curso_id: int, db: DbSession, professor: ProfessorOuAdmin):
    curso = _curso_do_gestor(db, curso_id, professor)
    if not curso.aulas:
        raise RegraVioladaError("Um curso precisa de ao menos uma aula para ser publicado")
    curso.status = StatusCurso.PUBLICADO
    db.commit()
    return _detalhe(curso)


@router.post("/cursos/{curso_id}/arquivar", response_model=CursoDetalhe)
def arquivar(curso_id: int, db: DbSession, professor: ProfessorOuAdmin):
    """Arquivar tira o curso do catálogo e bloqueia novas matrículas; quem já está matriculado continua."""
    curso = _curso_do_gestor(db, curso_id, professor)
    curso.status = StatusCurso.ARQUIVADO
    db.commit()
    return _detalhe(curso)


@router.post("/cursos/{curso_id}/modulos", response_model=ModuloSaida, status_code=status.HTTP_201_CREATED)
def criar_modulo(curso_id: int, dados: ModuloEntrada, db: DbSession, professor: ProfessorOuAdmin):
    curso = _curso_do_gestor(db, curso_id, professor)
    modulo = Modulo(curso_id=curso.id, **dados.model_dump())
    db.add(modulo)
    db.commit()
    db.refresh(modulo)
    return modulo


@router.post("/modulos/{modulo_id}/aulas", response_model=AulaDetalhe, status_code=status.HTTP_201_CREATED)
def criar_aula(modulo_id: int, dados: AulaEntrada, db: DbSession, professor: ProfessorOuAdmin):
    modulo = obter(db, Modulo, modulo_id, "Módulo não encontrado")
    garantir_gestor(professor, modulo.curso)
    aula = Aula(modulo_id=modulo.id, **dados.model_dump())
    db.add(aula)
    db.commit()
    db.refresh(aula)
    return aula


# ================================================================ Aulas (aluno)
@router.get("/aulas/{aula_id}", response_model=AulaDetalhe)
def assistir(aula_id: int, db: DbSession, usuario: UsuarioAtual):
    aula = obter_aula(db, aula_id)
    garantir_acesso_conteudo(db, usuario, aula.modulo.curso)
    return aula


@router.post("/aulas/{aula_id}/concluir", response_model=MatriculaSaida)
def concluir(aula_id: int, db: DbSession, usuario: UsuarioAtual):
    return aprendizagem.concluir_aula(db, usuario, obter_aula(db, aula_id))


# ================================================================ Matrículas
@router.post("/cursos/{curso_id}/matricula", response_model=MatriculaSaida, status_code=status.HTTP_201_CREATED)
def matricular(curso_id: int, db: DbSession, usuario: UsuarioAtual):
    matricula = aprendizagem.matricular(db, usuario, obter_curso(db, curso_id))
    return aprendizagem.montar_saida(db, matricula)


@router.get("/me/matriculas", response_model=list[MatriculaSaida])
def minhas_matriculas(db: DbSession, usuario: UsuarioAtual):
    return aprendizagem.minhas_matriculas(db, usuario)
