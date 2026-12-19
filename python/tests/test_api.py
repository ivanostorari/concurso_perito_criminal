"""Testes de integração: jornadas completas pela API HTTP."""
from datetime import timedelta

from conftest import API, login

from app.database import SessionLocal
from app.models import SessaoEstudo, Tentativa
from app.seed import PDF_EXEMPLO


def _ids_aulas(client, h, curso_id=1):
    curso = client.get(f"{API}/cursos/{curso_id}", headers=h).json()
    return [a["id"] for m in curso["modulos"] for a in m["aulas"]]


def _estudar(client, h, aula_id, minutos=25):
    """Faz um ciclo Pomodoro e 'adianta o relógio' do servidor em `minutos`."""
    r = client.post(f"{API}/aulas/{aula_id}/pomodoro", headers=h).json()
    sid = r["sessao_aberta"]["id"]
    with SessionLocal() as db:
        s = db.get(SessaoEstudo, sid)
        s.iniciada_em = s.iniciada_em - timedelta(minutes=minutos)
        db.commit()
    return client.post(f"{API}/pomodoro/{sid}/finalizar", headers=h).json()


def _concluir(client, h, aula_id):
    _estudar(client, h, aula_id)
    return client.post(f"{API}/aulas/{aula_id}/concluir", headers=h).json()


def _questionarios(client, h, curso_id=1):
    return {q["titulo"]: q for q in client.get(f"{API}/cursos/{curso_id}/questionarios", headers=h).json()}


# ---------------------------------------------------------------- Auth
def test_registro_login_e_me(client):
    r = client.post(f"{API}/auth/registrar", json={"nome": "Carla", "email": "carla@x.com", "senha": "segura123"})
    assert r.status_code == 201
    h = {"Authorization": f"Bearer {r.json()['access_token']}"}
    assert client.get(f"{API}/auth/me", headers=h).json()["papel"] == "Aluno"
    # e-mail duplicado
    assert client.post(f"{API}/auth/registrar", json={"nome": "Carla 2", "email": "CARLA@x.com", "senha": "segura123"}).status_code == 409


def test_nao_pode_se_registrar_como_admin(client):
    r = client.post(f"{API}/auth/registrar", json={"nome": "Eve", "email": "e@x.com", "senha": "segura123", "papel": "Admin"})
    assert r.status_code == 422


def test_login_invalido_e_rota_protegida(client):
    assert client.post(f"{API}/auth/login", json={"email": "ana@trilha.dev", "senha": "errada"}).status_code == 401
    assert client.get(f"{API}/me/matriculas").status_code == 401


# ---------------------------------------------------------------- Cursos
def test_catalogo_mostra_so_publicados_e_rascunho_so_para_dono(client, prof, ana):
    titulos = [c["titulo"] for c in client.get(f"{API}/cursos").json()]
    assert titulos == ["Introdução à Ciência de Dados com Python"]
    assert client.get(f"{API}/cursos/2").status_code == 404           # anônimo
    assert client.get(f"{API}/cursos/2", headers=ana).status_code == 404
    assert client.get(f"{API}/cursos/2", headers=prof).status_code == 200
    assert client.get(f"{API}/cursos", params={"busca": "pandas"}).json()[0]["id"] == 1


def test_professor_monta_e_publica_curso(client, prof, ana):
    c = client.post(f"{API}/cursos", headers=prof, json={"titulo": "SQL do zero", "categoria": "Dados", "carga_horaria": 8}).json()
    assert client.post(f"{API}/cursos/{c['id']}/publicar", headers=prof).status_code == 422  # sem aulas
    m = client.post(f"{API}/cursos/{c['id']}/modulos", headers=prof, json={"titulo": "SELECT"}).json()
    r = client.post(f"{API}/modulos/{m['id']}/aulas", headers=prof, json={"titulo": "Filtros", "tipo": "Video"})
    assert r.status_code == 422  # vídeo sem URL
    client.post(f"{API}/modulos/{m['id']}/aulas", headers=prof, json={"titulo": "Filtros", "tipo": "Texto", "conteudo": "WHERE"})
    assert client.post(f"{API}/cursos/{c['id']}/publicar", headers=prof).json()["status"] == "Publicado"
    # aluno não cria curso; outro professor não edita
    assert client.post(f"{API}/cursos", headers=ana, json={"titulo": "X", "categoria": "Y", "carga_horaria": 1}).status_code == 403


