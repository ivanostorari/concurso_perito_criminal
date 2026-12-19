// =====================================================================================================
// MaterialService.cs — Upload e download de PDFs (RN-06)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   EnviarAsync   → confere extensão, tamanho e assinatura %PDF- ANTES de gravar; grava com nome interno
//                   aleatório (GUID). O nome enviado fica só como metadado: evita path traversal e colisões.
//   CaminhoFisico → caminho do PDF no disco para o download (404 se o arquivo sumiu).
// QUANDO MEXER AQUI: para guardar em nuvem (S3, Azure Blob), troque a gravação e o CaminhoFisico.
// =====================================================================================================
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trilha.Api.Infra;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Services;

/// <summary>
/// Upload/download de PDFs. O arquivo é gravado com nome interno aleatório (GUID); o nome enviado
/// fica só como metadado — evita path traversal e colisão de nomes.
/// </summary>
public sealed class MaterialService(TrilhaDbContext db, IOptions<TrilhaOptions> opcoes)
{
    private readonly TrilhaOptions _op = opcoes.Value;

    private string Pasta()
    {
        Directory.CreateDirectory(_op.PastaMateriais);
        return _op.PastaMateriais;
    }

    public async Task<Material> EnviarAsync(Usuario professor, Curso curso, IFormFile arquivo, string titulo, int? aulaId, CancellationToken ct)
    {
        AcessoService.GarantirGestor(professor, curso);
        AcessoService.GarantirAulaDoCurso(curso, aulaId);

        var limite = _op.TamanhoMaximoPdfMb * 1024L * 1024L;

        // Lê só o cabeçalho para checar a assinatura antes de gravar
        var cabecalho = new byte[8];
        int lidos;
        await using (var leitura = arquivo.OpenReadStream())
            lidos = await leitura.ReadAtLeastAsync(cabecalho, cabecalho.Length, throwOnEndOfStream: false, ct);

        var erro = Regras.ValidarPdf(arquivo.FileName, cabecalho.AsSpan(0, lidos), arquivo.Length, limite);
        if (erro is not null) throw new RegraVioladaException(erro);

        var nomeInterno = $"{Guid.NewGuid():N}.pdf";
        var destino = Path.Combine(Pasta(), nomeInterno);
        await using (var saida = File.Create(destino))
            await arquivo.CopyToAsync(saida, ct);

        var material = new Material
        {
            CursoId = curso.Id,
            AulaId = aulaId,
            Titulo = titulo,
            NomeOriginal = Path.GetFileName(arquivo.FileName),
            CaminhoArquivo = nomeInterno,
            TamanhoBytes = arquivo.Length,
        };
        db.Materiais.Add(material);
        await db.SaveChangesAsync(ct);
        return material;
    }

    public string CaminhoFisico(Material m)
    {
        var caminho = Path.Combine(Pasta(), m.CaminhoArquivo);
        return File.Exists(caminho) ? Path.GetFullPath(caminho) : throw new NaoEncontradoException("Arquivo não encontrado no armazenamento");
    }
}
