// =====================================================================================================
// CertificadoService.cs — Emissão e verificação de certificados (RN-05)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   EmitirAsync    → confere 100% das aulas + nota mínima nas avaliações obrigatórias e grava o certificado
//                    com código único TRL-XXXX-XXXX. Nome, título e carga horária são COPIADOS na emissão.
//                    Idempotente: se já existe, devolve o mesmo.
//   VerificarAsync → busca pública pelo código (aceita minúsculas e espaços).
// Espelho de python/app/services/certificados.py.
// =====================================================================================================
using Microsoft.EntityFrameworkCore;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Services;

/// <summary>Emissão e verificação pública de certificados.</summary>
public sealed class CertificadoService(
    TrilhaDbContext db, AcessoService acesso, AprendizagemService aprendizagem, AvaliacaoService avaliacao)
{
    public async Task<List<Regras.SituacaoQuestionario>> SituacaoAvaliacoesAsync(int alunoId, int cursoId)
    {
        var obrigatorios = await db.Questionarios
            .Where(q => q.CursoId == cursoId && q.ObrigatorioParaCertificado)
            .ToListAsync();

        var lista = new List<Regras.SituacaoQuestionario>();
        foreach (var q in obrigatorios)
            lista.Add(new(q.Titulo, q.NotaMinima, await avaliacao.MelhorNotaAsync(q.Id, alunoId)));
        return lista;
    }

    /// <summary>Idempotente: se o certificado já existe, devolve o mesmo (mesmo código).</summary>
    public async Task<Certificado> EmitirAsync(Usuario aluno, Curso curso)
    {
        var matricula = await acesso.GarantirMatriculaAsync(aluno, curso.Id);
        var existente = await db.Certificados.FirstOrDefaultAsync(c => c.MatriculaId == matricula.Id);
        if (existente is not null) return existente;

        var (_, _, progresso) = await aprendizagem.ProgressoAsync(matricula);
        var obrigatorios = await SituacaoAvaliacoesAsync(aluno.Id, curso.Id);
        var pendencias = Regras.PendenciasCertificado(progresso, obrigatorios);
        if (pendencias.Count > 0)
            throw new RegraVioladaException("Certificado indisponível: " + string.Join("; ", pendencias));

        string codigo;
        do codigo = Regras.GerarCodigoCertificado();
        while (await db.Certificados.AnyAsync(c => c.Codigo == codigo));

        var cert = new Certificado
        {
            MatriculaId = matricula.Id,
            Codigo = codigo,
            NomeAluno = aluno.Nome,
            TituloCurso = curso.Titulo,
            CargaHoraria = curso.CargaHoraria,
            NotaFinal = Regras.NotaFinal(obrigatorios),
        };
        db.Certificados.Add(cert);
        await db.SaveChangesAsync();
        return cert;
    }

    public async Task<Certificado> VerificarAsync(string codigo)
    {
        var normalizado = codigo.Trim().ToUpperInvariant();
        return await db.Certificados.FirstOrDefaultAsync(c => c.Codigo == normalizado)
               ?? throw new NaoEncontradoException("Certificado não encontrado");
    }
}