def test_aula_exige_matricula(client):
    carla = client.post(f"{API}/auth/registrar", json={"nome": "Carla", "email": "c@x.com", "senha": "segura123"}).json()
    h = {"Authorization": f"Bearer {carla['access_token']}"}
    aula_id = _ids_aulas(client, h)[0]
    assert client.get(f"{API}/aulas/{aula_id}", headers=h).status_code == 403
    assert client.post(f"{API}/cursos/1/matricula", headers=h).status_code == 201
    assert client.post(f"{API}/cursos/1/matricula", headers=h).status_code == 409
    assert client.get(f"{API}/aulas/{aula_id}", headers=h).status_code == 200


def test_progresso_e_idempotente(client, ana):
    aulas = _ids_aulas(client, ana)
    r = _concluir(client, ana, aulas[0])
    assert r["progresso"] == 25 and r["minutos_estudados"] == 25 and r["aulas_concluidas_ids"] == [aulas[0]]
    r = client.post(f"{API}/aulas/{aulas[0]}/concluir", headers=ana).json()  # concluir de novo: nada muda
    assert r["progresso"] == 25 and r["minutos_estudados"] == 25 and r["aulas_concluidas"] == 1
    for a in aulas:
        if a != aulas[0]:
            r = _concluir(client, ana, a)
    assert r["progresso"] == 100 and r["concluido_em"] is not None


# ---------------------------------------------------------------- Materiais
def test_upload_e_download_de_pdf(client, prof, ana):
    r = client.post(
        f"{API}/cursos/1/materiais", headers=prof,
        data={"titulo": "Lista de exercícios"}, files={"arquivo": ("lista.pdf", PDF_EXEMPLO, "application/pdf")},
    )
    assert r.status_code == 201, r.text
    mid = r.json()["id"]
    d = client.get(f"{API}/materiais/{mid}/download", headers=ana)
    assert d.status_code == 200 and d.content.startswith(b"%PDF") and d.headers["content-type"] == "application/pdf"
    assert len(client.get(f"{API}/cursos/1/materiais", headers=ana).json()) == 2


def test_upload_rejeita_arquivo_disfarcado_e_aluno(client, prof, ana):
    r = client.post(f"{API}/cursos/1/materiais", headers=prof, data={"titulo": "falso"},
                    files={"arquivo": ("falso.pdf", b"MZ\x90\x00conteudo", "application/pdf")})
    assert r.status_code == 422 and "PDF" in r.json()["detail"]
    r = client.post(f"{API}/cursos/1/materiais", headers=ana, data={"titulo": "x"},
                    files={"arquivo": ("a.pdf", PDF_EXEMPLO, "application/pdf")})
    assert r.status_code == 403


# ---------------------------------------------------------------- Avaliações
def test_quiz_mostra_gabarito_e_nao_vaza_resposta_ao_iniciar(client, ana):
    quiz = _questionarios(client, ana)["Quiz — Fundamentos"]
    t = client.post(f"{API}/questionarios/{quiz['id']}/tentativas", headers=ana).json()
    assert "indice_correto" not in t["questoes"][0]
    ids = [q["id"] for q in t["questoes"]]
    r = client.post(f"{API}/tentativas/{t['tentativa_id']}/enviar", headers=ana,
                    json={"respostas": {str(ids[0]): 1, str(ids[1]): 0}}).json()
    assert r["nota"] == 50.0 and r["aprovado"] is False and len(r["correcao"]) == 2
    # tentativa encerrada não aceita novo envio
    assert client.post(f"{API}/tentativas/{t['tentativa_id']}/enviar", headers=ana, json={"respostas": {}}).status_code == 422


def test_simulado_esconde_gabarito_e_limita_tentativas(client, ana, bruno):
    sim = _questionarios(client, ana)["Simulado final"]
    t1 = client.post(f"{API}/questionarios/{sim['id']}/tentativas", headers=ana).json()
    assert t1["expira_em"] is not None
    # retomar devolve a mesma tentativa aberta
    assert client.post(f"{API}/questionarios/{sim['id']}/tentativas", headers=ana).json()["tentativa_id"] == t1["tentativa_id"]
    # outro aluno não envia a tentativa da Ana
    assert client.post(f"{API}/tentativas/{t1['tentativa_id']}/enviar", headers=bruno, json={"respostas": {}}).status_code == 403
    r = client.post(f"{API}/tentativas/{t1['tentativa_id']}/enviar", headers=ana, json={"respostas": {}}).json()
    assert r["nota"] == 0 and r["correcao"] == []          # reprovou com tentativas sobrando: sem gabarito
    t2 = client.post(f"{API}/questionarios/{sim['id']}/tentativas", headers=ana).json()
    r = client.post(f"{API}/tentativas/{t2['tentativa_id']}/enviar", headers=ana, json={"respostas": {}}).json()
    assert len(r["correcao"]) == 3                           # esgotou: agora pode ver
    assert client.post(f"{API}/questionarios/{sim['id']}/tentativas", headers=ana).status_code == 422


