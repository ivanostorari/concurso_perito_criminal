"""DTOs da API (Pydantic v2): o formato exato do JSON que entra e sai.

O QUE FAZ
    - Classes ``*Entrada``: validam o corpo da requisição ANTES de chegar à rota. Campo faltando ou fora
      do limite → 422 automático, com a lista de erros.
    - Classes ``*Saida`` / ``*Resumo`` / ``*Detalhe``: definem o que a API devolve. Herdam de ``Saida``,
      que permite montar o DTO direto de uma entidade (``Modelo.model_validate(entidade)``).

    Os nomes dos campos são o CONTRATO com o app MAUI e com a API C# (JSON em snake_case).

QUANDO MEXER AQUI
    Mudou um campo? Atualize também ``dotnet/src/Trilha.Api/Dtos.cs`` e ``mobile/.../Models/Dtos.cs``.
    Campo novo na saída deve ter valor padrão para não quebrar versões antigas do app.
"""
from datetime import datetime

from pydantic import BaseModel, ConfigDict, EmailStr, Field, field_validator, model_validator

from app.models import Papel, StatusCurso, StatusTentativa, TipoAula, TipoQuestionario


class Saida(BaseModel):
    """Base dos DTOs de saída: ``from_attributes`` lê os campos direto dos atributos da entidade ORM."""

    model_config = ConfigDict(from_attributes=True)


# ---------------------------------------------------------------- Auth
class RegistroEntrada(BaseModel):
    nome: str = Field(min_length=2, max_length=120)
    email: EmailStr
    senha: str = Field(min_length=8, max_length=128)
    # Cadastro público só cria Aluno ou Professor; Admin é criado pelo seed/console
    papel: Papel = Papel.ALUNO

    @field_validator("papel")
    @classmethod
    def sem_admin(cls, v: Papel) -> Papel:
        if v == Papel.ADMIN:
            raise ValueError("Não é possível se cadastrar como Admin")
        return v


class EsqueciSenhaEntrada(BaseModel):
    email: EmailStr


class RedefinirSenhaEntrada(BaseModel):
    token: str = Field(min_length=20, max_length=200)
    nova_senha: str = Field(max_length=128)


class AlterarSenhaEntrada(BaseModel):
    senha_atual: str
    nova_senha: str = Field(max_length=128)


class MensagemSaida(BaseModel):
    mensagem: str


class LoginEntrada(BaseModel):
    email: EmailStr
    senha: str


class ExcluirContaEntrada(BaseModel):
    senha: str = Field(min_length=1, max_length=128)


class UsuarioSaida(Saida):
    id: int
    nome: str
    email: str
    papel: Papel


class TokenSaida(BaseModel):
    access_token: str
    token_type: str = "bearer"
    expira_em: datetime
    usuario: UsuarioSaida


# ---------------------------------------------------------------- Cursos
class CursoEntrada(BaseModel):
    titulo: str = Field(min_length=3, max_length=160)
    descricao: str = ""
    categoria: str = Field(min_length=2, max_length=60)
    carga_horaria: int = Field(ge=0, le=2000)


class ModuloEntrada(BaseModel):
    titulo: str = Field(min_length=2, max_length=160)
    ordem: int = Field(default=1, ge=1)


class AulaEntrada(BaseModel):
    titulo: str = Field(min_length=2, max_length=160)
    tipo: TipoAula = TipoAula.VIDEO
    video_url: str | None = None
    conteudo: str = ""
    duracao_minutos: int = Field(default=0, ge=0)
    ordem: int = Field(default=1, ge=1)

    @model_validator(mode="after")
    def video_exige_url(self):
        if self.tipo == TipoAula.VIDEO and not self.video_url:
            raise ValueError("Aula do tipo Video exige video_url")
        return self


class AulaResumo(Saida):
    id: int
    titulo: str
    tipo: TipoAula
    duracao_minutos: int
    ordem: int


class AulaDetalhe(AulaResumo):
    modulo_id: int
    video_url: str | None
    conteudo: str


class ModuloSaida(Saida):
    id: int
    titulo: str
    ordem: int
    aulas: list[AulaResumo] = []


class CursoResumo(Saida):
    id: int
    titulo: str
    descricao: str
    categoria: str
    carga_horaria: int
    status: StatusCurso
    professor_id: int


class CursoDetalhe(CursoResumo):
    modulos: list[ModuloSaida] = []
    total_aulas: int = 0


# ---------------------------------------------------------------- Materiais
class MaterialSaida(Saida):
    id: int
    curso_id: int
    aula_id: int | None
    titulo: str
    nome_original: str
    tamanho_bytes: int
    enviado_em: datetime


# ---------------------------------------------------------------- Matrícula
class MatriculaSaida(BaseModel):
    id: int
    curso: CursoResumo
    matriculado_em: datetime
    concluido_em: datetime | None
    aulas_concluidas: int
    total_aulas: int
    progresso: int  # 0..100
    minutos_estudados: int = 0  # foco acumulado no Pomodoro, somando todas as aulas
    aulas_concluidas_ids: list[int] = []  # para o app marcar ✓ em cada aula


