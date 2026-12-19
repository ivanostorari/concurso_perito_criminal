"""Rotas de conta: cadastro, login e senhas — prefixo ``/api/v1/auth``.

| Método | Caminho                  | Login? | O que faz                                                    |
|--------|--------------------------|--------|--------------------------------------------------------------|
| POST   | /registrar               | não    | Cria a conta e devolve o token                               |
| POST   | /login                   | não    | Entra e devolve o token                                      |
| GET    | /me                      | sim    | Dados do usuário logado                                      |
| POST   | /esqueci-senha           | não    | Envia o link de redefinição (resposta igual exista ou não)   |
| POST   | /redefinir-senha         | não    | Troca a senha com o token do e-mail                          |
| POST   | /alterar-senha           | sim    | Troca a senha logado; devolve token novo                     |
| GET    | /dev/caixa-de-saida      | não    | Só em desenvolvimento: e-mails que seriam enviados           |
| GET    | /privacidade             | não    | Aviso de privacidade (LGPD)                                  |
| GET    | /meus-dados              | sim    | Cópia de todos os dados do usuário (acesso e portabilidade)  |
| DELETE | /minha-conta             | sim    | Exclui a conta e os dados pessoais (pede a senha)            |

Login, cadastro e "esqueci minha senha" têm limite de tentativas (``protecao.py``): passou do limite, 429.

As rotas só recebem, validam o formato (Pydantic) e repassam ao serviço. A lógica fica em
``services/contas.py`` e ``services/senhas.py``.
"""
from fastapi import APIRouter, HTTPException, Request, Response, status

from app.config import settings
from app.deps import DbSession, UsuarioAtual
from app.errors import NaoAutenticadoError
from app.protecao import ip_do_cliente, liberar, limitar, registrar_tentativa
from app.schemas import (
    AlterarSenhaEntrada,
    EsqueciSenhaEntrada,
    ExcluirContaEntrada,
    LoginEntrada,
    MensagemSaida,
    RedefinirSenhaEntrada,
    RegistroEntrada,
    TokenSaida,
    UsuarioSaida,
)
from app.services import contas, email, privacidade, senhas

router = APIRouter(prefix="/auth", tags=["Autenticação"])


@router.post("/registrar", response_model=TokenSaida, status_code=status.HTTP_201_CREATED)
def registrar(dados: RegistroEntrada, db: DbSession, request: Request):
    limitar(f"cadastro:{ip_do_cliente(request)}", settings.limite_cadastros_por_ip, settings.limite_janela_segundos)
    return contas.registrar(db, dados)


@router.post("/login", response_model=TokenSaida)
def login(dados: LoginEntrada, db: DbSession, request: Request):
    """Só as senhas erradas contam para o limite; um login correto zera o contador daquele IP + e-mail.

    Com o limite estourado a resposta é 429 antes mesmo de conferir a senha.
    """
    chave = f"login:{ip_do_cliente(request)}:{contas.normalizar_email(dados.email)}"
    limitar(chave, settings.limite_login_falhas, settings.limite_janela_segundos, contar=False)
    try:
        sessao = contas.autenticar(db, dados.email, dados.senha)
    except NaoAutenticadoError:
        registrar_tentativa(chave)
        raise
    liberar(chave)
    return sessao


@router.get("/me", response_model=UsuarioSaida)
def me(usuario: UsuarioAtual):
    return usuario


@router.post("/esqueci-senha", response_model=MensagemSaida, status_code=status.HTTP_202_ACCEPTED)
def esqueci_senha(dados: EsqueciSenhaEntrada, db: DbSession, request: Request):
    """Envia o link de redefinição. A resposta é a mesma exista ou não a conta."""
    limitar(f"esqueci:{ip_do_cliente(request)}", settings.limite_esqueci_por_ip, settings.limite_janela_segundos)
    return MensagemSaida(mensagem=senhas.solicitar_redefinicao(db, dados.email))


@router.post("/redefinir-senha", response_model=MensagemSaida)
def redefinir_senha(dados: RedefinirSenhaEntrada, db: DbSession):
    """Troca a senha usando o token recebido por e-mail (uso único, 30 min)."""
    senhas.redefinir(db, dados.token, dados.nova_senha)
    return MensagemSaida(mensagem="Senha alterada. Entre com a nova senha.")


@router.post("/alterar-senha", response_model=TokenSaida)
def alterar_senha(dados: AlterarSenhaEntrada, db: DbSession, usuario: UsuarioAtual):
    """Troca a senha de quem está logado. Devolve um token novo: os antigos deixam de valer."""
    return contas.emitir_sessao(senhas.alterar(db, usuario, dados.senha_atual, dados.nova_senha))


@router.get("/privacidade")
def aviso_de_privacidade():
    """Aviso de privacidade (LGPD): quais dados, para quê, base legal, compartilhamento, prazo e direitos."""
    return privacidade.aviso()


@router.get("/meus-dados")
def meus_dados(db: DbSession, usuario: UsuarioAtual):
    """Cópia de tudo o que a plataforma guarda sobre você (LGPD, art. 18, II e V). Sem senha nem tokens."""
    return privacidade.exportar(db, usuario)


@router.delete("/minha-conta", status_code=status.HTTP_204_NO_CONTENT)
def excluir_minha_conta(dados: ExcluirContaEntrada, db: DbSession, usuario: UsuarioAtual):
    """Exclui a conta e os dados pessoais ligados a ela (LGPD, art. 18, VI). Não dá para desfazer."""
    privacidade.excluir_conta(db, usuario, dados.senha)
    return Response(status_code=status.HTTP_204_NO_CONTENT)


@router.get("/dev/caixa-de-saida", include_in_schema=False)
def caixa_de_saida():
    """Só para desenvolvimento (TRILHA_EXPOR_CAIXA_DE_SAIDA=true e sem SMTP): os e-mails que seriam enviados.

    Em qualquer outro caso responde 404, como se a rota não existisse.
    """
    if not settings.expor_caixa_de_saida or settings.smtp_host:
        raise HTTPException(status.HTTP_404_NOT_FOUND, "Not Found")
    return [
        {"para": e.para, "assunto": e.assunto, "corpo": e.corpo, "enviado_em": e.enviado_em}
        for e in reversed(email.CAIXA_DE_SAIDA)
    ]
