// =====================================================================================================
// AprendizagemService.cs — Matrícula, conclusão de aulas e progresso (RN-01 e RN-07)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   MatricularAsync     → inscreve o aluno num curso publicado (uma matrícula por aluno e curso).
//   ConcluirAulaAsync   → marca a aula como concluída se o aluno estudou o mínimo no Pomodoro; ao chegar
//                         a 100% grava a data de conclusão do curso. Idempotente.
//   MontarSaidaAsync    → resumo da matrícula (progresso, minutos de foco, ids das aulas ✓).
// Espelho de python/app/services/aprendizagem.py.
// QUANDO MEXER AQUI: para mudar o que conta como "aula concluída", altere ConcluirAulaAsync.
// =====================================================================================================
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trilha.Api.Infra;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Services;

/// <summary>Matrícula, conclusão de aulas e cálculo de progresso.</summary>
public sealed class AprendizagemService(TrilhaDbContext db, AcessoService acesso, EstudoService estudo, IOptions<TrilhaOptions> opcoes)
{
    public Task<int> TotalAulasAsync(int cursoId) =>
        db.Aulas.CountAsync(a => a.Modulo!.CursoId == cursoId);

    public Task<int> AulasConcluidasAsync(int matriculaId) =>
        db.ProgressoAulas.CountAsync(p => p.MatriculaId == matriculaId);

    public async Task<(int Feitas, int Total, int Percentual)> ProgressoAsync(Matricula m)
    {
        var total = await TotalAulasAsync(m.CursoId);
        var feitas = await AulasConcluidasAsync(m.Id);
        return (feitas, total, Regras.CalcularProgresso(feitas, total));
    }

    public async Task<MatriculaSaida> MatricularAsync(Usuario aluno, Curso curso)
    {
        if (curso.Status != StatusCurso.Publicado)
            throw new RegraVioladaException("Só é possível se matricular em cursos publicados");
        if (await acesso.ObterMatriculaAsync(aluno.Id, curso.Id) is not null)
            throw new ConflitoException("Você já está matriculado neste curso");

        var matricula = new Matricula { AlunoId = aluno.Id, CursoId = curso.Id };
        db.Matriculas.Add(matricula);
        await db.SaveChangesAsync();
        return await MontarSaidaAsync(matricula);
    }

    /// <summary>Idempotente: concluir duas vezes a mesma aula não duplica o progresso.</summary>
    public async Task<MatriculaSaida> ConcluirAulaAsync(Usuario aluno, Aula aula)
    {
        var matricula = await acesso.GarantirMatriculaAsync(aluno, aula.Modulo!.CursoId);

        var jaConcluida = await db.ProgressoAulas.AnyAsync(p => p.MatriculaId == matricula.Id && p.AulaId == aula.Id);
        if (!jaConcluida)
        {
            // RN-07: só conclui quem estudou o tempo mínimo (registrado pelo Pomodoro)
            var pendencia = Regras.PendenciaEstudo(
                await estudo.MinutosNaAulaAsync(matricula.Id, aula.Id), opcoes.Value.MinutosMinimosPorAula);
            if (pendencia is not null) throw new RegraVioladaException(pendencia);

            db.ProgressoAulas.Add(new ProgressoAula { MatriculaId = matricula.Id, AulaId = aula.Id });
            await db.SaveChangesAsync();
        }

        var (_, _, pct) = await ProgressoAsync(matricula);
        if (pct == 100 && matricula.ConcluidoEm is null)
        {
            matricula.ConcluidoEm = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
        return await MontarSaidaAsync(matricula);
    }

    public async Task<MatriculaSaida> MontarSaidaAsync(Matricula m)
    {
        var curso = m.Curso ?? await db.Cursos.FindAsync(m.CursoId) ?? throw new NaoEncontradoException("Curso não encontrado");
        var (feitas, total, pct) = await ProgressoAsync(m);
        return new MatriculaSaida(m.Id, CursoResumo.De(curso), m.MatriculadoEm, m.ConcluidoEm, feitas, total, pct,
            await estudo.MinutosNaMatriculaAsync(m.Id),
            await db.ProgressoAulas.Where(p => p.MatriculaId == m.Id).Select(p => p.AulaId).ToListAsync());
    }

    public async Task<List<MatriculaSaida>> MinhasMatriculasAsync(Usuario aluno)
    {
        var matriculas = await db.Matriculas.Include(m => m.Curso)
            .Where(m => m.AlunoId == aluno.Id)
            .OrderByDescending(m => m.MatriculadoEm)
            .ToListAsync();

        var saida = new List<MatriculaSaida>();
        foreach (var m in matriculas) saida.Add(await MontarSaidaAsync(m));
        return saida;
    }
}
