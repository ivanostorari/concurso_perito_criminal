"""Entidades do domínio = tabelas do banco (SQLAlchemy 2.0).

O QUE FAZ
    Cada classe é uma tabela; cada ``Mapped[...]`` é uma coluna. As ``relationship`` permitem navegar
    entre objetos (``curso.modulos``, ``aula.modulo.curso``) sem escrever JOIN à mão.

    Mapa das tabelas (15):
      usuarios ─┬─ tokens_redefinicao                       (RN-08)
                ├─ cursos ─┬─ modulos ── aulas
                │          ├─ materiais (PDF)               (RN-06)
                │          └─ questionarios ── questoes
                ├─ matriculas ─┬─ progresso_aulas           (RN-01)
                │              ├─ sessoes_estudo (Pomodoro) (RN-07)
                │              └─ certificados              (RN-05)
                ├─ tentativas                               (RN-02/03/04)
                └─ topicos ── respostas (fórum)

    Datas são sempre gravadas em UTC (função ``agora``). Enums são gravados como texto.

QUANDO MEXER AQUI
    1. Adicione/alterar a coluna aqui.
    2. Faça o mesmo em ``dotnet/src/Trilha.Domain/Entidades.cs`` e no ``TrilhaDbContext`` (paridade).
    3. Banco já existente: rode uma migração (Alembic) ou apague ``trilha.db`` em desenvolvimento.
"""
from __future__ import annotations

import enum
from datetime import datetime, timezone

from sqlalchemy import JSON, Boolean, DateTime, Enum, Float, ForeignKey, Integer, String, Text, UniqueConstraint
from sqlalchemy.orm import Mapped, mapped_column, relationship

from app.database import Base


def agora() -> datetime:
    """Hora atual em UTC. Use esta função (e não ``datetime.now()``) em todo o sistema."""
    return datetime.now(timezone.utc)


# ---------------------------------------------------------------- Enums
class Papel(str, enum.Enum):
    ALUNO = "Aluno"
    PROFESSOR = "Professor"
    ADMIN = "Admin"


class StatusCurso(str, enum.Enum):
    RASCUNHO = "Rascunho"
    PUBLICADO = "Publicado"
    ARQUIVADO = "Arquivado"


class TipoAula(str, enum.Enum):
    VIDEO = "Video"
    TEXTO = "Texto"


class TipoQuestionario(str, enum.Enum):
    QUIZ = "Quiz"
    SIMULADO = "Simulado"


class StatusTentativa(str, enum.Enum):
    EM_ANDAMENTO = "EmAndamento"
    FINALIZADA = "Finalizada"
    EXPIRADA = "Expirada"


# ---------------------------------------------------------------- Usuários
class Usuario(Base):
    """Conta de acesso. ``papel`` define o que a pessoa pode fazer (ver ``services/acesso.py``)."""

    __tablename__ = "usuarios"

    id: Mapped[int] = mapped_column(primary_key=True)
    nome: Mapped[str] = mapped_column(String(120))
    email: Mapped[str] = mapped_column(String(180), unique=True, index=True)
    senha_hash: Mapped[str] = mapped_column(String(255))
    papel: Mapped[Papel] = mapped_column(Enum(Papel), default=Papel.ALUNO)
    criado_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=agora)
    # Incrementada a cada troca de senha: tokens JWT emitidos antes deixam de valer
    versao_token: Mapped[int] = mapped_column(Integer, default=0)
    # Versão do aviso de privacidade em vigor quando a conta foi criada (LGPD: registro de que foi informado)
    aviso_privacidade_versao: Mapped[str | None] = mapped_column(String(20), nullable=True)


