"""Rotas do fórum de dúvidas (por curso, opcionalmente ligado a uma aula).

| Método | Caminho                       | Quem                       | O que faz                                   |
|--------|-------------------------------|----------------------------|---------------------------------------------|
| GET    | /cursos/{id}/topicos          | gestor/matriculado         | Lista (?aula_id= &abertos=true)             |
| POST   | /cursos/{id}/topicos          | gestor/matriculado         | Abre um tópico                              |
| GET    | /topicos/{id}                 | gestor/matriculado         | Tópico com as respostas                     |
| POST   | /topicos/{id}/respostas       | gestor/matriculado         | Responde                                    |
| POST   | /respostas/{id}/solucao       | autor do tópico ou gestor  | Marca a resposta como solução               |
"""
from fastapi import APIRouter, status
from sqlalchemy import func, select

from app.deps import DbSession, UsuarioAtual
from app.errors import AcessoNegadoError
from app.models import Resposta, Topico
from app.schemas import RespostaEntrada, RespostaSaida, TopicoDetalhe, TopicoEntrada, TopicoResumo
from app.services.acesso import eh_gestor, garantir_acesso_conteudo, garantir_aula_do_curso, obter, obter_curso

router = APIRouter(tags=["Fórum"])


def _topico_com_acesso(db, topico_id: int, usuario) -> Topico:
    """Busca o tópico e garante que o usuário pode ver o curso dele."""
    topico = obter(db, Topico, topico_id, "Tópico não encontrado")
    garantir_acesso_conteudo(db, usuario, obter_curso(db, topico.curso_id))
    return topico


def _detalhe(topico: Topico) -> TopicoDetalhe:
    d = TopicoDetalhe.model_validate(topico)
    d.total_respostas = len(topico.respostas)
    return d


@router.get("/cursos/{curso_id}/topicos", response_model=list[TopicoResumo])
def listar(curso_id: int, db: DbSession, usuario: UsuarioAtual, aula_id: int | None = None, abertos: bool = False):
    curso = obter_curso(db, curso_id)
    garantir_acesso_conteudo(db, usuario, curso)
    # Subconsulta conta as respostas de cada tópico numa única ida ao banco
    total = select(func.count(Resposta.id)).where(Resposta.topico_id == Topico.id).scalar_subquery()
    consulta = select(Topico, total).where(Topico.curso_id == curso.id)
    if aula_id is not None:
        consulta = consulta.where(Topico.aula_id == aula_id)
    if abertos:
        consulta = consulta.where(Topico.resolvido.is_(False))
    saida = []
    for topico, qtd in db.execute(consulta.order_by(Topico.criado_em.desc())).all():
        item = TopicoResumo.model_validate(topico)
        item.total_respostas = qtd
        saida.append(item)
    return saida


@router.post("/cursos/{curso_id}/topicos", response_model=TopicoDetalhe, status_code=status.HTTP_201_CREATED)
def criar(curso_id: int, dados: TopicoEntrada, db: DbSession, usuario: UsuarioAtual):
    curso = obter_curso(db, curso_id)
    garantir_acesso_conteudo(db, usuario, curso)
    garantir_aula_do_curso(db, dados.aula_id, curso)
    topico = Topico(curso_id=curso.id, autor_id=usuario.id, **dados.model_dump())
    db.add(topico)
    db.commit()
    db.refresh(topico)
    return topico


@router.get("/topicos/{topico_id}", response_model=TopicoDetalhe)
def detalhar(topico_id: int, db: DbSession, usuario: UsuarioAtual):
    return _detalhe(_topico_com_acesso(db, topico_id, usuario))


@router.post("/topicos/{topico_id}/respostas", response_model=RespostaSaida, status_code=status.HTTP_201_CREATED)
def responder(topico_id: int, dados: RespostaEntrada, db: DbSession, usuario: UsuarioAtual):
    topico = _topico_com_acesso(db, topico_id, usuario)
    resposta = Resposta(topico_id=topico.id, autor_id=usuario.id, conteudo=dados.conteudo)
    db.add(resposta)
    db.commit()
    db.refresh(resposta)
    return resposta


@router.post("/respostas/{resposta_id}/solucao", response_model=TopicoDetalhe)
def marcar_solucao(resposta_id: int, db: DbSession, usuario: UsuarioAtual):
    """Só o autor do tópico ou o professor do curso marcam a solução. Marcar outra resposta troca a solução."""
    resposta = obter(db, Resposta, resposta_id, "Resposta não encontrada")
    topico = resposta.topico
    if topico.autor_id != usuario.id and not eh_gestor(usuario, obter_curso(db, topico.curso_id)):
        raise AcessoNegadoError("Só o autor do tópico ou o professor podem marcar a solução")
    for r in topico.respostas:
        r.eh_solucao = r.id == resposta.id  # só uma solução por tópico
    topico.resolvido = True
    db.commit()
    return _detalhe(topico)
