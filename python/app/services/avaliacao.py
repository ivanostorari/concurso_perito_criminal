"""Quizzes e simulados: criação, tentativas, envio e correção (RN-02, RN-03, RN-04).

O QUE FAZ
    Fluxo do aluno:
      1. ``iniciar_tentativa`` → recebe as questões SEM gabarito e, no simulado, a hora em que expira.
         Se já houver uma tentativa aberta e no prazo, ela é retomada (não gasta outra).
      2. ``enviar_respostas``  → corrige, grava a nota e devolve o resultado.
         Fora do prazo, a tentativa é marcada como Expirada e vale 0.
         O gabarito só vem junto se a RN-04 permitir.

    Diferenças entre os tipos:
      | Tipo     | Tempo-limite | Gabarito após enviar                          |
      |----------|--------------|-----------------------------------------------|
      | Quiz     | opcional     | sempre                                        |
      | Simulado | obrigatório  | só se aprovado ou sem tentativas restantes    |

QUANDO MEXER AQUI
    Fórmula da nota e regras de prazo/gabarito: ``regras.py``. Validações de criação: ``schemas.py``.
"""
from sqlalchemy import func, select
from sqlalchemy.orm import Session

from app.config import settings
from app.errors import AcessoNegadoError, RegraVioladaError
from app.models import Curso, Questao, Questionario, StatusTentativa, Tentativa, TipoQuestionario, Usuario, agora
from app.schemas import (
    CorrecaoQuestao,
    QuestaoParaAluno,
    QuestionarioEntrada,
    QuestionarioResumo,
    ResultadoTentativa,
    TentativaIniciada,
)
from app.services import regras
from app.services.acesso import garantir_gestor, garantir_matricula, obter


def obter_questionario(db: Session, questionario_id: int) -> Questionario:
    return obter(db, Questionario, questionario_id, "Questionário não encontrado")


# ================================================================ Professor
def criar_questionario(db: Session, professor: Usuario, curso: Curso, dados: QuestionarioEntrada) -> Questionario:
    """Cria o questionário com todas as questões de uma vez (numeradas na ordem enviada)."""
    garantir_gestor(professor, curso)
    q = Questionario(
        curso_id=curso.id,
        titulo=dados.titulo,
        tipo=dados.tipo,
        nota_minima=dados.nota_minima,
        max_tentativas=dados.max_tentativas,
        tempo_limite_minutos=dados.tempo_limite_minutos,
        obrigatorio_para_certificado=dados.obrigatorio_para_certificado,
        questoes=[
            Questao(
                enunciado=qd.enunciado,
                alternativas=qd.alternativas,
                indice_correto=qd.indice_correto,
                explicacao=qd.explicacao,
                ordem=i + 1,
            )
            for i, qd in enumerate(dados.questoes)
        ],
    )
    db.add(q)
    db.commit()
    db.refresh(q)
    return q


# ================================================================ Aluno
def iniciar_tentativa(db: Session, aluno: Usuario, questionario: Questionario) -> TentativaIniciada:
    """Abre (ou retoma) uma tentativa. 422 se o limite de tentativas já foi atingido."""
    garantir_matricula(db, aluno, questionario.curso)

    aberta = db.scalar(
        select(Tentativa).where(
            Tentativa.questionario_id == questionario.id,
            Tentativa.aluno_id == aluno.id,
            Tentativa.status == StatusTentativa.EM_ANDAMENTO,
        )
    )
    if aberta is not None:
        if not _expirar_se_vencida(aberta):
            return _montar_iniciada(aberta)  # retoma a mesma tentativa
        db.commit()  # grava a expiração e segue para abrir uma nova

    if _tentativas_usadas(db, questionario.id, aluno.id) >= questionario.max_tentativas:
        raise RegraVioladaError(f"Limite de {questionario.max_tentativas} tentativas atingido")

    tentativa = Tentativa(questionario_id=questionario.id, aluno_id=aluno.id)
    db.add(tentativa)
    db.commit()
    db.refresh(tentativa)
    return _montar_iniciada(tentativa)


