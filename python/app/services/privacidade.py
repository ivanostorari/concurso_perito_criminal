"""Privacidade e direitos do titular (LGPD, Lei nº 13.709/2018).

O QUE FAZ
    - ``aviso``: o aviso de privacidade em formato de dados (o app monta a tela a partir dele).
    - ``exportar``: cópia de tudo o que a plataforma guarda sobre o usuário (art. 18, II e V: acesso e portabilidade).
    - ``excluir_conta``: elimina a conta e os dados pessoais ligados a ela (art. 18, VI).

O QUE A EXCLUSÃO FAZ
    Apaga: conta, tokens de redefinição, matrículas (com progresso e sessões de estudo), tentativas de avaliação,
    certificados e as mensagens do usuário no fórum (os tópicos que ele abriu saem com as respostas).
    Não apaga: cursos. Professor com cursos precisa transferi-los ou removê-los antes (409), para não derrubar
    o conteúdo e as matrículas de outros alunos.

QUANDO MEXER AQUI
    Tabela nova com dado pessoal: inclua em ``exportar`` e em ``excluir_conta``, e atualize ``DADOS_TRATADOS``
    e ``settings.aviso_privacidade_versao``. Faça o mesmo na API em C#.
"""
from sqlalchemy import delete, select
from sqlalchemy.orm import Session

from app.config import settings
from app.errors import ConflitoError, RegraVioladaError
from app.models import (
    Certificado,
    Curso,
    Matricula,
    Resposta,
    SessaoEstudo,
    Tentativa,
    TokenRedefinicao,
    Topico,
    Usuario,
    agora,
)
from app.security import verificar_senha

DADOS_TRATADOS = [
    {"dado": "Nome e e-mail", "finalidade": "Identificar a conta e permitir o acesso", "base_legal": "Execução de contrato (art. 7º, V)"},
    {"dado": "Senha", "finalidade": "Autenticação. Guardamos só um código derivado (PBKDF2), nunca a senha",
     "base_legal": "Execução de contrato (art. 7º, V)"},
    {"dado": "Matrículas, aulas concluídas, tempo de estudo, tentativas e notas", "finalidade": "Acompanhar o progresso e emitir certificados",
     "base_legal": "Execução de contrato (art. 7º, V)"},
    {"dado": "Mensagens no fórum", "finalidade": "Tirar dúvidas entre alunos e professores do curso", "base_legal": "Execução de contrato (art. 7º, V)"},
    {"dado": "Endereço IP e data dos acessos", "finalidade": "Segurança e limite de tentativas de login",
     "base_legal": "Legítimo interesse (art. 7º, IX) e Marco Civil da Internet, art. 15"},
]
DIREITOS = [
    {"direito": "Acesso e portabilidade", "como": "GET /api/v1/auth/meus-dados"},
    {"direito": "Correção", "como": "Peça pelo canal de contato; a troca de senha é feita em POST /api/v1/auth/alterar-senha"},
    {"direito": "Eliminação", "como": "DELETE /api/v1/auth/minha-conta"},
    {"direito": "Informação e reclamação", "como": "Canal de contato abaixo; persistindo, a ANPD (gov.br/anpd)"},
]


def aviso() -> dict:
    """Aviso de privacidade. Público: quem ainda não tem conta precisa poder ler antes de se cadastrar."""
    return {
        "versao": settings.aviso_privacidade_versao,
        "controlador": settings.controlador_nome or "Não informado (configure TRILHA_CONTROLADOR_NOME)",
        "contato": settings.contato_privacidade or "Não informado (configure TRILHA_CONTATO_PRIVACIDADE)",
        "dados_tratados": DADOS_TRATADOS,
        "dados_sensiveis": "A plataforma não pede nem trata dados pessoais sensíveis.",
        "compartilhamento": "Os dados não são vendidos nem cedidos. Professores veem o progresso dos alunos dos próprios cursos.",
        "retencao": "Enquanto a conta existir. Ao excluir a conta, os dados pessoais são apagados na hora.",
        "direitos": DIREITOS,
    }


