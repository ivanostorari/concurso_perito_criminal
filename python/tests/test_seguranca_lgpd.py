"""Testes de segurança e de privacidade (LGPD) da API.

Cobrem: cabeçalhos de segurança, CORS, limite de tentativas, tokens adulterados, entradas maliciosas,
aviso de privacidade, cópia dos dados, exclusão da conta e a trava de configuração de produção.
"""
import base64
import json

import jwt
import pytest
from pydantic import ValidationError

from app.config import Settings, settings
from app.seed import SENHA_PADRAO
from tests.conftest import API, login

ANA = "ana@trilha.dev"


# ------------------------------------------------------------------ Cabeçalhos e CORS
def test_respostas_levam_cabecalhos_de_seguranca(client):
    for caminho in ("/health", f"{API}/cursos", f"{API}/auth/me"):
        h = client.get(caminho).headers
        assert h["x-content-type-options"] == "nosniff"
        assert h["x-frame-options"] == "DENY"
        assert h["referrer-policy"] == "no-referrer"
        assert h["cache-control"] == "no-store"
        assert "default-src 'none'" in h["content-security-policy"]
        assert "strict-transport-security" not in h  # só em produção (HTTPS)


def test_documentacao_nao_recebe_a_csp_restrita(client):
    r = client.get("/docs")
    assert r.status_code == 200
    assert "content-security-policy" not in r.headers  # o Swagger precisa carregar os scripts dele


def test_cors_so_libera_origens_configuradas(client):
    permitida, estranha = settings.cors_origens[0], "https://site-malicioso.example"
    ok = client.options(f"{API}/auth/login", headers={"Origin": permitida, "Access-Control-Request-Method": "POST"})
    assert ok.headers.get("access-control-allow-origin") == permitida
    assert "access-control-allow-credentials" not in ok.headers
    ruim = client.options(f"{API}/auth/login", headers={"Origin": estranha, "Access-Control-Request-Method": "POST"})
    assert "access-control-allow-origin" not in ruim.headers
    assert "access-control-allow-origin" not in client.get(f"{API}/cursos", headers={"Origin": estranha}).headers


# ------------------------------------------------------------------ Limite de tentativas
def test_login_bloqueia_apos_varias_senhas_erradas_ate_para_a_senha_certa(client):
    for _ in range(settings.limite_login_falhas):
        assert client.post(f"{API}/auth/login", json={"email": ANA, "senha": "errada"}).status_code == 401
    r = client.post(f"{API}/auth/login", json={"email": ANA, "senha": "errada"})
    assert r.status_code == 429 and int(r.headers["retry-after"]) > 0
    # bloqueado, nem a senha certa entra: senão o atacante continuaria adivinhando
    assert client.post(f"{API}/auth/login", json={"email": ANA, "senha": SENHA_PADRAO}).status_code == 429
    # o bloqueio é por IP + e-mail: outra conta segue entrando
    assert client.post(f"{API}/auth/login", json={"email": "bruno@trilha.dev", "senha": SENHA_PADRAO}).status_code == 200


def test_login_correto_zera_o_contador(client):
    for _ in range(settings.limite_login_falhas - 1):
        client.post(f"{API}/auth/login", json={"email": ANA, "senha": "errada"})
    assert client.post(f"{API}/auth/login", json={"email": ANA, "senha": SENHA_PADRAO}).status_code == 200
    for _ in range(settings.limite_login_falhas - 1):
        assert client.post(f"{API}/auth/login", json={"email": ANA, "senha": "errada"}).status_code == 401


def test_cadastro_e_esqueci_senha_tem_limite_por_ip(client):
    for i in range(settings.limite_cadastros_por_ip):
        r = client.post(f"{API}/auth/registrar", json={"nome": "Pessoa", "email": f"p{i}@x.com", "senha": "segura123"})
        assert r.status_code == 201
    assert client.post(f"{API}/auth/registrar", json={"nome": "Pessoa", "email": "extra@x.com", "senha": "segura123"}).status_code == 429
    for _ in range(settings.limite_esqueci_por_ip):
        assert client.post(f"{API}/auth/esqueci-senha", json={"email": "ninguem@x.com"}).status_code == 202
    assert client.post(f"{API}/auth/esqueci-senha", json={"email": "ninguem@x.com"}).status_code == 429


# ------------------------------------------------------------------ Tokens e entradas maliciosas
def _b64(d: dict) -> str:
    return base64.urlsafe_b64encode(json.dumps(d).encode()).rstrip(b"=").decode()


