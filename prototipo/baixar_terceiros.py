"""Baixa para dentro do site as fontes e o leitor de PDF que antes vinham de servidores de terceiros.

Uso:  python baixar_terceiros.py

Por que existe: carregar fontes do Google Fonts e scripts de uma CDN envia o endereço IP de cada visitante a
essas empresas (dado pessoal, LGPD) e impede uma política de segurança de conteúdo (CSP) restrita ao próprio site.
Com os arquivos em ../public/fonts e ../public/vendor, o site não faz nenhuma requisição a terceiros.

Só é preciso rodar de novo para trocar as fontes ou a versão do pdf.js.
"""
import os, re, urllib.request

AQUI = os.path.dirname(os.path.abspath(__file__))
PUBLIC = os.path.join(AQUI, "..", "public")
UA = {"User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36"}
FONTES_CSS = ("https://fonts.googleapis.com/css2?family=Bricolage+Grotesque:opsz,wght@12..96,700;12..96,800"
              "&family=Plus+Jakarta+Sans:wght@400;500;600;700;800&family=JetBrains+Mono:wght@500;600&display=swap")
PDFJS = "https://cdnjs.cloudflare.com/ajax/libs/pdf.js/3.11.174/"
SUBCONJUNTOS = {"latin", "latin-ext"}  # português não precisa dos demais (cirílico, grego, vietnamita)


def baixar(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60) as r:
        return r.read()


def fontes():
    pasta = os.path.join(PUBLIC, "fonts"); os.makedirs(pasta, exist_ok=True)
    css = baixar(FONTES_CSS).decode("utf-8")
    saida, vistos = [], {}
    for sub, bloco in re.findall(r"/\* ([a-z-]+) \*/\s*(@font-face\s*{[^}]+})", css):
        if sub not in SUBCONJUNTOS:
            continue
        url = re.search(r"url\((https://[^)]+\.woff2)\)", bloco).group(1)
        if url not in vistos:  # fontes variáveis repetem o mesmo arquivo para vários pesos
            familia = re.search(r"font-family: '([^']+)'", bloco).group(1).replace(" ", "")
            nome = f"{familia}-{sub}-{len(vistos) + 1}.woff2"
            open(os.path.join(pasta, nome), "wb").write(baixar(url))
            vistos[url] = nome
        saida.append(f"/* {sub} */\n" + bloco.replace(url, vistos[url]))
    open(os.path.join(pasta, "fontes.css"), "w", encoding="utf-8", newline="\n").write("\n".join(saida) + "\n")
    print(len(vistos), "arquivos de fonte,", len(saida), "regras @font-face")


def pdfjs():
    pasta = os.path.join(PUBLIC, "vendor"); os.makedirs(pasta, exist_ok=True)
    for nome in ("pdf.min.js", "pdf.worker.min.js"):
        dados = baixar(PDFJS + nome)
        open(os.path.join(pasta, nome), "wb").write(dados)
        print(nome, len(dados), "bytes")


if __name__ == "__main__":
    fontes(); pdfjs()
