"""Testes unitários das regras puras — mesmos casos de Trilha.Tests/RegrasTests.cs."""
from datetime import datetime, timedelta, timezone

import pytest

from app.services import regras
from app.services.regras import QuestaoGabarito, SituacaoQuestionario


@pytest.mark.parametrize(
    "feitas,total,esperado",
    [(0, 4, 0), (1, 4, 25), (2, 3, 66), (3, 3, 100), (5, 3, 100), (0, 0, 0), (-1, 4, 0)],
)
def test_progresso(feitas, total, esperado):
    assert regras.calcular_progresso(feitas, total) == esperado


def test_progresso_arredonda_para_baixo_e_nao_chega_a_100_antes_da_hora():
    assert regras.calcular_progresso(999, 1000) == 99


def test_correcao_conta_branco_como_erro_e_ignora_questao_estranha():
    gabarito = [QuestaoGabarito(1, 0), QuestaoGabarito(2, 2), QuestaoGabarito(3, 1)]
    r = regras.corrigir(gabarito, {1: 0, 2: 1, 99: 3})  # 3 em branco, 99 não existe
    assert (r.acertos, r.total, r.nota) == (1, 3, 33.33)
    assert [i.acertou for i in r.itens] == [True, False, False]
    assert r.itens[2].escolhida is None


def test_prazo_com_tolerancia():
    inicio = datetime(2026, 1, 1, 10, 0, tzinfo=timezone.utc)
    assert regras.envio_dentro_do_prazo(inicio, 20, inicio + timedelta(minutes=20, seconds=59), 60)
    assert not regras.envio_dentro_do_prazo(inicio, 20, inicio + timedelta(minutes=21, seconds=1), 60)
    assert regras.envio_dentro_do_prazo(inicio, None, inicio + timedelta(days=3), 60)  # quiz sem limite


@pytest.mark.parametrize(
    "simulado,aprovado,usadas,maximo,esperado",
    [(False, False, 1, 3, True), (True, False, 1, 3, False), (True, True, 1, 3, True), (True, False, 3, 3, True)],
)
def test_revelar_gabarito(simulado, aprovado, usadas, maximo, esperado):
    assert regras.pode_revelar_gabarito(simulado, aprovado, usadas, maximo) is esperado


def test_pendencias_do_certificado():
    obrig = [SituacaoQuestionario("Simulado", 70, 60), SituacaoQuestionario("Prova 2", 70, None)]
    p = regras.pendencias_certificado(80, obrig)
    assert len(p) == 3
    assert "80%" in p[0] and "Simulado" in p[1] and "Prova 2" in p[2]
    assert regras.pendencias_certificado(100, [SituacaoQuestionario("S", 70, 70)]) == []


def test_nota_final_e_media_das_melhores():
    assert regras.nota_final([SituacaoQuestionario("a", 70, 80), SituacaoQuestionario("b", 70, 90)]) == 85
    assert regras.nota_final([]) is None


def test_codigo_certificado_formato():
    c = regras.gerar_codigo_certificado()
    assert len(c) == 13 and c.startswith("TRL-") and c[8] == "-"
    assert not set(c[4:8] + c[9:]) & set("01IO")


@pytest.mark.parametrize(
    "nome,cabecalho,tamanho,ok",
    [
        ("apostila.pdf", b"%PDF-1.7", 1000, True),
        ("APOSTILA.PDF", b"%PDF-1.4", 1000, True),
        ("virus.exe", b"MZ\x90\x00", 1000, False),
        ("disfarcado.pdf", b"MZ\x90\x00", 1000, False),  # extensão certa, conteúdo errado
        ("vazio.pdf", b"", 0, False),
        ("grande.pdf", b"%PDF-1.7", 21 * 1024 * 1024, False),
    ],
)
def test_validar_pdf(nome, cabecalho, tamanho, ok):
    erro = regras.validar_pdf(nome, cabecalho, tamanho, 20 * 1024 * 1024)
    assert (erro is None) is ok


def test_minutos_creditados_limita_ao_ciclo():
    inicio = datetime(2026, 1, 1, 10, 0, tzinfo=timezone.utc)
    assert regras.minutos_creditados(inicio, inicio + timedelta(minutes=12, seconds=59), 25) == 12
    assert regras.minutos_creditados(inicio, inicio + timedelta(hours=2), 25) == 25
    assert regras.minutos_creditados(inicio, inicio - timedelta(minutes=1), 25) == 0


@pytest.mark.parametrize("ciclos,esperado", [(0, 5), (1, 5), (3, 5), (4, 15), (5, 5), (8, 15)])
def test_pausa_seguinte(ciclos, esperado):
    assert regras.pausa_seguinte(ciclos, 5, 15, 4) == esperado


def test_pendencia_estudo():
    assert regras.pendencia_estudo(20, 20) is None
    assert "faltam 8 min" in regras.pendencia_estudo(12, 20)


@pytest.mark.parametrize("senha,ok", [
    ("Trilha@2026", True), ("curta1", False), ("somenteletras", False), ("12345678", False),
    ("ana2026segura", False), ("x" * 120 + "1", True), ("a1" * 70, False),
])
def test_validar_senha(senha, ok):
    assert (regras.validar_senha(senha, "ana@trilha.dev") is None) is ok


def test_token_utilizavel():
    agora = datetime(2026, 1, 1, 10, 0, tzinfo=timezone.utc)
    assert regras.token_utilizavel(agora + timedelta(minutes=1), None, agora)
    assert not regras.token_utilizavel(agora - timedelta(seconds=1), None, agora)
    assert not regras.token_utilizavel(agora + timedelta(minutes=1), agora, agora)
    assert len(regras.hash_token("abc")) == 64 and regras.hash_token("abc") != "abc"