# ---------------------------------------------------------------- Pomodoro
class SessaoAberta(BaseModel):
    id: int
    iniciada_em: datetime
    termina_em: datetime


class EstadoEstudo(BaseModel):
    """Situação do aluno numa aula: quanto já estudou, quanto falta e o ciclo em andamento."""
    aula_id: int
    minutos_estudados: int
    minimo_minutos: int
    faltam_minutos: int
    pode_concluir: bool
    ciclos_completos: int
    foco_minutos: int
    proxima_pausa_minutos: int
    sessao_aberta: SessaoAberta | None


# ---------------------------------------------------------------- Questionários
class QuestaoEntrada(BaseModel):
    enunciado: str = Field(min_length=3)
    alternativas: list[str] = Field(min_length=2, max_length=6)
    indice_correto: int = Field(ge=0)
    explicacao: str = ""

    @model_validator(mode="after")
    def indice_valido(self):
        if self.indice_correto >= len(self.alternativas):
            raise ValueError("indice_correto fora do intervalo de alternativas")
        return self


class QuestionarioEntrada(BaseModel):
    titulo: str = Field(min_length=3, max_length=160)
    tipo: TipoQuestionario = TipoQuestionario.QUIZ
    nota_minima: float = Field(default=70.0, ge=0, le=100)
    max_tentativas: int = Field(default=3, ge=1, le=20)
    tempo_limite_minutos: int | None = Field(default=None, ge=1, le=600)
    obrigatorio_para_certificado: bool = True
    questoes: list[QuestaoEntrada] = Field(min_length=1)

    @model_validator(mode="after")
    def simulado_exige_tempo(self):
        if self.tipo == TipoQuestionario.SIMULADO and not self.tempo_limite_minutos:
            raise ValueError("Simulado exige tempo_limite_minutos")
        return self


class QuestionarioResumo(Saida):
    id: int
    titulo: str
    tipo: TipoQuestionario
    nota_minima: float
    max_tentativas: int
    tempo_limite_minutos: int | None
    obrigatorio_para_certificado: bool


class QuestaoParaAluno(Saida):
    """Questão SEM o gabarito — é o que o aluno recebe ao iniciar a tentativa."""
    id: int
    enunciado: str
    alternativas: list[str]


class TentativaIniciada(BaseModel):
    tentativa_id: int
    questionario: QuestionarioResumo
    iniciada_em: datetime
    expira_em: datetime | None
    questoes: list[QuestaoParaAluno]


class EnvioRespostas(BaseModel):
    respostas: dict[int, int]  # questao_id -> índice da alternativa escolhida


class CorrecaoQuestao(BaseModel):
    questao_id: int
    escolhida: int | None
    correta: int
    acertou: bool
    explicacao: str


class ResultadoTentativa(BaseModel):
    tentativa_id: int
    status: StatusTentativa
    acertos: int
    total: int
    nota: float
    aprovado: bool
    correcao: list[CorrecaoQuestao]


class TentativaSaida(Saida):
    id: int
    status: StatusTentativa
    iniciada_em: datetime
    finalizada_em: datetime | None
    acertos: int
    nota: float


# ---------------------------------------------------------------- Fórum
class TopicoEntrada(BaseModel):
    titulo: str = Field(min_length=5, max_length=200)
    conteudo: str = Field(min_length=5)
    aula_id: int | None = None


class RespostaEntrada(BaseModel):
    conteudo: str = Field(min_length=2)


class RespostaSaida(Saida):
    id: int
    autor: UsuarioSaida
    conteudo: str
    eh_solucao: bool
    criado_em: datetime


class TopicoResumo(Saida):
    id: int
    curso_id: int
    aula_id: int | None
    titulo: str
    autor: UsuarioSaida
    resolvido: bool
    criado_em: datetime
    total_respostas: int = 0


class TopicoDetalhe(TopicoResumo):
    conteudo: str
    respostas: list[RespostaSaida] = []


# ---------------------------------------------------------------- Certificado
class CertificadoSaida(Saida):
    codigo: str
    nome_aluno: str
    titulo_curso: str
    carga_horaria: int
    nota_final: float | None
    emitido_em: datetime


# ---------------------------------------------------------------- Painel do professor
class DesempenhoQuestionario(BaseModel):
    questionario_id: int
    titulo: str
    tipo: TipoQuestionario
    tentativas: int
    media_nota: float | None
    taxa_aprovacao: float | None  # % de alunos que já atingiram a nota mínima


class AlunoNoPainel(BaseModel):
    aluno_id: int
    nome: str
    progresso: int
    concluido: bool
    minutos_foco: int = 0


class PainelCurso(BaseModel):
    curso_id: int
    titulo: str
    matriculados: int
    concluintes: int
    progresso_medio: float
    certificados_emitidos: int
    topicos_sem_resposta: int
    questionarios: list[DesempenhoQuestionario]
    alunos: list[AlunoNoPainel]
