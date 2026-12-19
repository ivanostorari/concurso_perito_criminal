"""Extrai do próprio código: rotas, tabelas, arquivos (com a 1ª linha do cabeçalho) e contagens."""
import ast, json, os, re, sys, pathlib
raiz = pathlib.Path(sys.argv[1]); saida = pathlib.Path(sys.argv[2])
os.environ["TRILHA_CRIAR_DADOS_EXEMPLO"] = "false"
os.environ["TRILHA_DATABASE_URL"] = "sqlite://"
sys.path.insert(0, str(raiz / "python"))
from app.main import app
from app.database import Base

from app.main import ROTAS, PREFIXO
rotas = []
for r in [r for mod in ROTAS for r in mod.router.routes]:
    if not getattr(r, "include_in_schema", True): continue
    deps = " ".join(str(d.call) for d in r.dependant.dependencies) if hasattr(r, "dependant") else ""
    acesso = "Professor/Admin" if "exigir_papel" in str([d.call for d in r.dependant.dependencies]) else ""
    def tem(nome, dep):
        return any(getattr(x.call, "__name__", "") == nome for x in dep.dependencies) or any(tem(nome, x) for x in dep.dependencies)
    if not acesso:
        acesso = "Login" if tem("usuario_atual", r.dependant) else "Público"
    if tem("_checar", r.dependant): acesso = "Professor/Admin"
    for m in sorted(r.methods - {"HEAD"}):
        rotas.append({"metodo": m, "caminho": PREFIXO + r.path, "grupo": (r.tags or ["Certificados"])[0], "acesso": acesso, "funcao": r.endpoint.__name__})

tabelas = [{"nome": t.name, "colunas": [c.name for c in t.columns]} for t in Base.metadata.sorted_tables]

def doc_py(p):
    d = ast.get_docstring(ast.parse(p.read_text(encoding="utf-8"))) or ""
    return d.strip().split("\n")[0]
def doc_cs(p):
    ls = p.read_text(encoding="utf-8").split("\n")
    if ls and ls[0].startswith("// ====="):
        t = ls[1][3:]
        return t.split(" — ", 1)[1] if " — " in t else t
    m = re.search(r"/// <summary>(.*?)</summary>", p.read_text(encoding="utf-8"), re.S)
    return re.sub(r"\s*///\s*", " ", m.group(1)).strip() if m else ""

arquivos = []
for p in sorted((raiz / "python").rglob("*.py")):
    if "__pycache__" in str(p) or p.name == "__init__.py": continue
    arquivos.append({"camada": "Python", "arquivo": str(p.relative_to(raiz)), "linhas": len(p.read_text().splitlines()), "resumo": doc_py(p)})
for base, camada in (("dotnet", "C#"), ("mobile", "MAUI")):
    for p in sorted((raiz / base).rglob("*.cs")):
        if "/obj/" in str(p) or "/bin/" in str(p): continue
        arquivos.append({"camada": camada, "arquivo": str(p.relative_to(raiz)), "linhas": len(p.read_text().splitlines()), "resumo": doc_cs(p)})
telas = []
for p in sorted((raiz / "mobile").rglob("*Page.xaml")):
    t = re.search(r'Title="([^"]*)"', p.read_text()); vm = re.search(r'x:DataType="vm:(\w+)"', p.read_text())
    telas.append({"tela": p.stem, "titulo": t.group(1) if t else "", "viewmodel": vm.group(1) if vm else ""})

aulas = {}
for cid, var in (("gerais", "AULAS"), ("ti", "TI")):
    pass
# Aulas por trilha: cada aula começa uma linha com ["código", ...
def contar(prefixo):
    return sum(len(re.findall(r'^\["[^"]+",', f.read_text(encoding="utf-8"), re.M))
               for f in (raiz / "prototipo/conteudo").glob(prefixo + "_*.js"))
paginas = {"gerais": [0] * contar("gerais"), "ti": [0] * contar("ti"), "analista": [0] * contar("analista")}
json.dump({"rotas": rotas, "tabelas": tabelas, "arquivos": arquivos, "telas": telas,
           "aulas": {k: len(v) for k, v in paginas.items()}}, open(saida, "w"), ensure_ascii=False, indent=1)
print(len(rotas), "rotas", len(tabelas), "tabelas", len(arquivos), "arquivos", len(telas), "telas")