def test_token_adulterado_e_recusado(client, ana):
    token = ana["Authorization"].split()[1]
    cab, corpo, assinatura = token.split(".")
    dados = jwt.decode(token, options={"verify_signature": False})
    admin = {**dados, "papel": "Admin", "sub": "1"}
    candidatos = {
        "corpo trocado, assinatura antiga": f"{cab}.{_b64(admin)}.{assinatura}",
        "alg none": f"{_b64({'alg': 'none', 'typ': 'JWT'})}.{_b64(admin)}.",
        "assinado com outra chave": jwt.encode(admin, "outra-chave-qualquer-com-mais-de-32-caracteres", algorithm="HS256"),
        "vencido": jwt.encode({**dados, "exp": 1}, settings.jwt_secret, algorithm="HS256"),
        "lixo": "abc.def.ghi",
    }
    for nome, t in candidatos.items():
        assert client.get(f"{API}/auth/me", headers={"Authorization": f"Bearer {t}"}).status_code == 401, nome
    assert client.get(f"{API}/auth/me", headers={"Authorization": "Basic YTpi"}).status_code == 401


def test_papel_do_token_nao_vale_mais_que_o_do_banco(client, ana):
    """Mesmo com a chave certa, o papel vem do banco: um token 'Professor' forjado para a Ana não vira professor."""
    dados = jwt.decode(ana["Authorization"].split()[1], options={"verify_signature": False})
    forjado = jwt.encode({**dados, "papel": "Professor"}, settings.jwt_secret, algorithm="HS256")
    r = client.post(f"{API}/cursos", headers={"Authorization": f"Bearer {forjado}"}, json={"titulo": "X", "categoria": "Y", "carga_horaria": 1})
    assert r.status_code == 403


@pytest.mark.parametrize("email", ["' OR '1'='1", "ana@trilha.dev' --", "a@b.c; DROP TABLE usuarios;--", "<script>alert(1)</script>@x.com"])
def test_injecao_de_sql_no_login_nao_entra_nem_derruba(client, email):
    r = client.post(f"{API}/auth/login", json={"email": email, "senha": "' OR '1'='1"})
    assert r.status_code in (401, 422)
    assert client.post(f"{API}/auth/login", json={"email": ANA, "senha": SENHA_PADRAO}).status_code == 200  # tabela intacta


def test_html_no_forum_volta_como_texto_em_json(client, ana):
    carga = '<img src=x onerror="alert(1)"><script>alert(1)</script>'
    r = client.post(f"{API}/cursos/1/topicos", headers=ana, json={"titulo": carga, "conteudo": carga})
    assert r.status_code == 201
    assert r.headers["content-type"].startswith("application/json")  # nunca text/html: o navegador não executa
    assert r.headers["x-content-type-options"] == "nosniff"
    assert r.json()["titulo"] == carga  # guardado como veio; quem exibe (app/site) escapa


def test_entradas_gigantes_ou_invalidas_sao_recusadas(client):
    assert client.post(f"{API}/auth/registrar", json={"nome": "A" * 5000, "email": "g@x.com", "senha": "segura123"}).status_code == 422
    assert client.post(f"{API}/auth/registrar", json={"nome": "Gil", "email": "g@x.com", "senha": "s" * 5000}).status_code == 422
    assert client.post(f"{API}/auth/registrar", json={"nome": "Gil", "email": "nao-e-email", "senha": "segura123"}).status_code == 422
    assert client.post(f"{API}/auth/login", content=b"{nao e json", headers={"Content-Type": "application/json"}).status_code == 422


def test_respostas_nunca_trazem_hash_de_senha(client, ana, prof):
    for caminho, h in ((f"{API}/auth/me", ana), (f"{API}/auth/meus-dados", ana), (f"{API}/cursos/1/topicos", ana), (f"{API}/professor/cursos/1/painel", prof)):
        r = client.get(caminho, headers=h)
        assert "pbkdf2" not in r.text and "senha_hash" not in r.text, caminho


def test_aluno_nao_acessa_dados_de_outro_nem_painel(client, ana, bruno):
    assert client.get(f"{API}/professor/cursos/1/painel", headers=ana).status_code == 403
    meus = client.get(f"{API}/auth/meus-dados", headers=bruno).json()
    assert meus["conta"]["email"] == "bruno@trilha.dev" and ANA not in json.dumps(meus)