def exportar(db: Session, usuario: Usuario) -> dict:
    """Tudo o que o banco guarda sobre o usuário. Nunca inclui o hash da senha nem tokens."""
    matriculas = db.scalars(select(Matricula).where(Matricula.aluno_id == usuario.id)).all()
    ids = [m.id for m in matriculas]
    sessoes = db.scalars(select(SessaoEstudo).where(SessaoEstudo.matricula_id.in_(ids))).all() if ids else []
    certificados = db.scalars(select(Certificado).where(Certificado.matricula_id.in_(ids))).all() if ids else []
    tentativas = db.scalars(select(Tentativa).where(Tentativa.aluno_id == usuario.id)).all()
    topicos = db.scalars(select(Topico).where(Topico.autor_id == usuario.id)).all()
    respostas = db.scalars(select(Resposta).where(Resposta.autor_id == usuario.id)).all()
    return {
        "gerado_em": agora().isoformat(),
        "aviso_de_privacidade": settings.aviso_privacidade_versao,
        "conta": {
            "id": usuario.id, "nome": usuario.nome, "email": usuario.email, "papel": usuario.papel.value,
            "criada_em": usuario.criado_em.isoformat(), "aviso_de_privacidade_no_cadastro": usuario.aviso_privacidade_versao,
        },
        "matriculas": [{
            "curso": m.curso.titulo, "matriculado_em": m.matriculado_em.isoformat(),
            "concluido_em": m.concluido_em.isoformat() if m.concluido_em else None,
            "aulas_concluidas": [{"aula_id": p.aula_id, "concluida_em": p.concluida_em.isoformat()} for p in m.aulas_concluidas],
        } for m in matriculas],
        "sessoes_de_estudo": [{
            "aula_id": s.aula_id, "iniciada_em": s.iniciada_em.isoformat(),
            "finalizada_em": s.finalizada_em.isoformat() if s.finalizada_em else None, "minutos_creditados": s.minutos_creditados,
        } for s in sessoes],
        "tentativas": [{
            "questionario": t.questionario.titulo, "iniciada_em": t.iniciada_em.isoformat(), "status": t.status.value,
            "respostas": t.respostas, "acertos": t.acertos, "nota": t.nota,
        } for t in tentativas],
        "certificados": [{"codigo": c.codigo, "curso": c.titulo_curso, "emitido_em": c.emitido_em.isoformat(), "nota_final": c.nota_final}
                         for c in certificados],
        "forum": {
            "topicos": [{"titulo": t.titulo, "conteudo": t.conteudo, "criado_em": t.criado_em.isoformat()} for t in topicos],
            "respostas": [{"topico_id": r.topico_id, "conteudo": r.conteudo, "criado_em": r.criado_em.isoformat()} for r in respostas],
        },
    }


def excluir_conta(db: Session, usuario: Usuario, senha: str) -> None:
    """Elimina a conta. Pede a senha de novo: um token roubado não basta para apagar tudo."""
    if not verificar_senha(senha, usuario.senha_hash):
        raise RegraVioladaError("Senha incorreta")
    if db.scalar(select(Curso.id).where(Curso.professor_id == usuario.id).limit(1)):
        raise ConflitoError("Você é professor de cursos. Transfira ou remova os cursos antes de excluir a conta.")

    ids = db.scalars(select(Matricula.id).where(Matricula.aluno_id == usuario.id)).all()
    if ids:
        db.execute(delete(Certificado).where(Certificado.matricula_id.in_(ids)))
    # ORM (e não DELETE em massa) nas entidades com filhos, para o cascade apagar progresso, sessões e respostas
    for matricula in db.scalars(select(Matricula).where(Matricula.aluno_id == usuario.id)).all():
        db.execute(delete(SessaoEstudo).where(SessaoEstudo.matricula_id == matricula.id))
        db.delete(matricula)
    db.execute(delete(Resposta).where(Resposta.autor_id == usuario.id))
    for topico in db.scalars(select(Topico).where(Topico.autor_id == usuario.id)).all():
        db.delete(topico)
    db.execute(delete(Tentativa).where(Tentativa.aluno_id == usuario.id))
    db.execute(delete(TokenRedefinicao).where(TokenRedefinicao.usuario_id == usuario.id))
    db.delete(usuario)
    db.commit()
