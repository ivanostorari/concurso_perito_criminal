// =====================================================================================================
// PainelService.cs — Indicadores do painel do professor
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Para um curso: matriculados, concluintes, progresso médio, certificados emitidos, tópicos sem resposta;
//   por aluno (do mais atrasado ao mais adiantado): progresso e minutos de foco;
//   por avaliação: tentativas, média e taxa de aprovação (melhor nota de cada aluno ≥ mínima).
// Espelho de python/app/services/painel.py. Indicador novo: calcule aqui e adicione em PainelCurso (Dtos.cs).
// =====================================================================================================
using Microsoft.EntityFrameworkCore;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Services;

/// <summary>Indicadores do painel do professor.</summary>
public sealed class PainelService(TrilhaDbContext db, AprendizagemService aprendizagem, EstudoService estudo)
{
    public async Task<PainelCurso> MontarAsync(Curso curso)
    {
        var matriculas = await db.Matriculas.Include(m => m.Aluno).Where(m => m.CursoId == curso.Id).ToListAsync();
        var total = await aprendizagem.TotalAulasAsync(curso.Id);

        var alunos = new List<AlunoNoPainel>();
        foreach (var m in matriculas)
        {
            var pct = Regras.CalcularProgresso(await aprendizagem.AulasConcluidasAsync(m.Id), total);
            alunos.Add(new AlunoNoPainel(m.AlunoId, m.Aluno!.Nome, pct, pct == 100, await estudo.MinutosNaMatriculaAsync(m.Id)));
        }
        alunos = alunos.OrderBy(a => a.Progresso).ToList(); // mais atrasado primeiro

        var questionarios = new List<DesempenhoQuestionario>();
        foreach (var q in await db.Questionarios.Where(q => q.CursoId == curso.Id).ToListAsync())
        {
            var finalizadas = db.Tentativas.Where(t => t.QuestionarioId == q.Id && t.Status == StatusTentativa.Finalizada);
            var qtd = await finalizadas.CountAsync();
            var media = await finalizadas.AverageAsync(t => (double?)t.Nota);
            // Aprovação por aluno: melhor nota de cada um >= mínima
            var melhores = await finalizadas.GroupBy(t => t.AlunoId).Select(g => g.Max(t => t.Nota)).ToListAsync();
            var aprovados = melhores.Count(n => n >= q.NotaMinima);

            questionarios.Add(new DesempenhoQuestionario(
                q.Id, q.Titulo, q.Tipo, qtd,
                media is null ? null : (double?)Math.Round(media.Value, 2),
                melhores.Count == 0 ? null : (double?)Math.Round(aprovados * 100.0 / melhores.Count, 1)));
        }

        var semResposta = await db.Topicos.CountAsync(t => t.CursoId == curso.Id && !t.Respostas.Any());
        var certificados = await db.Certificados.CountAsync(c => c.Matricula!.CursoId == curso.Id);

        return new PainelCurso(
            curso.Id, curso.Titulo, matriculas.Count, alunos.Count(a => a.Concluido),
            alunos.Count == 0 ? 0 : Math.Round(alunos.Average(a => a.Progresso), 1),
            certificados, semResposta, questionarios, alunos);
    }
}
