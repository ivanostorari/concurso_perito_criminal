"""Gera o PDF completo de cada bloco (resumos, flashcards, questões e gabarito comentado).

O QUE FAZ
    Abre o próprio protótipo (trilha-prototipo.html) no Chromium com o endereço #imprimir=<curso>:<bloco>,
    que desenha o documento do bloco em vez do aplicativo, e salva o PDF em:
        prototipo/pdf/<curso>-<bloco>.pdf   (para abrir o protótipo direto do disco)
        public/pdf/<curso>-<bloco>.pdf      (publicado na Vercel)

COMO USAR
    python build.py && python gerar_pdfs.py          # requer: pip install playwright && playwright install chromium
    python gerar_pdfs.py analista                     # só os blocos de um curso
"""
import json
import sys
from pathlib import Path

from playwright.sync_api import sync_playwright

PASTA = Path(__file__).resolve().parent
HTML = PASTA / "trilha-prototipo.html"
DESTINOS = [PASTA / "pdf", PASTA.parent / "public" / "pdf"]
RODAPE = ('<div style="font:7pt sans-serif;color:#8a93a3;width:100%;padding:0 14mm;display:flex;justify-content:space-between">'
          '<span>Plataforma de Estudos para Concurso</span><span><span class="pageNumber"></span> / <span class="totalPages"></span></span></div>')


def main(filtro: str | None = None) -> None:
    for d in DESTINOS:
        d.mkdir(parents=True, exist_ok=True)
    with sync_playwright() as pw:
        navegador = pw.chromium.launch()
        pagina = navegador.new_page()
        # Fontes externas não são necessárias para o PDF (usa as fontes do sistema)
        pagina.route("**/*", lambda r: r.abort() if r.request.url.startswith("http") else r.continue_())
        pagina.goto(HTML.as_uri())
        blocos = pagina.evaluate("CURSOS.map(c => [c.id, c.mods.map(m => m.cod)])")
        for cid, cods in blocos:
            if filtro and cid != filtro:
                continue
            for cod in cods:
                pagina.goto(f"{HTML.as_uri()}#imprimir={cid}:{cod}")
                pagina.reload()
                pagina.wait_for_selector(".imprimir")
                pdf = pagina.pdf(format="A4", print_background=True, display_header_footer=True,
                                 header_template="<div></div>", footer_template=RODAPE,
                                 margin={"top": "14mm", "bottom": "16mm", "left": "14mm", "right": "14mm"})
                for d in DESTINOS:
                    (d / f"{cid}-{cod}.pdf").write_bytes(pdf)
                print(f"{cid}-{cod}.pdf  {len(pdf) // 1024} KB")
        navegador.close()


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else None)