def test_envio_apos_o_prazo_expira(client, ana):
    sim = _questionarios(client, ana)["Simulado final"]
    t = client.post(f"{API}/questionarios/{sim['id']}/tentativas", headers=ana).json()
    with SessionLocal() as db:  # "volta no tempo" o início da tentativa
        tent = db.get(Tentativa, t["tentativa_id"])
        tent.iniciada_em = tent.iniciada_em - timedelta(minutes=sim["tempo_limite_minutos"] + 5)
        db.commit()
    gabarito_certo = {str(q["id"]): 1 for q in t["questoes"]}
    r = client.post(f"{API}/tentativas/{t['tentativa_id']}/enviar", headers=ana, json={"respostas": gabarito_certo}).json()
    assert r["status"] == "Expirada" and r["nota"] == 0


# ---------------------------------------------------------------- Certificado
def _aprovar_no_simulado(client, h):
    sim = _questionarios(client, h)["Simulado final"]
    t = client.post(f"{API}/questionarios/{sim['id']}/tentativas", headers=h).json()
    respostas = {str(t["questoes"][0]["id"]): 1, str(t["questoes"][1]["id"]): 1, str(t["questoes"][2]["id"]): 0}
    return client.post(f"{API}/tentativas/{t['tentativa_id']}/enviar", headers=h, json={"respostas": respostas}).json()


def test_jornada_ate_o_certificado(client, ana):
    r = client.post(f"{API}/cursos/1/certificado", headers=ana)
    assert r.status_code == 422 and "progresso atual: 0%" in r.json()["detail"]

    for a in _ids_aulas(client, ana):
        _concluir(client, ana, a)
    r = client.post(f"{API}/cursos/1/certificado", headers=ana)
    assert r.status_code == 422 and "Simulado final" in r.json()["detail"]

    assert _aprovar_no_simulado(client, ana)["aprovado"] is True
    cert = client.post(f"{API}/cursos/1/certificado", headers=ana).json()
    assert cert["codigo"].startswith("TRL-") and cert["nota_final"] == 100.0 and cert["carga_horaria"] == 20
    # idempotente
    assert client.post(f"{API}/cursos/1/certificado", headers=ana).json()["codigo"] == cert["codigo"]
    # verificação pública, sem login e tolerante a minúsculas
    v = client.get(f"{API}/certificados/{cert['codigo'].lower()}")
    assert v.status_code == 200 and v.json()["nome_aluno"] == "Ana Souza"
    assert client.get(f"{API}/certificados/TRL-0000-0000").status_code == 404


# ---------------------------------------------------------------- Fórum
def test_forum_resposta_e_solucao(client, ana, bruno, prof):
    topicos = client.get(f"{API}/cursos/1/topicos", headers=ana).json()
    tid = topicos[0]["id"]
    resp = client.post(f"{API}/topicos/{tid}/respostas", headers=prof, json={"conteudo": "loc usa rótulos; iloc, posições."}).json()
    # Ana não é autora nem professora: não marca solução
    assert client.post(f"{API}/respostas/{resp['id']}/solucao", headers=ana).status_code == 403
    t = client.post(f"{API}/respostas/{resp['id']}/solucao", headers=bruno).json()
    assert t["resolvido"] is True and t["respostas"][0]["eh_solucao"] is True
    assert client.get(f"{API}/cursos/1/topicos", headers=ana, params={"abertos": True}).json() == []


# ---------------------------------------------------------------- Painel
def test_painel_do_professor(client, prof, ana, bruno):
    for a in _ids_aulas(client, ana):
        _concluir(client, ana, a)
    _aprovar_no_simulado(client, ana)
    p = client.get(f"{API}/professor/cursos/1/painel", headers=prof).json()
    assert p["matriculados"] == 2 and p["concluintes"] == 1 and p["progresso_medio"] == 50.0
    assert p["alunos"][0]["nome"] == "Bruno Lima"      # mais atrasado primeiro
    assert p["topicos_sem_resposta"] == 1
    sim = next(q for q in p["questionarios"] if q["tipo"] == "Simulado")
    assert sim["media_nota"] == 100.0 and sim["taxa_aprovacao"] == 100.0
    assert client.get(f"{API}/professor/cursos/1/painel", headers=ana).status_code == 403
    outro = login(client, "admin@trilha.dev")
    assert client.get(f"{API}/professor/cursos/1/painel", headers=outro).status_code == 200


