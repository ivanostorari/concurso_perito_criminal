"""Emissão e verificação pública de certificados (RN-05).

O QUE FAZ
    - ``emitir``: confere se o aluno cumpriu tudo (100% das aulas + nota mínima nas avaliações
      obrigatórias) e grava o certificado com um código único ``TRL-XXXX-XXXX``.
      Nome do aluno, título e carga horária são COPIADOS no momento da emissão: se o curso mudar
      depois, o certificado continua dizendo o que valia quando foi emitido.
    - ``verificar``: busca pelo código (rota pública, sem login) para qualquer pessoa conferir.

QUANDO MEXER AQUI
    Critérios de elegibilidade: ``regras.pendencias_certificado``. Formato do código: ``regras.gerar_codigo_certificado``.
"""
from sqlalchemy import select
from sqlalchemy.orm import Session

from app.errors import NaoEncontradoError, RegraVioladaError
from app.models import Certificado, Curso, Usuario
from app.services import regras
from app.services.acesso import garantir_matricula
from app.services.aprendizagem import progresso_da_matricula
from app.services.avaliacao import melhor_nota


def emitir(db: Session, aluno: Usuario, curso: Curso) -> Certificado:
    """Emite o certificado. Idempotente: se já existe, devolve o mesmo (mesmo código)."""
    matricula = garantir_matricula(db, aluno, curso)
    existente = db.scalar(select(Certificado).where(Certificado.matricula_id == matricula.id))
    if existente:
        return existente

    _, _, progresso = progresso_da_matricula(db, matricula)
    obrigatorios = situacao_avaliacoes(db, aluno.id, curso)
    pendencias = regras.pendencias_certificado(progresso, obrigatorios)
    if pendencias:
        raise RegraVioladaError("Certificado indisponível: " + "; ".join(pendencias))

    cert = Certificado(
        matricula_id=matricula.id,
        codigo=_codigo_inedito(db),
        nome_aluno=aluno.nome,
        titulo_curso=curso.titulo,
        carga_horaria=curso.carga_horaria,
        nota_final=regras.nota_final(obrigatorios),
    )
    db.add(cert)
    db.commit()
    db.refresh(cert)
    return cert


def verificar(db: Session, codigo: str) -> Certificado:
    """Busca pelo código, aceitando minúsculas e espaços nas pontas."""
    cert = db.scalar(select(Certificado).where(Certificado.codigo == codigo.strip().upper()))
    if cert is None:
        raise NaoEncontradoError("Certificado não encontrado")
    return cert


def situacao_avaliacoes(db: Session, aluno_id: int, curso: Curso) -> list[regras.SituacaoQuestionario]:
    """Melhor nota do aluno em cada avaliação obrigatória do curso."""
    return [
        regras.SituacaoQuestionario(q.titulo, q.nota_minima, melhor_nota(db, q.id, aluno_id))
        for q in curso.questionarios
        if q.obrigatorio_para_certificado
    ]


def _codigo_inedito(db: Session) -> str:
    """Sorteia códigos até achar um que ainda não exista (a colisão é raríssima, mas possível)."""
    while True:
        codigo = regras.gerar_codigo_certificado()
        if not db.scalar(select(Certificado.id).where(Certificado.codigo == codigo)):
            return codigo