class TokenRedefinicao(Base):
    """Pedido de redefinição de senha. Guardamos só o HASH do token: quem ler o banco não consegue usá-lo."""

    __tablename__ = "tokens_redefinicao"

    id: Mapped[int] = mapped_column(primary_key=True)
    usuario_id: Mapped[int] = mapped_column(ForeignKey("usuarios.id", ondelete="CASCADE"), index=True)
    token_hash: Mapped[str] = mapped_column(String(64), unique=True, index=True)
    criado_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=agora)
    expira_em: Mapped[datetime] = mapped_column(DateTime(timezone=True))
    usado_em: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), nullable=True)


# ---------------------------------------------------------------- Conteúdo
class Curso(Base):
    """Curso com módulos e aulas. Nasce em Rascunho; só aparece no catálogo depois de publicado."""

    __tablename__ = "cursos"

    id: Mapped[int] = mapped_column(primary_key=True)
    titulo: Mapped[str] = mapped_column(String(160))
    descricao: Mapped[str] = mapped_column(Text, default="")
    categoria: Mapped[str] = mapped_column(String(60), index=True)
    carga_horaria: Mapped[int] = mapped_column(Integer, default=0)  # horas, impressa no certificado
    status: Mapped[StatusCurso] = mapped_column(Enum(StatusCurso), default=StatusCurso.RASCUNHO)
    professor_id: Mapped[int] = mapped_column(ForeignKey("usuarios.id"))
    criado_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=agora)

    professor: Mapped[Usuario] = relationship()
    modulos: Mapped[list[Modulo]] = relationship(
        back_populates="curso", cascade="all, delete-orphan", order_by="Modulo.ordem"
    )
    materiais: Mapped[list[Material]] = relationship(back_populates="curso", cascade="all, delete-orphan")
    questionarios: Mapped[list[Questionario]] = relationship(back_populates="curso", cascade="all, delete-orphan")

    @property
    def aulas(self) -> list[Aula]:
        return [a for m in self.modulos for a in m.aulas]


class Modulo(Base):
    __tablename__ = "modulos"

    id: Mapped[int] = mapped_column(primary_key=True)
    curso_id: Mapped[int] = mapped_column(ForeignKey("cursos.id", ondelete="CASCADE"))
    titulo: Mapped[str] = mapped_column(String(160))
    ordem: Mapped[int] = mapped_column(Integer, default=1)

    curso: Mapped[Curso] = relationship(back_populates="modulos")
    aulas: Mapped[list[Aula]] = relationship(
        back_populates="modulo", cascade="all, delete-orphan", order_by="Aula.ordem"
    )


class Aula(Base):
    __tablename__ = "aulas"

    id: Mapped[int] = mapped_column(primary_key=True)
    modulo_id: Mapped[int] = mapped_column(ForeignKey("modulos.id", ondelete="CASCADE"))
    titulo: Mapped[str] = mapped_column(String(160))
    tipo: Mapped[TipoAula] = mapped_column(Enum(TipoAula), default=TipoAula.VIDEO)
    video_url: Mapped[str | None] = mapped_column(String(500), nullable=True)
    conteudo: Mapped[str] = mapped_column(Text, default="")
    duracao_minutos: Mapped[int] = mapped_column(Integer, default=0)
    ordem: Mapped[int] = mapped_column(Integer, default=1)

    modulo: Mapped[Modulo] = relationship(back_populates="aulas")


class Material(Base):
    """Material de apoio em PDF, vinculado ao curso e opcionalmente a uma aula."""

    __tablename__ = "materiais"

    id: Mapped[int] = mapped_column(primary_key=True)
    curso_id: Mapped[int] = mapped_column(ForeignKey("cursos.id", ondelete="CASCADE"))
    aula_id: Mapped[int | None] = mapped_column(ForeignKey("aulas.id", ondelete="SET NULL"), nullable=True)
    titulo: Mapped[str] = mapped_column(String(160))
    nome_original: Mapped[str] = mapped_column(String(255))
    caminho_arquivo: Mapped[str] = mapped_column(String(500))  # nome interno (GUID), nunca o nome enviado
    tamanho_bytes: Mapped[int] = mapped_column(Integer)
    enviado_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=agora)

    curso: Mapped[Curso] = relationship(back_populates="materiais")