# ---------------------------------------------------------------- Pomodoro (RN-07)
def test_nao_conclui_aula_sem_tempo_minimo(client, ana):
    aula = _ids_aulas(client, ana)[0]
    r = client.post(f"{API}/aulas/{aula}/concluir", headers=ana)
    assert r.status_code == 422 and "faltam 20 min" in r.json()["detail"]

    e = _estudar(client, ana, aula, minutos=12)          # ciclo interrompido aos 12 min
    assert e["minutos_estudados"] == 12 and e["faltam_minutos"] == 8 and e["pode_concluir"] is False
    assert e["ciclos_completos"] == 0 and e["sessao_aberta"] is None
    assert client.post(f"{API}/aulas/{aula}/concluir", headers=ana).status_code == 422

    e = _estudar(client, ana, aula, minutos=8)
    assert e["minutos_estudados"] == 20 and e["pode_concluir"] is True
    assert client.post(f"{API}/aulas/{aula}/concluir", headers=ana).json()["progresso"] == 25


def test_pomodoro_retoma_limita_credito_e_troca_de_aula(client, ana, bruno):
    a1, a2 = _ids_aulas(client, ana)[:2]
    e1 = client.post(f"{API}/aulas/{a1}/pomodoro", headers=ana).json()
    assert e1["foco_minutos"] == 25 and e1["proxima_pausa_minutos"] == 5
    # iniciar de novo na mesma aula retoma o mesmo ciclo
    assert client.post(f"{API}/aulas/{a1}/pomodoro", headers=ana).json()["sessao_aberta"]["id"] == e1["sessao_aberta"]["id"]
    # outro aluno não finaliza o ciclo da Ana
    assert client.post(f"{API}/pomodoro/{e1['sessao_aberta']['id']}/finalizar", headers=bruno).status_code == 403

    # esquecido aberto por 2 h: vale só 25 min
    with SessionLocal() as db:
        s = db.get(SessaoEstudo, e1["sessao_aberta"]["id"])
        s.iniciada_em = s.iniciada_em - timedelta(hours=2)
        db.commit()
    e = client.get(f"{API}/aulas/{a1}/estudo", headers=ana).json()
    assert e["minutos_estudados"] == 25 and e["ciclos_completos"] == 1 and e["sessao_aberta"] is None

    # começar em outra aula encerra o ciclo anterior
    client.post(f"{API}/aulas/{a1}/pomodoro", headers=ana)
    e2 = client.post(f"{API}/aulas/{a2}/pomodoro", headers=ana).json()
    assert e2["aula_id"] == a2 and e2["sessao_aberta"] is not None
    assert client.get(f"{API}/aulas/{a1}/estudo", headers=ana).json()["sessao_aberta"] is None


def test_pausa_longa_a_cada_quatro_ciclos(client, ana):
    aula = _ids_aulas(client, ana)[0]
    for _ in range(3):
        e = _estudar(client, ana, aula)
    assert e["ciclos_completos"] == 3 and e["proxima_pausa_minutos"] == 5
    e = _estudar(client, ana, aula)
    assert e["ciclos_completos"] == 4 and e["proxima_pausa_minutos"] == 15 and e["minutos_estudados"] == 100


def test_pomodoro_exige_matricula(client):
    carla = client.post(f"{API}/auth/registrar", json={"nome": "Carla", "email": "c@x.com", "senha": "segura123"}).json()
    h = {"Authorization": f"Bearer {carla['access_token']}"}
    assert client.post(f"{API}/aulas/1/pomodoro", headers=h).status_code == 403


# ---------------------------------------------------------------- Senhas (RN-08)
from app.models import TokenRedefinicao  # noqa: E402
from app.services import email as servico_email  # noqa: E402
import re as _re  # noqa: E402


def _token_do_email(destino):
    msg = [e for e in servico_email.CAIXA_DE_SAIDA if e.para == destino][-1]
    return _re.search(r"token=([\w-]+)", msg.corpo).group(1)


