"""Matrícula, conclusão de aulas e progresso do aluno (RN-01 e RN-07).

O QUE FAZ
    - ``matricular``: inscreve o aluno num curso publicado (uma matrícula por aluno e curso).
    - ``concluir_aula``: marca a aula como concluída se o aluno estudou o tempo mínimo no Pomodoro.
      Ao chegar a 100%, grava a data de conclusão do curso.
    - ``montar_saida`` / ``minhas_matriculas``: o resumo de cada matrícula (progresso, minutos, aulas ✓).

QUANDO MEXER AQUI
    Para mudar o que conta como "aula concluída" (ex.: exigir também um quiz), altere ``concluir_aula``.
"""
from sqlalchemy import func, select
from sqlalchemy.orm import Session

from app.config import settings
from app.errors import ConflitoError, RegraVioladaError
from app.models import Aula, Curso, Matricula, Modulo, ProgressoAula, StatusCurso, Usuario, agora
from app.schemas import CursoResumo, MatriculaSaida
from app.services import estudo, regras
from app.services.acesso import garantir_matricula, obter_matricula


# ================================================================ Operações públicas
def matricular(db: Session, aluno: Usuario, curso: Curso) -> Matricula:
    """Cria a matrícula. Só em curso publicado; 409 se já estiver matriculado."""
    if curso.status != StatusCurso.PUBLICADO:
        raise RegraVioladaError("Só é possível se matricular em cursos publicados")
    if obter_matricula(db, aluno.id, curso.id):
        raise ConflitoError("Você já está matriculado neste curso")
    matricula = Matricula(aluno_id=aluno.id, curso_id=curso.id)
    db.add(matricula)
    db.commit()
    db.refresh(matricula)
    return matricula


def concluir_aula(db: Session, aluno: Usuario, aula: Aula) -> MatriculaSaida:
    """Marca a aula como concluída. Idempotente: concluir de novo não duplica nem dá erro."""
    matricula = garantir_matricula(db, aluno, aula.modulo.curso)
    ja_concluida = db.scalar(
        select(ProgressoAula).where(ProgressoAula.matricula_id == matricula.id, ProgressoAula.aula_id == aula.id)
    )
    if ja_concluida is None:
        # RN-07: só conclui quem estudou o tempo mínimo (registrado pelo Pomodoro)
        pendencia = regras.pendencia_estudo(
            estudo.minutos_na_aula(db, matricula.id, aula.id), settings.minutos_minimos_por_aula
        )
        if pendencia:
            raise RegraVioladaError(pendencia)
        db.add(ProgressoAula(matricula_id=matricula.id, aula_id=aula.id))
        db.flush()  # para a contagem abaixo já enxergar esta aula

    _, _, pct = progresso_da_matricula(db, matricula)
    if pct == 100 and matricula.concluido_em is None:
        matricula.concluido_em = agora()
    db.commit()
    return montar_saida(db, matricula)


def minhas_matriculas(db: Session, aluno: Usuario) -> list[MatriculaSaida]:
    """Tela "Meus estudos": todas as matrículas do aluno, da mais recente para a mais antiga."""
    matriculas = db.scalars(
        select(Matricula).where(Matricula.aluno_id == aluno.id).order_by(Matricula.matriculado_em.desc())
    ).all()
    return [montar_saida(db, m) for m in matriculas]


def montar_saida(db: Session, matricula: Matricula) -> MatriculaSaida:
    """Resumo completo de uma matrícula para o app."""
    feitas, total, pct = progresso_da_matricula(db, matricula)
    return MatriculaSaida(
        id=matricula.id,
        curso=CursoResumo.model_validate(matricula.curso),
        matriculado_em=matricula.matriculado_em,
        concluido_em=matricula.concluido_em,
        aulas_concluidas=feitas,
        total_aulas=total,
        progresso=pct,
        minutos_estudados=estudo.minutos_na_matricula(db, matricula.id),
        aulas_concluidas_ids=list(
            db.scalars(select(ProgressoAula.aula_id).where(ProgressoAula.matricula_id == matricula.id))
        ),
    )


# ================================================================ Contagens (usadas também pelo painel e certificado)
def total_aulas(db: Session, curso_id: int) -> int:
    """Quantas aulas o curso tem, somando todos os módulos."""
    return db.scalar(select(func.count(Aula.id)).join(Modulo).where(Modulo.curso_id == curso_id)) or 0


def aulas_concluidas(db: Session, matricula_id: int) -> int:
    return db.scalar(select(func.count(ProgressoAula.id)).where(ProgressoAula.matricula_id == matricula_id)) or 0


def progresso_da_matricula(db: Session, matricula: Matricula) -> tuple[int, int, int]:
    """Devolve ``(aulas concluídas, total de aulas, percentual)``."""
    total = total_aulas(db, matricula.curso_id)
    feitas = aulas_concluidas(db, matricula.id)
    return feitas, total, regras.calcular_progresso(feitas, total)
