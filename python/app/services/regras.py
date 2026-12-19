"""Regras de negócio PURAS (RN-01 a RN-08) — sem banco, sem HTTP, sem relógio implícito.

O QUE FAZ
    Cada função recebe valores simples e devolve um resultado; nada aqui lê o banco ou a hora atual
    sozinho (quem chama passa ``agora``). Por isso são testadas isoladamente em ``tests/test_regras.py``.

    | Regra | Assunto                                   | Funções                                              |
    |-------|-------------------------------------------|------------------------------------------------------|
    | RN-01 | Progresso do curso                        | calcular_progresso                                   |
    | RN-02 | Correção de quiz/simulado                 | corrigir                                             |
    | RN-03 | Prazo do simulado                         | prazo_final, envio_dentro_do_prazo                   |
    | RN-04 | Quando mostrar o gabarito                 | pode_revelar_gabarito                                |
    | RN-05 | Elegibilidade e nota do certificado       | pendencias_certificado, nota_final, gerar_codigo_... |
    | RN-06 | Validação de PDF enviado                  | validar_pdf                                          |
    | RN-07 | Pomodoro e tempo mínimo por aula          | minutos_creditados, ciclo_vencido, pausa_seguinte,   |
    |       |                                           | pendencia_estudo                                     |
    | RN-08 | Senhas e redefinição                      | validar_senha, hash_token, token_utilizavel          |

QUANDO MEXER AQUI
    Toda mudança de regra começa neste arquivo e no teste correspondente. Depois replique a mudança em
    ``dotnet/src/Trilha.Domain/Regras.cs`` (mesmos nomes, em PascalCase) e em ``RegrasTests.cs``:
    as duas APIs precisam se comportar igual.
"""
import hashlib
import math
import secrets
from dataclasses import dataclass
from datetime import datetime, timedelta, timezone


# ================================================================ Utilitário de datas
def como_utc(dt: datetime) -> datetime:
    """O SQLite devolve datas sem fuso; o sistema grava tudo em UTC, então marcamos como UTC.

    Use sempre que for comparar uma data lida do banco com ``agora()``.
    """
    return dt.replace(tzinfo=timezone.utc) if dt.tzinfo is None else dt


# ================================================================ RN-01 Progresso
def calcular_progresso(aulas_concluidas: int, total_aulas: int) -> int:
    """Percentual inteiro de 0 a 100, arredondado PARA BAIXO: 99,9% não vira 100%.

    Assim "100%" só aparece quando todas as aulas foram concluídas (o certificado depende disso).
    """
    if total_aulas <= 0:
        return 0
    concluidas = max(0, min(aulas_concluidas, total_aulas))
    return math.floor(concluidas * 100 / total_aulas)


# ================================================================ RN-02 Correção
@dataclass(frozen=True)
class QuestaoGabarito:
    """O mínimo de uma questão que a correção precisa conhecer."""

    id: int
    indice_correto: int
    explicacao: str = ""


@dataclass(frozen=True)
class ItemCorrecao:
    """Resultado de uma questão: o que o aluno marcou, o certo e se acertou."""

    questao_id: int
    escolhida: int | None  # None = deixou em branco
    correta: int
    acertou: bool
    explicacao: str


@dataclass(frozen=True)
class ResultadoCorrecao:
    acertos: int
    total: int
    nota: float  # 0 a 100, duas casas
    itens: list[ItemCorrecao]


def corrigir(questoes: list[QuestaoGabarito], respostas: dict[int, int]) -> ResultadoCorrecao:
    """Nota = acertos ÷ total × 100, com 2 casas.

    - Questão em branco conta como erro.
    - Respostas a questões que não pertencem ao questionário são ignoradas (não somam ponto).
    """
    itens: list[ItemCorrecao] = []
    for q in questoes:
        escolhida = respostas.get(q.id)
        acertou = escolhida is not None and escolhida == q.indice_correto
        itens.append(ItemCorrecao(q.id, escolhida, q.indice_correto, acertou, q.explicacao))
    acertos = sum(1 for i in itens if i.acertou)
    total = len(questoes)
    nota = round(acertos * 100 / total, 2) if total else 0.0
    return ResultadoCorrecao(acertos, total, nota, itens)


# ================================================================ RN-03 Prazo do simulado
def prazo_final(iniciada_em: datetime, tempo_limite_minutos: int | None) -> datetime | None:
    """Quando a tentativa vence. None = sem limite de tempo (quizzes)."""
    if not tempo_limite_minutos:
        return None
    return iniciada_em + timedelta(minutes=tempo_limite_minutos)


def envio_dentro_do_prazo(
    iniciada_em: datetime, tempo_limite_minutos: int | None, enviado_em: datetime, tolerancia_segundos: int
) -> bool:
    """True se o envio chegou até o prazo + tolerância (a folga cobre a latência da rede)."""
    prazo = prazo_final(iniciada_em, tempo_limite_minutos)
    if prazo is None:
        return True
    return enviado_em <= prazo + timedelta(seconds=tolerancia_segundos)


# ================================================================ RN-04 Gabarito
def pode_revelar_gabarito(eh_simulado: bool, aprovado: bool, tentativas_usadas: int, max_tentativas: int) -> bool:
    """Quiz é formativo: sempre mostra o gabarito.

    Simulado só mostra quando o aluno foi aprovado ou esgotou as tentativas; antes disso o gabarito
    viraria "cola" para a próxima tentativa.
    """
    if not eh_simulado:
        return True
    return aprovado or tentativas_usadas >= max_tentativas


# ================================================================ RN-05 Certificado
ALFABETO_CODIGO = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"  # sem 0/O e 1/I: evita confusão ao digitar


