// =====================================================================================================
// DadosExemplo.cs — Dados de demonstração
// -----------------------------------------------------------------------------------------------------
// Roda no primeiro start se Trilha:CriarDadosExemplo = true e o banco estiver vazio.
// Cria admin@, prof@, ana@ e bruno@trilha.dev (senha Trilha@2026), um curso publicado com módulos,
// aulas, um PDF, um quiz e um simulado. Desligue em produção.
// =====================================================================================================
using System.Text;
using Trilha.Domain;

namespace Trilha.Infrastructure;

/// <summary>
/// Dados de demonstração — os mesmos do seed Python.
/// Senha de todos: Trilha@2026 (admin@, prof@, ana@, bruno@trilha.dev).
/// </summary>
public static class DadosExemplo
{
    public const string SenhaPadrao = "Trilha@2026";

    public static readonly byte[] PdfExemplo = Encoding.ASCII.GetBytes(
        "%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n" +
        "2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n" +
        "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 595 842]/Contents 4 0 R" +
        "/Resources<</Font<</F1 5 0 R>>>>>>endobj\n" +
        "4 0 obj<</Length 58>>stream\nBT /F1 18 Tf 72 760 Td (Apostila - Pandas essencial) Tj ET\nendstream endobj\n" +
        "5 0 obj<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>endobj\n" +
        "trailer<</Root 1 0 R>>\n%%EOF\n");

    public static void Popular(TrilhaDbContext db, string pastaMateriais)
    {
        if (db.Usuarios.Any()) return;

        Usuario U(string nome, string email, Papel papel) =>
            new() { Nome = nome, Email = email, SenhaHash = HashSenha.Gerar(SenhaPadrao), Papel = papel };

        var admin = U("Administração", "admin@trilha.dev", Papel.Admin);
        var prof = U("Prof. Ivan", "prof@trilha.dev", Papel.Professor);
        var ana = U("Ana Souza", "ana@trilha.dev", Papel.Aluno);
        var bruno = U("Bruno Lima", "bruno@trilha.dev", Papel.Aluno);
        db.Usuarios.AddRange(admin, prof, ana, bruno);
        db.SaveChanges();

        var curso = new Curso
        {
            Titulo = "Introdução à Ciência de Dados com Python",
            Descricao = "Do zero à primeira análise: Python, Pandas, visualização e estatística descritiva.",
            Categoria = "Ciência de Dados",
            CargaHoraria = 20,
            Status = StatusCurso.Publicado,
            ProfessorId = prof.Id,
            Modulos =
            [
                new Modulo
                {
                    Titulo = "Fundamentos", Ordem = 1,
                    Aulas =
                    [
                        new Aula { Titulo = "O que é Ciência de Dados", Tipo = TipoAula.Video, VideoUrl = "https://www.youtube.com/embed/X3paOmcrTjQ", DuracaoMinutos = 12, Ordem = 1 },
                        new Aula { Titulo = "Configurando o ambiente (Jupyter)", Tipo = TipoAula.Texto, Conteudo = "Instale o Python 3.12+, crie um venv e rode `pip install jupyter pandas`.", DuracaoMinutos = 15, Ordem = 2 },
                    ],
                },
                new Modulo
                {
                    Titulo = "Pandas na prática", Ordem = 2,
                    Aulas =
                    [
                        new Aula { Titulo = "Series e DataFrames", Tipo = TipoAula.Video, VideoUrl = "https://www.youtube.com/embed/vmEHCJofslg", DuracaoMinutos = 25, Ordem = 1 },
                        new Aula { Titulo = "Limpeza de dados", Tipo = TipoAula.Video, VideoUrl = "https://www.youtube.com/embed/bDhvCp3_lYw", DuracaoMinutos = 30, Ordem = 2 },
                    ],
                },
            ],
            Questionarios =
            [
                new Questionario
                {
                    Titulo = "Quiz — Fundamentos", Tipo = TipoQuestionario.Quiz, NotaMinima = 60, MaxTentativas = 5, ObrigatorioParaCertificado = false,
                    Questoes =
                    [
                        new Questao { Ordem = 1, Enunciado = "Qual biblioteca Python é mais usada para manipular tabelas?", Alternativas = ["NumPy", "Pandas", "Flask", "Requests"], IndiceCorreto = 1, Explicacao = "Pandas fornece Series e DataFrame." },
                        new Questao { Ordem = 2, Enunciado = "Um notebook Jupyter tem extensão:", Alternativas = [".py", ".ipynb", ".csv", ".json"], IndiceCorreto = 1, Explicacao = "IPython Notebook → .ipynb" },
                    ],
                },
                new Questionario
                {
                    Titulo = "Simulado final", Tipo = TipoQuestionario.Simulado, NotaMinima = 70, MaxTentativas = 2, TempoLimiteMinutos = 20, ObrigatorioParaCertificado = true,
                    Questoes =
                    [
                        new Questao { Ordem = 1, Enunciado = "Qual método remove linhas com valores ausentes?", Alternativas = ["df.fillna()", "df.dropna()", "df.drop_duplicates()", "df.isna()"], IndiceCorreto = 1, Explicacao = "dropna() descarta linhas/colunas com NaN." },
                        new Questao { Ordem = 2, Enunciado = "df.shape retorna:", Alternativas = ["Os tipos das colunas", "(linhas, colunas)", "As 5 primeiras linhas", "A média de cada coluna"], IndiceCorreto = 1, Explicacao = "shape é uma tupla (linhas, colunas)." },
                        new Questao { Ordem = 3, Enunciado = "Para agrupar e somar vendas por região usamos:", Alternativas = ["df.groupby('regiao')['vendas'].sum()", "df.sort_values('regiao')", "df.merge('regiao')", "df.pivot('vendas')"], IndiceCorreto = 0, Explicacao = "groupby + agregação." },
                    ],
                },
            ],
        };
        db.Cursos.Add(curso);
        db.Cursos.Add(new Curso
        {
            Titulo = "C# e .NET para iniciantes", Descricao = "Lógica, POO e APIs com ASP.NET Core.",
            Categoria = "Programação", CargaHoraria = 30, Status = StatusCurso.Rascunho, ProfessorId = prof.Id,
        });
        db.SaveChanges();

        Directory.CreateDirectory(pastaMateriais);
        var nomeInterno = $"{Guid.NewGuid():N}.pdf";
        File.WriteAllBytes(Path.Combine(pastaMateriais, nomeInterno), PdfExemplo);
        db.Materiais.Add(new Material
        {
            CursoId = curso.Id, Titulo = "Apostila — Pandas essencial", NomeOriginal = "apostila-pandas.pdf",
            CaminhoArquivo = nomeInterno, TamanhoBytes = PdfExemplo.Length,
        });

        db.Matriculas.AddRange(
            new Matricula { AlunoId = ana.Id, CursoId = curso.Id },
            new Matricula { AlunoId = bruno.Id, CursoId = curso.Id });
        db.Topicos.Add(new Topico
        {
            CursoId = curso.Id, AutorId = bruno.Id, Titulo = "Diferença entre loc e iloc?",
            Conteudo = "Quando devo usar df.loc e quando df.iloc?",
        });
        db.SaveChanges();
    }
}
