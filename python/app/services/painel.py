"""Indicadores do painel do professor.

O QUE FAZ
    ``montar_painel`` calcula, para um curso:
      - matriculados, concluintes, progresso médio e certificados emitidos;
      - por aluno: progresso e minutos de foco, do mais atrasado ao mais adiantado
        (quem precisa de atenção aparece primeiro);
      - por avaliação: tentativas, média e taxa de aprovação (melhor nota de cada aluno ≥ mínima);
      - tópicos do fórum ainda sem nenhuma resposta.

QUANDO MEXER AQUI
    Para um indicador novo: calcule aqui, adicione o campo em ``schemas.PainelCurso`` e mostre no app.
"""
from sqlalchemy import func, select
from sqlalchemy.orm import Session

from app.models import Certificado, Curso, Matricula, Questionario, Resposta, StatusTentativa, Tentativa, Topico
from app.schemas import AlunoNoPainel, DesempenhoQuestionario, PainelCurso
from app.services import estudo, regras
from app.services.aprendizagem import aulas_concluidas, total_aulas


def montar_painel(db: Session, curso: Curso) -> PainelCurso:
    matriculas = db.scalars(select(Matricula).where(Matricula.curso_id == curso.id)).all()
    alunos = _alunos(db, curso, matriculas)

    return PainelCurso(
        curso_id=curso.id,
        titulo=curso.titulo,
        matriculados=len(matriculas),
        concluintes=sum(1 for a in alunos if a.concluido),
        progresso_medio=round(sum(a.progresso for a in alunos) / len(alunos), 1) if alunos else 0.0,
        certificados_emitidos=_certificados(db, curso),
        topicos_sem_resposta=_topicos_sem_resposta(db, curso),
        questionarios=[_desempenho(db, q) for q in curso.questionarios],
        alunos=alunos,
    )


def _alunos(db: Session, curso: Curso, matriculas) -> list[AlunoNoPainel]:
    """Um item por aluno, ordenado do menor para o maior progresso."""
    total = total_aulas(db, curso.id)
    alunos = []
    for m in matriculas:
        pct = regras.calcular_progresso(aulas_concluidas(db, m.id), total)
        alunos.append(AlunoNoPainel(
            aluno_id=m.aluno_id,
            nome=m.aluno.nome,
            progresso=pct,
            concluido=pct == 100,
            minutos_foco=estudo.minutos_na_matricula(db, m.id),
        ))
    alunos.sort(key=lambda a: a.progresso)
    return alunos


def _desempenho(db: Session, q: Questionario) -> DesempenhoQuestionario:
    """Estatísticas de uma avaliação, considerando só tentativas finalizadas."""
    filtro = (Tentativa.questionario_id == q.id, Tentativa.status == StatusTentativa.FINALIZADA)
    qtd = db.scalar(select(func.count(Tentativa.id)).where(*filtro)) or 0
    media = db.scalar(select(func.avg(Tentativa.nota)).where(*filtro))
    # Aprovação é por ALUNO: a melhor nota de cada um precisa atingir a mínima
    melhores = db.execute(
        select(Tentativa.aluno_id, func.max(Tentativa.nota)).where(*filtro).group_by(Tentativa.aluno_id)
    ).all()
    aprovados = sum(1 for _, nota in melhores if nota >= q.nota_minima)
    return DesempenhoQuestionario(
        questionario_id=q.id,
        titulo=q.titulo,
        tipo=q.tipo,
        tentativas=qtd,
        media_nota=round(media, 2) if media is not None else None,
        taxa_aprovacao=round(aprovados * 100 / len(melhores), 1) if melhores else None,
    )


def _topicos_sem_resposta(db: Session, curso: Curso) -> int:
    sem_resposta = ~select(Resposta.id).where(Resposta.topico_id == Topico.id).exists()
    return db.scalar(select(func.count(Topico.id)).where(Topico.curso_id == curso.id, sem_resposta)) or 0


def _certificados(db: Session, curso: Curso) -> int:
    return db.scalar(
        select(func.count(Certificado.id)).join(Matricula).where(Matricula.curso_id == curso.id)
    ) or 0
