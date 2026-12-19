"""Upload e download de materiais em PDF (RN-06).

O QUE FAZ
    - ``enviar``: o professor envia um PDF. O arquivo é gravado em blocos de 1 MB (não carrega tudo na
      memória), com um nome interno aleatório (UUID). Depois a RN-06 confere extensão, tamanho e assinatura.
      Se algo falhar, o arquivo parcial é apagado.
    - ``caminho_fisico``: onde o PDF está no disco, para a rota de download devolvê-lo.

POR QUE NOME ALEATÓRIO
    O nome enviado pelo usuário fica só como metadado (``nome_original``). Gravar com ele permitiria
    ataques de "path traversal" (ex.: ``../../config.py``) e colisões entre arquivos de mesmo nome.

QUANDO MEXER AQUI
    Para guardar em nuvem (S3, Azure Blob), troque a gravação em ``enviar`` e ``caminho_fisico`` por
    chamadas ao serviço, mantendo ``caminho_arquivo`` como a chave do objeto.
"""
import uuid
from pathlib import Path

from fastapi import UploadFile
from sqlalchemy.orm import Session

from app.config import settings
from app.errors import NaoEncontradoError, RegraVioladaError
from app.models import Curso, Material, Usuario
from app.services import regras
from app.services.acesso import garantir_aula_do_curso, garantir_gestor

TAMANHO_BLOCO = 1024 * 1024  # 1 MB


async def enviar(
    db: Session, professor: Usuario, curso: Curso, arquivo: UploadFile, titulo: str, aula_id: int | None
) -> Material:
    """Grava o PDF e cria o registro em ``materiais``. 422 se o arquivo não passar na RN-06."""
    garantir_gestor(professor, curso)
    garantir_aula_do_curso(db, aula_id, curso)

    limite = settings.tamanho_maximo_pdf_mb * 1024 * 1024
    nome_interno = f"{uuid.uuid4().hex}.pdf"
    destino = _pasta() / nome_interno

    tamanho = 0
    cabecalho = b""
    try:
        with destino.open("wb") as f:
            while bloco := await arquivo.read(TAMANHO_BLOCO):
                if not cabecalho:
                    cabecalho = bloco[:8]  # primeiros bytes, para conferir a assinatura %PDF-
                tamanho += len(bloco)
                if tamanho > limite:
                    break  # para de ler: o validar_pdf abaixo vai recusar pelo tamanho
                f.write(bloco)
        erro = regras.validar_pdf(arquivo.filename or "", cabecalho, tamanho, limite)
        if erro:
            raise RegraVioladaError(erro)
    except Exception:
        destino.unlink(missing_ok=True)  # não deixa arquivo pela metade no disco
        raise

    material = Material(
        curso_id=curso.id,
        aula_id=aula_id,
        titulo=titulo,
        nome_original=Path(arquivo.filename or "material.pdf").name,  # .name descarta pastas no nome
        caminho_arquivo=nome_interno,
        tamanho_bytes=tamanho,
    )
    db.add(material)
    db.commit()
    db.refresh(material)
    return material


def caminho_fisico(material: Material) -> Path:
    """Caminho do PDF no disco; 404 se o registro existe mas o arquivo sumiu."""
    caminho = _pasta() / material.caminho_arquivo
    if not caminho.exists():
        raise NaoEncontradoError("Arquivo não encontrado no armazenamento")
    return caminho


def _pasta() -> Path:
    """Pasta configurada para os PDFs, criada na primeira vez que for usada."""
    pasta = Path(settings.pasta_materiais)
    pasta.mkdir(parents=True, exist_ok=True)
    return pasta
