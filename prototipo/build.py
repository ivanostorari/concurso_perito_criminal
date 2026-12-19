"""Gera o protótipo navegável (um único arquivo HTML) a partir do template e dos conteúdos.

O QUE FAZ
    1. Lê ``template.html`` (layout, estilos e toda a lógica em JavaScript).
    2. Junta os arquivos de ``conteudo/*.js`` (resumos das aulas e questões das avaliações) e o índice de
       páginas das apostilas (``conteudo/paginas.json``).
    3. Troca o marcador ``/*__DADOS__*/`` do template por esses dados.
    4. Grava ``trilha-prototipo.html`` (abrir no navegador) e ``../public/index.html`` (publicado na Vercel).
    5. Atualiza em ``../vercel.json`` os cabeçalhos de segurança, com o hash do script desta versão (CSP).

COMO USAR
    python build.py

QUANDO MEXER AQUI
    Arquivo de conteúdo novo (ex.: outro concurso): crie ``conteudo/<nome>.js`` e acrescente o nome em
    ``ARQUIVOS``, na ordem em que deve ser carregado.
    Questões de um bloco novo: crie ``conteudo/questoes_<curso>_<bloco>.js`` (entra sozinho).
    Depois rode ``python gerar_pdfs.py`` para gerar o PDF completo de cada bloco.
"""
import base64
import hashlib
import json
import re
from pathlib import Path

PASTA = Path(__file__).resolve().parent
MARCADOR = "/*__DADOS__*/"
CR, LF = chr(13), chr(10)  # quebras de linha (Windows usa CR+LF; o site publicado usa só LF)

# Ordem importa: os arquivos de aulas fazem AULAS.push / TI.push / ANALISTA.push; avaliacoes.js vem por último
ARQUIVOS = [
    "grade_pcto", "pcto",                                   # Concurso PC-TO 2027 (Perito Oficial, Área 3): conteúdo programático e aulas
]


def montar() -> str:
    dados = "const GRADE_GERAIS = [];\nconst GRADE_T = [];\nconst AULAS = [];\nconst TI = [];\nconst ANALISTA = [];\nconst IFG_GERAIS = [];\nconst IFG_TI = [];\nconst PCTO_GERAIS = [];\nconst PCTO_TI = [];\nconst QUESTOES = {};\nconst MATERIAL = {};\n"
    for nome in ARQUIVOS:
        dados += (PASTA / "conteudo" / f"{nome}.js").read_text(encoding="utf-8") + "\n"
    # Questões por tópico: todo arquivo conteudo/questoes_*.js entra automaticamente
    # Material de estudo completo por tópico: conteudo/material_*.js (MATERIAL["curso:cod"] = [...])
    for arq in sorted((PASTA / "conteudo").glob("material_*.js")):
        dados += arq.read_text(encoding="utf-8") + "\n"
    for arq in sorted((PASTA / "conteudo").glob("questoes_*.js")):
        dados += arq.read_text(encoding="utf-8") + "\n"
    paginas = json.loads((PASTA / "conteudo" / "paginas.json").read_text(encoding="utf-8"))
    dados += "const PAGINAS = " + json.dumps(paginas, ensure_ascii=False) + ";\n"

    template = (PASTA / "template.html").read_text(encoding="utf-8")
    if template.count(MARCADOR) != 1:
        raise SystemExit(f"O template precisa ter o marcador {MARCADOR} exatamente uma vez")
    # Sem a declaração de UTF-8 nos primeiros bytes, um navegador que abre o arquivo do disco (ou um servidor
    # que não informa o charset) pode ler "ç" como "Ã§". As tags <html>/<head> são opcionais no HTML5.
    return CABECALHO + template.replace(MARCADOR, dados)


CABECALHO = (
    '<!doctype html>\n<html lang="pt-BR">\n<meta charset="utf-8">\n'
    '<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">\n'
)


def cabecalhos_de_seguranca(html: str) -> list:
    """Cabeçalhos HTTP que a Vercel envia com todas as páginas (vão para ../vercel.json).

    A política de segurança de conteúdo (CSP) só deixa rodar o script embutido desta versão do site, identificado
    pelo seu hash SHA-256, e o pdf.js servido pelo próprio site. Um script injetado na página (XSS) ou vindo de
    outro endereço é bloqueado pelo navegador. Por isso o hash é recalculado a cada build.
    """
    scripts = re.findall(r"<script>(.*?)</script>", html, flags=re.S)
    if len(scripts) != 1:
        raise SystemExit(f"Esperava 1 script embutido no HTML, achei {len(scripts)}; revise a CSP em build.py")
    # O navegador calcula o hash com as quebras de linha ja normalizadas para LF
    texto = scripts[0].replace(CR + LF, LF).replace(CR, LF)
    sha = base64.b64encode(hashlib.sha256(texto.encode("utf-8")).digest()).decode()
    csp = "; ".join([
        "default-src 'self'",
        f"script-src 'self' 'sha256-{sha}'",   # sem 'unsafe-inline' e sem 'unsafe-eval'
        "style-src 'self' 'unsafe-inline'",     # os estilos ficam embutidos na página
        "img-src 'self' data: blob:",
        "font-src 'self'",
        "connect-src 'self'",
        "worker-src 'self' blob:",              # pdf.js desenha as páginas num worker
        "object-src 'none'",
        "base-uri 'self'",
        "form-action 'self'",
        "frame-ancestors 'none'",               # o site não pode ser embutido em outro (clickjacking)
        "upgrade-insecure-requests",
    ])
    return [
        {"key": "Content-Security-Policy", "value": csp},
        {"key": "Strict-Transport-Security", "value": "max-age=63072000; includeSubDomains; preload"},
        {"key": "X-Content-Type-Options", "value": "nosniff"},
        {"key": "X-Frame-Options", "value": "DENY"},
        {"key": "Referrer-Policy", "value": "no-referrer"},
        {"key": "Permissions-Policy", "value": "camera=(), microphone=(), geolocation=(), payment=(), usb=(), interest-cohort=()"},
        {"key": "Cross-Origin-Opener-Policy", "value": "same-origin"},
        {"key": "Cross-Origin-Resource-Policy", "value": "same-origin"},
    ]


def gravar_vercel(html: str) -> None:
    arquivo = PASTA.parent / "vercel.json"
    cfg = json.loads(arquivo.read_text(encoding="utf-8"))
    cfg["headers"] = [{"source": "/(.*)", "headers": cabecalhos_de_seguranca(html)}]
    arquivo.write_text(json.dumps(cfg, ensure_ascii=False, indent=2) + LF, encoding="utf-8", newline=LF)


if __name__ == "__main__":
    html = montar().replace(CR + LF, LF)
    # newline=LF: o hash da CSP é calculado sobre este texto; não deixar o Windows trocar as quebras de linha
    (PASTA / "trilha-prototipo.html").write_text(html, encoding="utf-8", newline=LF)
    publico = PASTA.parent / "public"
    publico.mkdir(exist_ok=True)
    (publico / "index.html").write_text(html, encoding="utf-8", newline=LF)
    gravar_vercel(html)
    print(f"{len(html):,} bytes → trilha-prototipo.html e public/index.html (CSP atualizada em vercel.json)")
