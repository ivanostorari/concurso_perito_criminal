"""Envio de e-mail.

O QUE FAZ
    - Com ``TRILHA_SMTP_HOST`` configurado: envia de verdade por SMTP (com STARTTLS por padrão).
    - Sem SMTP: guarda a mensagem na ``CAIXA_DE_SAIDA`` (memória, últimas 50) e escreve no log.
      Serve para desenvolvimento, testes automáticos e demonstrações.

QUANDO MEXER AQUI
    Para usar um serviço como SendGrid ou Amazon SES via API, troque o corpo de ``enviar`` mantendo a
    mesma assinatura: o resto do sistema não precisa mudar.
"""
import logging
import smtplib
from collections import deque
from dataclasses import dataclass, field
from datetime import datetime, timezone
from email.message import EmailMessage

from app.config import settings

log = logging.getLogger("trilha.email")


@dataclass
class EmailEnviado:
    """Registro de um e-mail na caixa de saída de desenvolvimento."""

    para: str
    assunto: str
    corpo: str
    enviado_em: datetime = field(default_factory=lambda: datetime.now(timezone.utc))


# deque com maxlen descarta os mais antigos sozinho: a memória não cresce sem limite
CAIXA_DE_SAIDA: deque[EmailEnviado] = deque(maxlen=50)


def enviar(para: str, assunto: str, corpo: str) -> None:
    """Envia um e-mail de texto simples."""
    if not settings.smtp_host:
        CAIXA_DE_SAIDA.append(EmailEnviado(para, assunto, corpo))
        log.warning("E-mail de desenvolvimento para %s — %s\n%s", para, assunto, corpo)
        return

    msg = EmailMessage()
    msg["From"] = settings.smtp_remetente
    msg["To"] = para
    msg["Subject"] = assunto
    msg.set_content(corpo)
    with smtplib.SMTP(settings.smtp_host, settings.smtp_porta, timeout=15) as smtp:
        if settings.smtp_starttls:
            smtp.starttls()
        if settings.smtp_usuario:
            smtp.login(settings.smtp_usuario, settings.smtp_senha or "")
        smtp.send_message(msg)