def enviar_respostas(db: Session, aluno: Usuario, tentativa_id: int, respostas: dict[int, int]) -> ResultadoTentativa:
    """Corrige e encerra a tentativa. ``respostas`` = {id da questão: índice da alternativa}."""
    tentativa = obter(db, Tentativa, tentativa_id, "Tentativa não encontrada")
    if tentativa.aluno_id != aluno.id:
        raise AcessoNegadoError("Esta tentativa pertence a outro aluno")
    if tentativa.status != StatusTentativa.EM_ANDAMENTO:
        raise RegraVioladaError("Esta tentativa já foi encerrada")

    q = tentativa.questionario
    gabarito = [regras.QuestaoGabarito(x.id, x.indice_correto, x.explicacao) for x in q.questoes]

    if _expirar_se_vencida(tentativa):
        resultado = regras.corrigir(gabarito, {})  # fora do prazo: nenhuma resposta é aproveitada
    else:
        resultado = regras.corrigir(gabarito, respostas)
        tentativa.status = StatusTentativa.FINALIZADA
        tentativa.finalizada_em = agora()
        tentativa.respostas = {str(k): v for k, v in respostas.items()}  # JSON exige chave texto
        tentativa.acertos = resultado.acertos
        tentativa.nota = resultado.nota
    db.commit()

    aprovado = tentativa.status == StatusTentativa.FINALIZADA and tentativa.nota >= q.nota_minima
    revelar = regras.pode_revelar_gabarito(
        q.tipo == TipoQuestionario.SIMULADO, aprovado, _tentativas_usadas(db, q.id, aluno.id), q.max_tentativas
    )
    return ResultadoTentativa(
        tentativa_id=tentativa.id,
        status=tentativa.status,
        acertos=tentativa.acertos,
        total=resultado.total,
        nota=tentativa.nota,
        aprovado=aprovado,
        correcao=[CorrecaoQuestao(**vars(item)) for item in resultado.itens] if revelar else [],
    )


def minhas_tentativas(db: Session, aluno: Usuario, questionario: Questionario) -> list[Tentativa]:
    """Histórico do aluno neste questionário, da mais recente para a mais antiga."""
    return list(
        db.scalars(
            select(Tentativa)
            .where(Tentativa.questionario_id == questionario.id, Tentativa.aluno_id == aluno.id)
            .order_by(Tentativa.iniciada_em.desc())
        )
    )


def melhor_nota(db: Session, questionario_id: int, aluno_id: int) -> float | None:
    """Maior nota entre as tentativas finalizadas; None se nunca finalizou (usada no certificado)."""
    return db.scalar(
        select(func.max(Tentativa.nota)).where(
            Tentativa.questionario_id == questionario_id,
            Tentativa.aluno_id == aluno_id,
            Tentativa.status == StatusTentativa.FINALIZADA,
        )
    )


# ================================================================ Auxiliares
def _tentativas_usadas(db: Session, questionario_id: int, aluno_id: int) -> int:
    """Conta todas as tentativas (em andamento, finalizadas e expiradas)."""
    return db.scalar(
        select(func.count(Tentativa.id)).where(
            Tentativa.questionario_id == questionario_id, Tentativa.aluno_id == aluno_id
        )
    ) or 0


def _expirar_se_vencida(tentativa: Tentativa) -> bool:
    """Se a tentativa aberta passou do prazo, marca como Expirada com nota 0 e devolve True (sem commit)."""
    if tentativa.status != StatusTentativa.EM_ANDAMENTO:
        return False
    if regras.envio_dentro_do_prazo(
        regras.como_utc(tentativa.iniciada_em),
        tentativa.questionario.tempo_limite_minutos,
        agora(),
        settings.tolerancia_envio_segundos,
    ):
        return False
    tentativa.status = StatusTentativa.EXPIRADA
    tentativa.finalizada_em = agora()
    tentativa.nota = 0.0
    tentativa.acertos = 0
    return True


def _montar_iniciada(t: Tentativa) -> TentativaIniciada:
    """Resposta de início de tentativa: questões sem gabarito e hora de expiração."""
    q = t.questionario
    inicio = regras.como_utc(t.iniciada_em)
    return TentativaIniciada(
        tentativa_id=t.id,
        questionario=QuestionarioResumo.model_validate(q),
        iniciada_em=inicio,
        expira_em=regras.prazo_final(inicio, q.tempo_limite_minutos),
        questoes=[QuestaoParaAluno.model_validate(x) for x in q.questoes],
    )
