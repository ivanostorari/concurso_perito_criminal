"""Busca de registros e regras de autorização (quem pode ver ou editar o quê).

O QUE FAZ
    - ``obter_*``: busca por id e lança 404 com mensagem em português se não existir. Use sempre estas
      funções nas rotas em vez de ``db.get`` + ``if None``.
    - ``garantir_*``: checam permissão e lançam 403/404 quando o usuário não pode prosseguir.

    Quem pode o quê:
      | Ação                                       | Quem                                         |
      |--------------------------------------------|----------------------------------------------|
      | Editar curso, módulos, aulas, PDFs, provas | Professor dono do curso ou Admin ("gestor")  |
      | Ver aulas, PDFs, fórum, avaliações         | Gestor ou aluno matriculado                  |
      | Ver curso em rascunho/arquivado            | Só o gestor (para os demais, 404)            |

QUANDO MEXER AQUI
    Uma nova regra de permissão entra aqui, como função ``garantir_...``, e é chamada pelo serviço ou rota.
"""
from typing import TypeVar

from sqlalchemy import select
from sqlalchemy.orm import Session

from app.database import Base
from app.errors import AcessoNegadoError, NaoEncontradoError, RegraVioladaError
from app.models import Aula, Curso, Matricula, Papel, StatusCurso, Usuario

M = TypeVar("M", bound=Base)


# ================================================================ Busca por id
def obter(db: Session, modelo: type[M], registro_id: int, mensagem: str) -> M:
    """Busca genérica: ``obter(db, Topico, 5, "Tópico não encontrado")``. Lança 404 se não achar."""
    registro = db.get(modelo, registro_id)
    if registro is None:
        raise NaoEncontradoError(mensagem)
    return registro


def obter_curso(db: Session, curso_id: int) -> Curso:
    return obter(db, Curso, curso_id, "Curso não encontrado")


def obter_aula(db: Session, aula_id: int) -> Aula:
    return obter(db, Aula, aula_id, "Aula não encontrada")


def obter_matricula(db: Session, aluno_id: int, curso_id: int) -> Matricula | None:
    """Matrícula do aluno no curso, ou None. Não lança erro (útil para perguntar "já está matriculado?")."""
    return db.scalar(select(Matricula).where(Matricula.aluno_id == aluno_id, Matricula.curso_id == curso_id))


# ================================================================ Permissões
def eh_gestor(usuario: Usuario, curso: Curso) -> bool:
    """Gestor = professor dono do curso ou Admin."""
    return usuario.papel == Papel.ADMIN or curso.professor_id == usuario.id


def garantir_gestor(usuario: Usuario, curso: Curso) -> None:
    if not eh_gestor(usuario, curso):
        raise AcessoNegadoError("Apenas o professor responsável pelo curso pode fazer isso")


def garantir_matricula(db: Session, usuario: Usuario, curso: Curso) -> Matricula:
    """Devolve a matrícula do usuário no curso; 403 se ele não estiver matriculado."""
    matricula = obter_matricula(db, usuario.id, curso.id)
    if matricula is None:
        raise AcessoNegadoError("Você precisa estar matriculado neste curso")
    return matricula


def garantir_acesso_conteudo(db: Session, usuario: Usuario, curso: Curso) -> None:
    """Conteúdo (aulas, PDFs, fórum, avaliações) é liberado para gestores e alunos matriculados."""
    if eh_gestor(usuario, curso):
        return
    garantir_matricula(db, usuario, curso)


def garantir_visivel(usuario: Usuario | None, curso: Curso) -> None:
    """Rascunhos e arquivados só aparecem para quem gerencia o curso.

    Para os demais respondemos 404 (e não 403) para não revelar que o curso existe.
    """
    if curso.status == StatusCurso.PUBLICADO:
        return
    if usuario is not None and eh_gestor(usuario, curso):
        return
    raise NaoEncontradoError("Curso não encontrado")


def garantir_aula_do_curso(db: Session, aula_id: int | None, curso: Curso) -> None:
    """Quando um PDF ou tópico do fórum aponta para uma aula, ela tem de ser do mesmo curso."""
    if aula_id is None:
        return
    aula = db.get(Aula, aula_id)
    if aula is None or aula.modulo.curso_id != curso.id:
        raise RegraVioladaError("A aula informada não pertence a este curso")