@dataclass(frozen=True)
class SituacaoQuestionario:
    """Como o aluno está numa avaliação obrigatória."""

    titulo: str
    nota_minima: float
    melhor_nota: float | None  # None = nunca fez


def pendencias_certificado(progresso: int, obrigatorios: list[SituacaoQuestionario]) -> list[str]:
    """Lista vazia = aluno elegível. Senão, um motivo legível por item pendente.

    Exige 100% das aulas e, em cada avaliação obrigatória, melhor nota ≥ nota mínima.
    """
    pendencias: list[str] = []
    if progresso < 100:
        pendencias.append(f"Conclua todas as aulas (progresso atual: {progresso}%)")
    for q in obrigatorios:
        if q.melhor_nota is None:
            pendencias.append(f"Faça a avaliação '{q.titulo}'")
        elif q.melhor_nota < q.nota_minima:
            pendencias.append(f"Atinja {q.nota_minima:g} em '{q.titulo}' (melhor nota: {q.melhor_nota:g})")
    return pendencias


def nota_final(obrigatorios: list[SituacaoQuestionario]) -> float | None:
    """Média simples das melhores notas nas avaliações obrigatórias (impressa no certificado)."""
    notas = [q.melhor_nota for q in obrigatorios if q.melhor_nota is not None]
    return round(sum(notas) / len(notas), 2) if notas else None


def gerar_codigo_certificado() -> str:
    """Código público de verificação no formato TRL-XXXX-XXXX (32⁸ ≈ 1,1 trilhão de combinações)."""
    bruto = "".join(secrets.choice(ALFABETO_CODIGO) for _ in range(8))
    return f"TRL-{bruto[:4]}-{bruto[4:]}"


# ================================================================ RN-06 Validação de PDF
ASSINATURA_PDF = b"%PDF-"  # todo PDF começa com estes bytes ("magic bytes")


def validar_pdf(nome_arquivo: str, primeiros_bytes: bytes, tamanho: int, limite_bytes: int) -> str | None:
    """None = arquivo aceito; senão, a mensagem de erro.

    Confere a extensão E a assinatura do conteúdo: renomear um .exe para .pdf não passa.
    """
    if not nome_arquivo.lower().endswith(".pdf"):
        return "Apenas arquivos .pdf são aceitos"
    if tamanho == 0:
        return "Arquivo vazio"
    if tamanho > limite_bytes:
        return f"Arquivo excede o limite de {limite_bytes // (1024 * 1024)} MB"
    if not primeiros_bytes.startswith(ASSINATURA_PDF):
        return "O conteúdo do arquivo não é um PDF válido"
    return None


# ================================================================ RN-07 Pomodoro e tempo mínimo por aula
def minutos_creditados(iniciada_em: datetime, finalizada_em: datetime, duracao_planejada: int) -> int:
    """Minutos inteiros de foco entre início e fim, limitados à duração do ciclo.

    Exemplos: interrompido aos 12 min → 12; esquecido aberto por 2 h → só os 25 planejados.
    """
    segundos = (finalizada_em - iniciada_em).total_seconds()
    segundos = max(0.0, min(segundos, duracao_planejada * 60))
    return int(segundos // 60)


def ciclo_vencido(iniciada_em: datetime, duracao_planejada: int, agora: datetime, tolerancia_segundos: int) -> bool:
    """True se o ciclo já passou do fim planejado (+ tolerância) e deve ser fechado automaticamente."""
    return agora > iniciada_em + timedelta(minutes=duracao_planejada, seconds=tolerancia_segundos)


def pausa_seguinte(ciclos_completos: int, curta: int, longa: int, ciclos_ate_longa: int) -> int:
    """Minutos da próxima pausa: longa depois do 4º, 8º, 12º... ciclo completo; curta nos demais."""
    if ciclos_completos > 0 and ciclos_completos % ciclos_ate_longa == 0:
        return longa
    return curta


def pendencia_estudo(minutos_estudados: int, minimo: int) -> str | None:
    """None = pode concluir a aula. Senão, a mensagem dizendo quanto falta."""
    if minutos_estudados >= minimo:
        return None
    faltam = minimo - minutos_estudados
    return (
        f"Estude pelo menos {minimo} min desta aula antes de concluí-la "
        f"(registrados: {minutos_estudados} min, faltam {faltam} min). Use o cronômetro Pomodoro."
    )


# ================================================================ RN-08 Senhas e redefinição
SENHA_MIN, SENHA_MAX = 8, 128


def validar_senha(senha: str, email: str = "") -> str | None:
    """None = senha aceita. Regras: 8 a 128 caracteres, com letra e número, sem conter o usuário do e-mail.

    Ex.: para ``joao.silva@x.com``, a senha ``joao.silva2026`` é recusada.
    """
    if len(senha) < SENHA_MIN:
        return f"A senha precisa ter pelo menos {SENHA_MIN} caracteres"
    if len(senha) > SENHA_MAX:
        return f"A senha pode ter no máximo {SENHA_MAX} caracteres"
    if not any(c.isalpha() for c in senha) or not any(c.isdigit() for c in senha):
        return "A senha precisa ter letras e números"
    usuario = email.split("@")[0].lower()
    if len(usuario) >= 3 and usuario in senha.lower():
        return "A senha não pode conter o seu nome de usuário do e-mail"
    return None


def hash_token(token: str) -> str:
    """SHA-256 em hexadecimal. O banco guarda só isto; o token em si existe apenas no e-mail."""
    return hashlib.sha256(token.encode()).hexdigest()


def token_utilizavel(expira_em: datetime, usado_em: datetime | None, agora: datetime) -> bool:
    """Um token de redefinição vale uma única vez e só até expirar."""
    return usado_em is None and agora <= expira_em