# ---------------------------------------------------------------- Matrícula e progresso
class Matricula(Base):
    """Vínculo aluno ↔ curso. Progresso, Pomodoro e certificado pendem da matrícula."""

    __tablename__ = "matriculas"
    __table_args__ = (UniqueConstraint("aluno_id", "curso_id", name="uq_matricula_aluno_curso"),)

    id: Mapped[int] = mapped_column(primary_key=True)
    aluno_id: Mapped[int] = mapped_column(ForeignKey("usuarios.id"))
    curso_id: Mapped[int] = mapped_column(ForeignKey("cursos.id", ondelete="CASCADE"))
    matriculado_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=agora)
    concluido_em: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), nullable=True)

    aluno: Mapped[Usuario] = relationship()
    curso: Mapped[Curso] = relationship()
    aulas_concluidas: Mapped[list[ProgressoAula]] = relationship(
        back_populates="matricula", cascade="all, delete-orphan"
    )


class ProgressoAula(Base):
    __tablename__ = "progresso_aulas"
    __table_args__ = (UniqueConstraint("matricula_id", "aula_id", name="uq_progresso"),)

    id: Mapped[int] = mapped_column(primary_key=True)
    matricula_id: Mapped[int] = mapped_column(ForeignKey("matriculas.id", ondelete="CASCADE"))
    aula_id: Mapped[int] = mapped_column(ForeignKey("aulas.id", ondelete="CASCADE"))
    concluida_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=agora)

    matricula: Mapped[Matricula] = relationship(back_populates="aulas_concluidas")


class SessaoEstudo(Base):
    """Um ciclo de foco do Pomodoro numa aula. O tempo é medido pelo SERVIDOR
    (início e fim gravados aqui), então o aluno não consegue 'inventar' minutos pelo navegador."""

    __tablename__ = "sessoes_estudo"

    id: Mapped[int] = mapped_column(primary_key=True)
    matricula_id: Mapped[int] = mapped_column(ForeignKey("matriculas.id", ondelete="CASCADE"), index=True)
    aula_id: Mapped[int] = mapped_column(ForeignKey("aulas.id", ondelete="CASCADE"), index=True)
    iniciada_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=agora)
    finalizada_em: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), nullable=True)
    duracao_planejada_minutos: Mapped[int] = mapped_column(Integer)
    minutos_creditados: Mapped[int] = mapped_column(Integer, default=0)


# ---------------------------------------------------------------- Avaliações
class Questionario(Base):
    """Quiz (formativo) ou Simulado (com tempo-limite). Ver regras RN-02 a RN-04."""

    __tablename__ = "questionarios"

    id: Mapped[int] = mapped_column(primary_key=True)
    curso_id: Mapped[int] = mapped_column(ForeignKey("cursos.id", ondelete="CASCADE"))
    titulo: Mapped[str] = mapped_column(String(160))
    tipo: Mapped[TipoQuestionario] = mapped_column(Enum(TipoQuestionario), default=TipoQuestionario.QUIZ)
    nota_minima: Mapped[float] = mapped_column(Float, default=70.0)
    max_tentativas: Mapped[int] = mapped_column(Integer, default=3)
    tempo_limite_minutos: Mapped[int | None] = mapped_column(Integer, nullable=True)  # obrigatório p/ simulado
    obrigatorio_para_certificado: Mapped[bool] = mapped_column(Boolean, default=True)

    curso: Mapped[Curso] = relationship(back_populates="questionarios")
    questoes: Mapped[list[Questao]] = relationship(
        back_populates="questionario", cascade="all, delete-orphan", order_by="Questao.ordem"
    )


