// =====================================================================================================
// EstudoController.cs — Cronômetro Pomodoro por aula (RN-07)   (prefixo /api/v1, exige login)
// -----------------------------------------------------------------------------------------------------
// | Método | Caminho                      | O que faz                                                 |
// |--------|------------------------------|-----------------------------------------------------------|
// | GET    | aulas/{id}/estudo            | Minutos já estudados, quanto falta e o ciclo em andamento |
// | POST   | aulas/{id}/pomodoro          | Inicia (ou retoma) um ciclo de foco de 25 min             |
// | POST   | pomodoro/{sessao}/finalizar  | Encerra o ciclo e credita os minutos reais                |
// A lógica fica em Services/EstudoService.cs.
// =====================================================================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Trilha.Api.Infra;
using Trilha.Api.Services;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Controllers;

/// <summary>Cronômetro Pomodoro por aula (RN-07).</summary>
[ApiController]
[Authorize]
[Route("api/v1")]
[Tags("Pomodoro e tempo de estudo")]
public sealed class EstudoController(TrilhaDbContext db, EstudoService estudo, UsuarioAtual atual) : ControllerBase
{
    private async Task<Aula> ObterAulaAsync(int aulaId) =>
        await db.Aulas.Include(a => a.Modulo).FirstOrDefaultAsync(a => a.Id == aulaId)
        ?? throw new NaoEncontradoException("Aula não encontrada");

    /// <summary>Minutos de foco já registrados nesta aula, quanto falta para o mínimo e o ciclo em andamento.</summary>
    [HttpGet("aulas/{aulaId:int}/estudo")]
    public async Task<EstadoEstudo> Consultar(int aulaId) =>
        await estudo.ConsultarAsync(await atual.ObterAsync(), await ObterAulaAsync(aulaId));

    /// <summary>Inicia (ou retoma) um ciclo de foco de 25 min nesta aula.</summary>
    [HttpPost("aulas/{aulaId:int}/pomodoro")]
    public async Task<EstadoEstudo> Iniciar(int aulaId) =>
        await estudo.IniciarAsync(await atual.ObterAsync(), await ObterAulaAsync(aulaId));

    /// <summary>Encerra o ciclo (no fim dos 25 min ou antes) e credita os minutos reais de foco.</summary>
    [HttpPost("pomodoro/{sessaoId:int}/finalizar")]
    public async Task<EstadoEstudo> Finalizar(int sessaoId) =>
        await estudo.FinalizarAsync(await atual.ObterAsync(), sessaoId);
}