def test_cadastro_exige_senha_forte(client):
    r = client.post(f"{API}/auth/registrar", json={"nome": "Davi", "email": "davi@x.com", "senha": "somenteletras"})
    assert r.status_code == 422 and "letras e números" in r.json()["detail"]
    r = client.post(f"{API}/auth/registrar", json={"nome": "Davi", "email": "davi@x.com", "senha": "davi12345"})
    assert r.status_code == 422 and "usuário do e-mail" in r.json()["detail"]


def test_fluxo_completo_de_redefinicao(client):
    servico_email.CAIXA_DE_SAIDA.clear()
    antigo = login(client, "ana@trilha.dev")
    # mesma resposta exista ou não a conta
    r1 = client.post(f"{API}/auth/esqueci-senha", json={"email": "ana@trilha.dev"})
    r2 = client.post(f"{API}/auth/esqueci-senha", json={"email": "ninguem@trilha.dev"})
    assert r1.status_code == r2.status_code == 202 and r1.json() == r2.json()
    assert [e.para for e in servico_email.CAIXA_DE_SAIDA] == ["ana@trilha.dev"]

    token = _token_do_email("ana@trilha.dev")
    with SessionLocal() as db:  # no banco fica só o hash
        assert db.query(TokenRedefinicao).filter_by(token_hash=token).count() == 0

    assert client.post(f"{API}/auth/redefinir-senha", json={"token": token, "nova_senha": "fraca"}).status_code == 422
    r = client.post(f"{API}/auth/redefinir-senha", json={"token": token, "nova_senha": "NovaSenha2027"})
    assert r.status_code == 200
    # token não serve duas vezes
    assert client.post(f"{API}/auth/redefinir-senha", json={"token": token, "nova_senha": "OutraSenha2027"}).status_code == 422
    # senha antiga não entra mais; a nova entra
    assert client.post(f"{API}/auth/login", json={"email": "ana@trilha.dev", "senha": "Trilha@2026"}).status_code == 401
    assert client.post(f"{API}/auth/login", json={"email": "ana@trilha.dev", "senha": "NovaSenha2027"}).status_code == 200
    # sessão aberta antes da troca deixa de valer
    assert client.get(f"{API}/auth/me", headers=antigo).status_code == 401
    assert servico_email.CAIXA_DE_SAIDA[-1].assunto.endswith("sua senha foi alterada")


def test_token_expirado_e_novo_pedido_invalida_o_anterior(client):
    servico_email.CAIXA_DE_SAIDA.clear()
    client.post(f"{API}/auth/esqueci-senha", json={"email": "bruno@trilha.dev"})
    t1 = _token_do_email("bruno@trilha.dev")
    with SessionLocal() as db:  # libera o limite de 1 por minuto e expira o primeiro
        for reg in db.query(TokenRedefinicao).all():
            reg.criado_em = reg.criado_em - timedelta(minutes=40)
            reg.expira_em = reg.expira_em - timedelta(minutes=40)
        db.commit()
    assert client.post(f"{API}/auth/redefinir-senha", json={"token": t1, "nova_senha": "NovaSenha2027"}).status_code == 422
    client.post(f"{API}/auth/esqueci-senha", json={"email": "bruno@trilha.dev"})
    t2 = _token_do_email("bruno@trilha.dev")
    assert t2 != t1
    # pedido repetido dentro de 1 minuto não manda outro e-mail
    client.post(f"{API}/auth/esqueci-senha", json={"email": "bruno@trilha.dev"})
    assert len([e for e in servico_email.CAIXA_DE_SAIDA if e.para == "bruno@trilha.dev"]) == 2
    assert client.post(f"{API}/auth/redefinir-senha", json={"token": t2, "nova_senha": "NovaSenha2027"}).status_code == 200


def test_alterar_senha_logado(client, prof):
    r = client.post(f"{API}/auth/alterar-senha", headers=prof, json={"senha_atual": "errada", "nova_senha": "NovaSenha2027"})
    assert r.status_code == 422 and "atual" in r.json()["detail"]
    r = client.post(f"{API}/auth/alterar-senha", headers=prof, json={"senha_atual": "Trilha@2026", "nova_senha": "NovaSenha2027"})
    assert r.status_code == 200
    novo = {"Authorization": f"Bearer {r.json()['access_token']}"}
    assert client.get(f"{API}/auth/me", headers=prof).status_code == 401   # token antigo caiu
    assert client.get(f"{API}/auth/me", headers=novo).status_code == 200


def test_caixa_de_saida_fica_fechada_por_padrao(client):
    assert client.get(f"{API}/auth/dev/caixa-de-saida").status_code == 404
