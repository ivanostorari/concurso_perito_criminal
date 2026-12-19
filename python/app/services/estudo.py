"""Cronômetro Pomodoro por aula e controle do tempo mínimo de estudo (RN-07).

O QUE FAZ
    O tempo de estudo é medido pelo SERVIDOR, não pelo navegador ou celular:

      1. ``iniciar``    → grava o início de um ciclo de foco (25 min) na tabela ``sessoes_estudo``.
      2. O app mostra a contagem regressiva a partir de ``termina_em`` (vem na resposta).
      3. ``finalizar``  → grava o fim e credita os minutos reais, limitados aos 25 do ciclo.
      4. ``consultar``  → quanto já foi estudado nesta aula, quanto falta e se há ciclo aberto.

    A aula só pode ser concluída com ``settings.minutos_minimos_por_aula`` (20) minutos creditados;
    quem confere isso é ``aprendizagem.concluir_aula``.

    Regras extras:
      - Cada aluno tem no máximo UM ciclo aberto por vez (em qualquer aula do curso).
      - Ciclo esquecido aberto é fechado automaticamente, creditando no máximo os 25 min.

QUANDO MEXER AQUI
    Tempos (foco, pausas, mínimo): ``config.py``. Cálculo dos minutos: ``regras.py`` (RN-07).
"""
from datetime import timedelta

from sqlalchemy import func, select
from sqlalchemy.orm import Session

from app.config import settings
from app.errors import AcessoNegadoError, RegraVioladaError
from app.models import Aula, Matricula, SessaoEstudo, Usuario, agora
from app.schemas import EstadoEstudo, SessaoAberta
from app.services import regras
from app.services.acesso import garantir_matricula, obter


# ================================================================ Operações públicas
def consultar(db: Session, aluno: Usuario, aula: Aula) -> EstadoEstudo:
    """Situação do aluno nesta aula. Antes, fecha um ciclo que tenha ficado esquecido aberto."""
    matricula = garantir_matricula(db, aluno, aula.modulo.curso)
    aberta = _sessao_aberta(db, matricula.id)
    if aberta is not None and _vencida(aberta):
        _fechar(aberta)
        db.commit()
    return estado(db, matricula, aula)


def iniciar(db: Session, aluno: Usuario, aula: Aula) -> EstadoEstudo:
    """Inicia um ciclo de foco.

    - Já há ciclo aberto NESTA aula e no prazo → retoma o mesmo (não cria outro).
    - Há ciclo aberto em OUTRA aula (ou vencido) → encerra, credita o que foi feito e abre um novo.
    """
    matricula = garantir_matricula(db, aluno, aula.modulo.curso)
    aberta = _sessao_aberta(db, matricula.id)
    if aberta is not None:
        if aberta.aula_id == aula.id and not _vencida(aberta):
            return estado(db, matricula, aula)
        _fechar(aberta)

    db.add(SessaoEstudo(
        matricula_id=matricula.id,
        aula_id=aula.id,
        duracao_planejada_minutos=settings.pomodoro_foco_minutos,
    ))
    db.commit()
    return estado(db, matricula, aula)


def finalizar(db: Session, aluno: Usuario, sessao_id: int) -> EstadoEstudo:
    """Encerra o ciclo (no fim dos 25 min ou antes) e credita os minutos reais de foco."""
    sessao = obter(db, SessaoEstudo, sessao_id, "Ciclo de estudo não encontrado")
    matricula = db.get(Matricula, sessao.matricula_id)
    if matricula.aluno_id != aluno.id:
        raise AcessoNegadoError("Este ciclo pertence a outro aluno")
    if sessao.finalizada_em is not None:
        raise RegraVioladaError("Este ciclo já foi encerrado")
    _fechar(sessao)
    db.commit()
    return estado(db, matricula, db.get(Aula, sessao.aula_id))


# ================================================================ Consultas usadas por outros serviços
def minutos_na_aula(db: Session, matricula_id: int, aula_id: int) -> int:
    """Total de minutos de foco creditados nesta aula."""
    return _soma_minutos(db, SessaoEstudo.matricula_id == matricula_id, SessaoEstudo.aula_id == aula_id)


def minutos_na_matricula(db: Session, matricula_id: int) -> int:
    """Total de minutos de foco no curso inteiro (aparece em "Meus estudos" e no painel do professor)."""
    return _soma_minutos(db, SessaoEstudo.matricula_id == matricula_id)


def estado(db: Session, matricula: Matricula, aula: Aula) -> EstadoEstudo:
    """Monta a resposta ``EstadoEstudo`` que o app usa para desenhar o cronômetro e o botão "Concluir"."""
    minutos = minutos_na_aula(db, matricula.id, aula.id)
    minimo = settings.minutos_minimos_por_aula
    # Ciclo "completo" = durou os 25 min inteiros; é o que conta para a pausa longa
    ciclos = db.scalar(
        select(func.count(SessaoEstudo.id)).where(
            SessaoEstudo.matricula_id == matricula.id,
            SessaoEstudo.aula_id == aula.id,
            SessaoEstudo.minutos_creditados >= SessaoEstudo.duracao_planejada_minutos,
        )
    ) or 0

    aberta = _sessao_aberta(db, matricula.id)
    sessao = None
    if aberta is not None and aberta.aula_id == aula.id:
        inicio = regras.como_utc(aberta.iniciada_em)
        sessao = SessaoAberta(
            id=aberta.id,
            iniciada_em=inicio,
            termina_em=inicio + timedelta(minutes=aberta.duracao_planejada_minutos),
        )

    return EstadoEstudo(
        aula_id=aula.id,
        minutos_estudados=minutos,
        minimo_minutos=minimo,
        faltam_minutos=max(0, minimo - minutos),
        pode_concluir=regras.pendencia_estudo(minutos, minimo) is None,
        ciclos_completos=ciclos,
        foco_minutos=settings.pomodoro_foco_minutos,
        proxima_pausa_minutos=regras.pausa_seguinte(
            ciclos,
            settings.pomodoro_pausa_curta_minutos,
            settings.pomodoro_pausa_longa_minutos,
            settings.pomodoro_ciclos_ate_pausa_longa,
        ),
        sessao_aberta=sessao,
    )


# ================================================================ Auxiliares
def _sessao_aberta(db: Session, matricula_id: int) -> SessaoEstudo | None:
    """O ciclo ainda sem ``finalizada_em`` deste aluno neste curso (no máximo um)."""
    return db.scalar(
        select(SessaoEstudo).where(SessaoEstudo.matricula_id == matricula_id, SessaoEstudo.finalizada_em.is_(None))
    )


def _vencida(sessao: SessaoEstudo) -> bool:
    """O ciclo passou do fim planejado + tolerância?"""
    return regras.ciclo_vencido(
        regras.como_utc(sessao.iniciada_em),
        sessao.duracao_planejada_minutos,
        agora(),
        settings.tolerancia_envio_segundos,
    )


def _fechar(sessao: SessaoEstudo) -> None:
    """Grava o fim do ciclo e calcula os minutos creditados (sem commit: quem chama decide)."""
    fim = agora()
    sessao.finalizada_em = fim
    sessao.minutos_creditados = regras.minutos_creditados(
        regras.como_utc(sessao.iniciada_em), fim, sessao.duracao_planejada_minutos
    )


def _soma_minutos(db: Session, *filtros) -> int:
    """SUM(minutos_creditados) com os filtros dados; 0 quando não há ciclos."""
    return db.scalar(select(func.coalesce(func.sum(SessaoEstudo.minutos_creditados), 0)).where(*filtros)) or 0
