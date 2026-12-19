// =====================================================================================================
// CertificadosController.cs — Certificados e painel do professor   (prefixo /api/v1)
// -----------------------------------------------------------------------------------------------------
// | Método | Caminho                         | Quem             | O que faz                                 |
// |--------|---------------------------------|------------------|-------------------------------------------|
// | POST   | cursos/{id}/certificado         | matriculado      | Emite (ou devolve o já emitido)           |
// | GET    | certificados/{codigo}           | PÚBLICO          | Confere a autenticidade pelo código       |
// | GET    | professor/cursos                | professor/admin  | Cursos do professor (admin vê todos)      |
// | GET    | professor/cursos/{id}/painel    | gestor           | Indicadores da turma                      |
// =====================================================================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Trilha.Api.Infra;
using Trilha.Api.Services;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class CertificadosController(
    TrilhaDbContext db, AcessoService acesso, CertificadoService certificados, PainelService painel, UsuarioAtual atual) : ControllerBase
{
    [Authorize]
    [HttpPost("cursos/{cursoId:int}/certificado")]
    [Tags("Certificados")]
    public async Task<ActionResult<CertificadoSaida>> Emitir(int cursoId)
    {
        var cert = await certificados.EmitirAsync(await atual.ObterAsync(), await acesso.ObterCursoAsync(cursoId));
        return StatusCode(StatusCodes.Status201Created, CertificadoSaida.De(cert));
    }

    /// <summary>Rota PÚBLICA: qualquer pessoa (ex.: um recrutador) confere a autenticidade pelo código.</summary>
    [AllowAnonymous]
    [HttpGet("certificados/{codigo}")]
    [Tags("Certificados")]
    public async Task<CertificadoSaida> Verificar(string codigo) =>
        CertificadoSaida.De(await certificados.VerificarAsync(codigo));

    [Authorize(Roles = "Professor,Admin")]
    [HttpGet("professor/cursos")]
    [Tags("Painel do professor")]
    public async Task<List<CursoResumo>> MeusCursos()
    {
        var professor = await atual.ObterAsync();
        var consulta = db.Cursos.AsQueryable();
        if (professor.Papel != Papel.Admin) consulta = consulta.Where(c => c.ProfessorId == professor.Id);
        var lista = await consulta.OrderByDescending(c => c.CriadoEm).ToListAsync();
        return lista.Select(CursoResumo.De).ToList();
    }

    [Authorize(Roles = "Professor,Admin")]
    [HttpGet("professor/cursos/{cursoId:int}/painel")]
    [Tags("Painel do professor")]
    public async Task<PainelCurso> Painel(int cursoId)
    {
        var curso = await acesso.ObterCursoAsync(cursoId);
        AcessoService.GarantirGestor(await atual.ObterAsync(), curso);
        return await painel.MontarAsync(curso);
    }
}