# ------------------------------------------------------------------ LGPD
def test_aviso_de_privacidade_e_publico_e_completo(client):
    r = client.get(f"{API}/auth/privacidade")
    assert r.status_code == 200
    a = r.json()
    assert a["versao"] == settings.aviso_privacidade_versao
    assert {"dados_tratados", "compartilhamento", "retencao", "direitos", "controlador", "contato"} <= a.keys()
    assert all({"dado", "finalidade", "base_legal"} <= d.keys() for d in a["dados_tratados"])
    assert any("Eliminação" == d["direito"] for d in a["direitos"])


def test_cadastro_registra_a_versao_do_aviso(client):
    r = client.post(f"{API}/auth/registrar", json={"nome": "Lia", "email": "lia@x.com", "senha": "segura123"})
    h = {"Authorization": f"Bearer {r.json()['access_token']}"}
    assert client.get(f"{API}/auth/meus-dados", headers=h).json()["conta"]["aviso_de_privacidade_no_cadastro"] == settings.aviso_privacidade_versao


def test_meus_dados_traz_tudo_do_usuario(client, ana):
    assert client.get(f"{API}/auth/meus-dados").status_code == 401
    client.post(f"{API}/cursos/1/topicos", headers=ana, json={"titulo": "Minha dúvida LGPD", "conteudo": "Texto da dúvida"})
    d = client.get(f"{API}/auth/meus-dados", headers=ana).json()
    assert d["conta"]["email"] == ANA and d["conta"]["papel"] == "Aluno"
    assert {"matriculas", "sessoes_de_estudo", "tentativas", "certificados", "forum"} <= d.keys()
    assert len(d["matriculas"]) >= 1
    assert any(t["titulo"] == "Minha dúvida LGPD" for t in d["forum"]["topicos"])


def test_excluir_conta_pede_senha_e_apaga_tudo(client, ana, bruno):
    client.post(f"{API}/cursos/1/topicos", headers=ana, json={"titulo": "Tópico da Ana", "conteudo": "some com a conta"})
    assert client.request("DELETE", f"{API}/auth/minha-conta", json={"senha": "x"}).status_code == 401
    assert client.request("DELETE", f"{API}/auth/minha-conta", headers=ana, json={"senha": "errada"}).status_code == 422
    assert client.get(f"{API}/auth/me", headers=ana).status_code == 200  # senha errada não apaga nada

    assert client.request("DELETE", f"{API}/auth/minha-conta", headers=ana, json={"senha": SENHA_PADRAO}).status_code == 204
    assert client.get(f"{API}/auth/me", headers=ana).status_code == 401            # o token deixou de valer
    assert client.post(f"{API}/auth/login", json={"email": ANA, "senha": SENHA_PADRAO}).status_code == 401
    forum = client.get(f"{API}/cursos/1/topicos", headers=bruno).text
    assert "Tópico da Ana" not in forum and "Ana" not in forum                     # nada dela sobra no fórum
    assert client.get(f"{API}/auth/me", headers=bruno).status_code == 200          # as outras contas seguem
    # o e-mail fica livre para um novo cadastro, que começa do zero
    r = client.post(f"{API}/auth/registrar", json={"nome": "Ana de novo", "email": ANA, "senha": "segura123"})
    assert r.status_code == 201
    novo = client.get(f"{API}/auth/meus-dados", headers={"Authorization": f"Bearer {r.json()['access_token']}"}).json()
    assert novo["matriculas"] == [] and novo["tentativas"] == []


def test_professor_com_cursos_nao_exclui_a_conta(client, prof):
    r = client.request("DELETE", f"{API}/auth/minha-conta", headers=prof, json={"senha": SENHA_PADRAO})
    assert r.status_code == 409
    assert client.get(f"{API}/auth/me", headers=prof).status_code == 200


# ------------------------------------------------------------------ Configuração de produção
BOA = dict(ambiente="producao", jwt_secret="k" * 48, criar_dados_exemplo=False, cors_origens=["https://app.exemplo.com"],
           controlador_nome="Fulano", contato_privacidade="privacidade@exemplo.com")


def test_producao_bem_configurada_sobe():
    assert Settings(**BOA).em_producao


@pytest.mark.parametrize("troca", [
    {"jwt_secret": Settings().jwt_secret}, {"jwt_secret": "curta"}, {"criar_dados_exemplo": True}, {"expor_caixa_de_saida": True},
    {"cors_origens": ["*"]}, {"cors_origens": ["http://app.exemplo.com"]}, {"contato_privacidade": None}, {"controlador_nome": None},
])
def test_producao_mal_configurada_nao_sobe(troca):
    with pytest.raises(ValidationError):
        Settings(**{**BOA, **troca})


def test_desenvolvimento_continua_subindo_com_os_padroes():
    assert not Settings(ambiente="desenvolvimento").em_producao
