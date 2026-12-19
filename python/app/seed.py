"""Dados de exemplo para demonstração. Rodado na inicialização se TRILHA_CRIAR_DADOS_EXEMPLO=true
e o banco estiver vazio.

Usuários criados (senha de todos: Trilha@2026):
  admin@trilha.dev     Admin
  prof@trilha.dev      Professor
  ana@trilha.dev       Aluno
  bruno@trilha.dev     Aluno
"""
import uuid

from sqlalchemy import select
from sqlalchemy.orm import Session

from app.config import settings
from app.models import (
    Aula,
    Curso,
    Material,
    Matricula,
    Modulo,
    Papel,
    Questao,
    Questionario,
    StatusCurso,
    TipoAula,
    TipoQuestionario,
    Topico,
    Usuario,
)
from app.security import gerar_hash_senha

SENHA_PADRAO = "Trilha@2026"

# PDF mínimo válido (uma página com texto) para o material de exemplo
PDF_EXEMPLO = (
    b"%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n"
    b"2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n"
    b"3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 595 842]/Contents 4 0 R"
    b"/Resources<</Font<</F1 5 0 R>>>>>>endobj\n"
    b"4 0 obj<</Length 58>>stream\nBT /F1 18 Tf 72 760 Td (Apostila - Pandas essencial) Tj ET\nendstream endobj\n"
    b"5 0 obj<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>endobj\n"
    b"trailer<</Root 1 0 R>>\n%%EOF\n"
)


def popular(db: Session) -> None:
    if db.scalar(select(Usuario.id).limit(1)):
        return

    def u(nome, email, papel):
        return Usuario(nome=nome, email=email, senha_hash=gerar_hash_senha(SENHA_PADRAO), papel=papel)

    admin = u("Administração", "admin@trilha.dev", Papel.ADMIN)
    prof = u("Prof. Ivan", "prof@trilha.dev", Papel.PROFESSOR)
    ana = u("Ana Souza", "ana@trilha.dev", Papel.ALUNO)
    bruno = u("Bruno Lima", "bruno@trilha.dev", Papel.ALUNO)
    db.add_all([admin, prof, ana, bruno])
    db.flush()

    curso = Curso(
        titulo="Introdução à Ciência de Dados com Python",
        descricao="Do zero à primeira análise: Python, Pandas, visualização e estatística descritiva.",
        categoria="Ciência de Dados",
        carga_horaria=20,
        status=StatusCurso.PUBLICADO,
        professor_id=prof.id,
        modulos=[
            Modulo(
                titulo="Fundamentos",
                ordem=1,
                aulas=[
                    Aula(titulo="O que é Ciência de Dados", tipo=TipoAula.VIDEO,
                         video_url="https://www.youtube.com/embed/X3paOmcrTjQ", duracao_minutos=12, ordem=1),
                    Aula(titulo="Configurando o ambiente (Jupyter)", tipo=TipoAula.TEXTO,
                         conteudo="Instale o Python 3.12+, crie um venv e rode `pip install jupyter pandas`.",
                         duracao_minutos=15, ordem=2),
                ],
            ),
            Modulo(
                titulo="Pandas na prática",
                ordem=2,
                aulas=[
                    Aula(titulo="Series e DataFrames", tipo=TipoAula.VIDEO,
                         video_url="https://www.youtube.com/embed/vmEHCJofslg", duracao_minutos=25, ordem=1),
                    Aula(titulo="Limpeza de dados", tipo=TipoAula.VIDEO,
                         video_url="https://www.youtube.com/embed/bDhvCp3_lYw", duracao_minutos=30, ordem=2),
                ],
            ),
        ],
    )
    db.add(curso)
    db.add(
        Curso(titulo="C# e .NET para iniciantes", descricao="Lógica, POO e APIs com ASP.NET Core.",
              categoria="Programação", carga_horaria=30, status=StatusCurso.RASCUNHO, professor_id=prof.id)
    )
    db.flush()

    db.add(
        Questionario(
            curso_id=curso.id, titulo="Quiz — Fundamentos", tipo=TipoQuestionario.QUIZ,
            nota_minima=60, max_tentativas=5, obrigatorio_para_certificado=False,
            questoes=[
                Questao(ordem=1, enunciado="Qual biblioteca Python é mais usada para manipular tabelas?",
                        alternativas=["NumPy", "Pandas", "Flask", "Requests"], indice_correto=1,
                        explicacao="Pandas fornece Series e DataFrame."),
                Questao(ordem=2, enunciado="Um notebook Jupyter tem extensão:",
                        alternativas=[".py", ".ipynb", ".csv", ".json"], indice_correto=1,
                        explicacao="IPython Notebook → .ipynb"),
            ],
        )
    )
    db.add(
        Questionario(
            curso_id=curso.id, titulo="Simulado final", tipo=TipoQuestionario.SIMULADO,
            nota_minima=70, max_tentativas=2, tempo_limite_minutos=20, obrigatorio_para_certificado=True,
            questoes=[
                Questao(ordem=1, enunciado="Qual método remove linhas com valores ausentes?",
                        alternativas=["df.fillna()", "df.dropna()", "df.drop_duplicates()", "df.isna()"],
                        indice_correto=1, explicacao="dropna() descarta linhas/colunas com NaN."),
                Questao(ordem=2, enunciado="df.shape retorna:",
                        alternativas=["Os tipos das colunas", "(linhas, colunas)", "As 5 primeiras linhas",
                                      "A média de cada coluna"],
                        indice_correto=1, explicacao="shape é uma tupla (linhas, colunas)."),
                Questao(ordem=3, enunciado="Para agrupar e somar vendas por região usamos:",
                        alternativas=["df.groupby('regiao')['vendas'].sum()", "df.sort_values('regiao')",
                                      "df.merge('regiao')", "df.pivot('vendas')"],
                        indice_correto=0, explicacao="groupby + agregação."),
            ],
        )
    )

    pasta = settings.pasta_materiais
    pasta.mkdir(parents=True, exist_ok=True)
    nome_interno = f"{uuid.uuid4().hex}.pdf"
    (pasta / nome_interno).write_bytes(PDF_EXEMPLO)
    db.add(Material(curso_id=curso.id, titulo="Apostila — Pandas essencial", nome_original="apostila-pandas.pdf",
                    caminho_arquivo=nome_interno, tamanho_bytes=len(PDF_EXEMPLO)))

    db.add_all([Matricula(aluno_id=ana.id, curso_id=curso.id), Matricula(aluno_id=bruno.id, curso_id=curso.id)])
    db.add(Topico(curso_id=curso.id, autor_id=bruno.id, titulo="Diferença entre loc e iloc?",
                  conteudo="Quando devo usar df.loc e quando df.iloc?"))
    db.commit()
