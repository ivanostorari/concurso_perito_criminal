"""Configurações da aplicação.

O QUE FAZ
    Reúne num só lugar todos os parâmetros que mudam de um ambiente para outro (banco, chave do JWT,
    tempos do Pomodoro, SMTP...). Cada campo pode ser sobrescrito por variável de ambiente com o
    prefixo ``TRILHA_`` (ex.: ``TRILHA_JWT_SECRET``) ou por um arquivo ``.env`` na pasta ``python/``.

QUANDO MEXER AQUI
    - Para criar um parâmetro novo: adicione o campo com valor padrão seguro e documente-o no
      ``.env.example``. Em seguida use ``settings.<campo>`` onde precisar.
    - Nunca leia ``os.environ`` direto em outros módulos: passe sempre por ``settings``.
"""
from pathlib import Path

from pydantic import model_validator
from pydantic_settings import BaseSettings, SettingsConfigDict

CHAVE_JWT_DE_EXEMPLO = "troque-esta-chave-em-producao-com-pelo-menos-32-caracteres"


class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_prefix="TRILHA_", env_file=".env", extra="ignore")

    # ------------------------------------------------------------ Identidade
    nome_plataforma: str = "Plataforma de Estudos para Concurso"  # aparece no Swagger e nos e-mails
    # "desenvolvimento" ou "producao". Em produção a API se recusa a subir com configuração insegura (ver abaixo).
    ambiente: str = "desenvolvimento"

    # ------------------------------------------------------------ Banco e segurança
    database_url: str = "sqlite:///./trilha.db"
    jwt_secret: str = CHAVE_JWT_DE_EXEMPLO
    jwt_algoritmo: str = "HS256"
    jwt_expiracao_minutos: int = 60 * 8  # uma jornada de estudo; depois disso o aluno entra de novo

    # Sites autorizados a chamar a API pelo navegador (front-end). Em produção, coloque o domínio real.
    cors_origens: list[str] = ["http://localhost:5173", "http://localhost:3000"]

    # ------------------------------------------------------------ Materiais em PDF (RN-06)
    pasta_materiais: Path = Path("./storage/materiais")
    tamanho_maximo_pdf_mb: int = 20

    # ------------------------------------------------------------ Simulados (RN-03)
    # Folga (em segundos) após o tempo-limite para aceitar o envio: cobre a latência da rede.
    tolerancia_envio_segundos: int = 60

    # ------------------------------------------------------------ Pomodoro e tempo mínimo (RN-07)
    pomodoro_foco_minutos: int = 25
    pomodoro_pausa_curta_minutos: int = 5
    pomodoro_pausa_longa_minutos: int = 15
    pomodoro_ciclos_ate_pausa_longa: int = 4
    minutos_minimos_por_aula: int = 20

    # ------------------------------------------------------------ Redefinição de senha (RN-08)
    redefinicao_minutos: int = 30            # validade do link enviado por e-mail
    redefinicao_intervalo_segundos: int = 60  # no máximo um e-mail por minuto por conta
    url_redefinicao: str = "http://localhost:5173/redefinir-senha?token="

    # ------------------------------------------------------------ E-mail
    # Sem smtp_host, as mensagens vão para a caixa de saída de desenvolvimento (memória + log).
    smtp_host: str | None = None
    smtp_porta: int = 587
    smtp_usuario: str | None = None
    smtp_senha: str | None = None
    smtp_remetente: str = "Plataforma de Estudos <nao-responda@trilha.dev>"
    smtp_starttls: bool = True
    expor_caixa_de_saida: bool = False  # liga GET /auth/dev/caixa-de-saida (NUNCA em produção)

    # ------------------------------------------------------------ Dados de exemplo
    criar_dados_exemplo: bool = True  # desligue em produção

    # ------------------------------------------------------------ Limite de tentativas (força bruta e abuso)
    limite_janela_segundos: int = 15 * 60
    limite_login_falhas: int = 8        # senhas erradas por IP + e-mail na janela
    limite_cadastros_por_ip: int = 10   # contas criadas por IP na janela
    limite_esqueci_por_ip: int = 10     # pedidos de "esqueci minha senha" por IP na janela

    # ------------------------------------------------------------ Privacidade (LGPD)
    aviso_privacidade_versao: str = "2026-11-14"  # mude ao alterar o aviso; fica gravada em cada cadastro
    controlador_nome: str | None = None           # quem responde pelo tratamento (art. 9º, III)
    contato_privacidade: str | None = None        # e-mail do encarregado ou canal de atendimento (art. 9º, IV)

    @property
    def em_producao(self) -> bool:
        return self.ambiente.strip().lower() in ("producao", "produção", "production", "prod")

    @model_validator(mode="after")
    def _recusar_producao_insegura(self) -> "Settings":
        """Em produção, erros de configuração viram falha na subida, e não uma brecha descoberta depois."""
        if not self.em_producao:
            return self
        problemas = []
        if self.jwt_secret == CHAVE_JWT_DE_EXEMPLO or len(self.jwt_secret) < 32:
            problemas.append("TRILHA_JWT_SECRET precisa ser uma chave própria com 32 caracteres ou mais")
        if self.criar_dados_exemplo:
            problemas.append("TRILHA_CRIAR_DADOS_EXEMPLO precisa ser false (as contas de exemplo têm senha conhecida)")
        if self.expor_caixa_de_saida:
            problemas.append("TRILHA_EXPOR_CAIXA_DE_SAIDA precisa ser false (expõe links de redefinição de senha)")
        if any(o == "*" or o.startswith("http://") for o in self.cors_origens):
            problemas.append("TRILHA_CORS_ORIGENS precisa listar só os endereços https do front-end")
        if not self.controlador_nome or not self.contato_privacidade:
            problemas.append("TRILHA_CONTROLADOR_NOME e TRILHA_CONTATO_PRIVACIDADE são exigidos pela LGPD (art. 9º)")
        if problemas:
            raise ValueError("Configuração insegura para produção: " + "; ".join(problemas))
        return self


# Instância única, importada pelo resto do código: ``from app.config import settings``
settings = Settings()
