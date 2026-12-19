// =====================================================================================================
// MateriaisController.cs — Materiais em PDF   (prefixo /api/v1, exige login)
// -----------------------------------------------------------------------------------------------------
// | Método | Caminho                    | Quem                | O que faz                                        |
// |--------|----------------------------|---------------------|--------------------------------------------------|
// | POST   | cursos/{id}/materiais      | gestor              | Envia PDF (multipart: arquivo, titulo, aula_id)  |
// | GET    | cursos/{id}/materiais      | gestor/matriculado  | Lista (?aula_id=)                                |
// | GET    | materiais/{id}/download    | gestor/matriculado  | Baixa o PDF com o nome original                  |
// =====================================================================================================
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Trilha.Api.Infra;
using Trilha.Api.Services;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
[Tags("Materiais (PDF)")]
public sealed class MateriaisController(
    TrilhaDbContext db, AcessoService acesso, MaterialService materiais, UsuarioAtual atual) : ControllerBase
{
    /// <summary>Upload de PDF (multipart/form-data: arquivo, titulo, aula_id opcional).</summary>
    [Authorize(Roles = "Professor,Admin")]
    [HttpPost("cursos/{cursoId:int}/materiais")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<ActionResult<MaterialSaida>> Enviar(
        int cursoId,
        [Required] IFormFile arquivo,
        [FromForm, Required, StringLength(160, MinimumLength = 2)] string titulo,
        [FromForm(Name = "aula_id")] int? aulaId,
        CancellationToken ct)
    {
        var curso = await acesso.ObterCursoAsync(cursoId);
        var material = await materiais.EnviarAsync(await atual.ObterAsync(), curso, arquivo, titulo, aulaId, ct);
        return StatusCode(StatusCodes.Status201Created, MaterialSaida.De(material));
    }

    [HttpGet("cursos/{cursoId:int}/materiais")]
    public async Task<List<MaterialSaida>> Listar(int cursoId, [FromQuery(Name = "aula_id")] int? aulaId)
    {
        var curso = await acesso.ObterCursoAsync(cursoId);
        await acesso.GarantirAcessoConteudoAsync(await atual.ObterAsync(), curso);
        var consulta = db.Materiais.Where(m => m.CursoId == curso.Id);
        if (aulaId is not null) consulta = consulta.Where(m => m.AulaId == aulaId);
        var lista = await consulta.OrderBy(m => m.EnviadoEm).ToListAsync();
        return lista.Select(MaterialSaida.De).ToList();
    }

    [HttpGet("materiais/{materialId:int}/download")]
    public async Task<IActionResult> Baixar(int materialId)
    {
        var material = await db.Materiais.FindAsync(materialId) ?? throw new NaoEncontradoException("Material não encontrado");
        var curso = await acesso.ObterCursoAsync(material.CursoId);
        await acesso.GarantirAcessoConteudoAsync(await atual.ObterAsync(), curso);
        return PhysicalFile(materiais.CaminhoFisico(material), "application/pdf", material.NomeOriginal);
    }
}
