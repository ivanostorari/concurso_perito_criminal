// =====================================================================================================
// AcessoService.cs — Busca de cursos e regras de autorização (quem pode ver ou editar o quê)
// -----------------------------------------------------------------------------------------------------
// | Ação                                       | Quem                                         |
// |--------------------------------------------|----------------------------------------------|
// | Editar curso, módulos, aulas, PDFs, provas | Professor dono do curso ou Admin ("gestor")  |
// | Ver aulas, PDFs, fórum, avaliações         | Gestor ou aluno matriculado                  |
// | Ver curso em rascunho/arquivado            | Só o gestor (para os demais, 404)            |
//
// Espelho de python/app/services/acesso.py.
// QUANDO MEXER AQUI: uma nova regra de permissão entra como método Garantir... e é chamada pelo serviço.
// =====================================================================================================
using Microsoft.EntityFrameworkCore;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Services;

public sealed class AcessoService(TrilhaDbContext db)
{
    /// <summary>Carrega o curso com módulos e aulas (o "esqueleto" usado em quase toda tela). 404 se não existir.</summary>
    public async Task<Curso> ObterCursoAsync(int cursoId) =>
        await db.Cursos
            .Include(c => c.Modulos).ThenInclude(m => m.Aulas)
            .AsSplitQuery() // duas consultas simples em vez de um JOIN que repete as colunas do curso
            .FirstOrDefaultAsync(c => c.Id == cursoId)
        ?? throw new NaoEncontradoException("Curso não encontrado");

    /// <summary>Gestor = professor dono do curso ou Admin.</summary>
    public static bool EhGestor(Usuario u, Curso c) => u.Papel == Papel.Admin || c.ProfessorId == u.Id;

    public static void GarantirGestor(Usuario u, Curso c)
    {
        if (!EhGestor(u, c))
            throw new AcessoNegadoException("Apenas o professor responsável pelo curso pode fazer isso");
    }

    /// <summary>Matrícula do aluno no curso, ou null (não lança erro).</summary>
    public Task<Matricula?> ObterMatriculaAsync(int alunoId, int cursoId) =>
        db.Matriculas.FirstOrDefaultAsync(m => m.AlunoId == alunoId && m.CursoId == cursoId);

    /// <summary>Matrícula do usuário no curso; 403 se não estiver matriculado.</summary>
    public async Task<Matricula> GarantirMatriculaAsync(Usuario u, int cursoId) =>
        await ObterMatriculaAsync(u.Id, cursoId)
        ?? throw new AcessoNegadoException("Você precisa estar matriculado neste curso");

    /// <summary>Conteúdo (aulas, PDFs, fórum, avaliações) é liberado para gestores e alunos matriculados.</summary>
    public async Task GarantirAcessoConteudoAsync(Usuario u, Curso c)
    {
        if (EhGestor(u, c)) return;
        await GarantirMatriculaAsync(u, c.Id);
    }

    /// <summary>Rascunhos e arquivados só aparecem para o gestor; aos demais respondemos 404 (não revela que existe).</summary>
    public static void GarantirVisivel(Usuario? u, Curso c)
    {
        if (c.Status == StatusCurso.Publicado) return;
        if (u is not null && EhGestor(u, c)) return;
        throw new NaoEncontradoException("Curso não encontrado");
    }

    /// <summary>
    /// Quando um PDF ou tópico do fórum aponta para uma aula, ela tem de ser do mesmo curso.
    /// O curso precisa ter vindo de <see cref="ObterCursoAsync"/> (com as aulas carregadas).
    /// </summary>
    public static void GarantirAulaDoCurso(Curso curso, int? aulaId)
    {
        if (aulaId is not null && !curso.Aulas.Any(a => a.Id == aulaId))
            throw new RegraVioladaException("A aula informada não pertence a este curso");
    }
}
