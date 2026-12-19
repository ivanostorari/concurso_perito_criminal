"""Servidor local que imita a Vercel: serve ../../public com os mesmos cabeçalhos de segurança de ../../vercel.json.

Uso:  python servidor.py [porta]        (padrão: 5599)

O `python -m http.server` não envia a política de segurança de conteúdo (CSP), então um erro de CSP só apareceria
depois de publicar. Os testes de ponta a ponta (e2e.js) rodam contra este servidor.
"""
import http.server, json, os, sys

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.normpath(os.path.join(AQUI, "..", ".."))
CABECALHOS = json.load(open(os.path.join(RAIZ, "vercel.json"), encoding="utf-8"))["headers"][0]["headers"]


class Tratador(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *a, **k):
        super().__init__(*a, directory=os.path.join(RAIZ, "public"), **k)

    def end_headers(self):
        for h in CABECALHOS:
            if h["key"] != "Strict-Transport-Security":  # HSTS não se aplica a http://127.0.0.1
                self.send_header(h["key"], h["value"].replace("; upgrade-insecure-requests", ""))
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def log_message(self, *a):
        pass


if __name__ == "__main__":
    porta = int(sys.argv[1]) if len(sys.argv) > 1 else 5599
    print(f"http://127.0.0.1:{porta}/  (Ctrl+C para parar)")
    http.server.ThreadingHTTPServer(("127.0.0.1", porta), Tratador).serve_forever()