class Questao(Base):
    __tablename__ = "questoes"

    id: Mapped[int] = mapped_column(primary_key=True)
    questionario_id: Mapped[int] = mapped_column(ForeignKey("questionarios.id", ondelete="CASCADE"))
    enunciado: Mapped[str] = mapped_column(Text)
    alternativas: Mapped[list[str]] = mapped_column(JSON)
    indice_correto: Mapped[int] = mapped_column(Integer)
    explicacao: Mapped[str] = mapped_column(Text, default="")
    ordem: Mapped[int] = mapped_column(Integer, default=1)

    questionario: Mapped[Questionario] = relationship(back_populates="questoes")


class Tentativa(Base):
    """Uma resolução de questionário por um aluno: EmAndamento → Finalizada ou Expirada."""

    __tablename__ = "tentativas"

    id: Mapped[int] = mapped_column(primary_key=True)
    questionario_id: Mapped[int] = mapped_column(ForeignKey("questionarios.id", ondelete="CASCADE"))
    aluno_id: Mapped[int] = mapped_column(ForeignKey("usuarios.id"))
    iniciada_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=agora)
    finalizada_em: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), nullable=True)
    status: Mapped[StatusTentativa] = mapped_column(Enum(StatusTentativa), default=StatusTentativa.EM_ANDAMENTO)
    respostas: Mapped[dict] = mapped_column(JSON, default=dict)  # {"questao_id": indice_escolhido}
    acertos: Mapped[int] = mapped_column(Integer, default=0)
    nota: Mapped[float] = mapped_column(Float, default=0.0)

    questionario: Mapped[Questionario] = relationship()


# ---------------------------------------------------------------- Fórum
class Topico(Base):
    __tablename__ = "topicos"

    id: Mapped[int] = mapped_column(primary_key=True)
    curso_id: Mapped[int] = mapped_column(ForeignKey("cursos.id", ondelete="CASCADE"))
    aula_id: Mapped[int | None] = mapped_column(ForeignKey("aulas.id", ondelete="SET NULL"), nullable=True)
    autor_id: Mapped[int] = mapped_column(ForeignKey("usuarios.id"))
    titulo: Mapped[str] = mapped_column(String(200))
    conteudo: Mapped[str] = mapped_column(Text)
    resolvido: Mapped[bool] = mapped_column(Boolean, default=False)
    criado_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=agora)

    autor: Mapped[Usuario] = relationship()
    respostas: Mapped[list[Resposta]] = relationship(
        back_populates="topico", cascade="all, delete-orphan", order_by="Resposta.criado_em"
    )


class Resposta(Base):
    __tablename__ = "respostas"

    id: Mapped[int] = mapped_column(primary_key=True)
    topico_id: Mapped[int] = mapped_column(ForeignKey("topicos.id", ondelete="CASCADE"))
    autor_id: Mapped[int] = mapped_column(ForeignKey("usuarios.id"))
    conteudo: Mapped[str] = mapped_column(Text)
    eh_solucao: Mapped[bool] = mapped_column(Boolean, default=False)
    criado_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=agora)

    autor: Mapped[Usuario] = relationship()
    topico: Mapped[Topico] = relationship(back_populates="respostas")


# ---------------------------------------------------------------- Certificado
class Certificado(Base):
    """Documento emitido uma única vez por matrícula; os dados são copiados na emissão (imutável)."""

    __tablename__ = "certificados"

    id: Mapped[int] = mapped_column(primary_key=True)
    matricula_id: Mapped[int] = mapped_column(ForeignKey("matriculas.id"), unique=True)
    codigo: Mapped[str] = mapped_column(String(20), unique=True, index=True)
    emitido_em: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=agora)
    nome_aluno: Mapped[str] = mapped_column(String(120))     # gravado na emissão (documento imutável)
    titulo_curso: Mapped[str] = mapped_column(String(160))
    carga_horaria: Mapped[int] = mapped_column(Integer)
    nota_final: Mapped[float | None] = mapped_column(Float, nullable=True)
