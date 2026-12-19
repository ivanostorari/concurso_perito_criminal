// =====================================================================================================
// QuestionariosController.cs — Quizzes e simulados   (prefixo /api/v1, exige login)
// -----------------------------------------------------------------------------------------------------
// | Método | Caminho                          | Quem                | O que faz                                      |
// |--------|----------------------------------|---------------------|------------------------------------------------|
// | POST   | cursos/{id}/questionarios        | gestor              | Cria questionário com as questões              |
// | GET    | cursos/{id}/questionarios        | gestor/matriculado  | Lista os do curso                              |
// | POST   | questionarios/{id}/tentativas    | matriculado         | Inicia/retoma tentativa (questões sem gabarito)|
// | GET    | questionarios/{id}/tentativas    | matriculado         | Histórico das minhas tentativas                |
// | POST   | tentativas/{id}/enviar           | dono da tentativa   | Envia respostas e recebe a correção            |
// =====================================================================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Trilha.Api.Infra;
using Trilha.Api.Services;
using Trilha.Infrastructure;

namespace Trilha.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
[Tags("Quizzes e simulados")]
public sealed class QuestionariosController(
    TrilhaDbContext db, AcessoService acesso, AvaliacaoService avaliacao, UsuarioAtual atual) : ControllerBase
{
    [Authorize(Roles = "Professor,Admin")]
    [HttpPost("cursos/{cursoId:int}/questionarios")]
    public async Task<ActionResult<QuestionarioResumo>> Criar(int cursoId, QuestionarioEntrada dados)
    {
        var q = await avaliacao.CriarAsync(await atual.ObterAsync(), await acesso.ObterCursoAsync(cursoId), dados);
        return StatusCode(StatusCodes.Status201Created, QuestionarioResumo.De(q));
    }

    [HttpGet("cursos/{cursoId:int}/questionarios")]
    public async Task<List<QuestionarioResumo>> Listar(int cursoId)
    {
        var curso = await acesso.ObterCursoAsync(cursoId);
        await acesso.GarantirAcessoConteudoAsync(await atual.ObterAsync(), curso);
        var lista = await db.Questionarios.Where(q => q.CursoId == curso.Id).ToListAsync();
        return lista.Select(QuestionarioResumo.De).ToList();
    }

    [HttpPost("questionarios/{questionarioId:int}/tentativas")]
    public async Task<TentativaIniciada> Iniciar(int questionarioId) =>
        await avaliacao.IniciarAsync(await atual.ObterAsync(), await avaliacao.ObterAsync(questionarioId));

    [HttpGet("questionarios/{questionarioId:int}/tentativas")]
    public async Task<List<TentativaSaida>> Minhas(int questionarioId)
    {
        await avaliacao.ObterAsync(questionarioId); // 404 se não existir
        var lista = await avaliacao.MinhasAsync(await atual.ObterAsync(), questionarioId);
        return lista.Select(TentativaSaida.De).ToList();
    }

    [HttpPost("tentativas/{tentativaId:int}/enviar")]
    public async Task<ResultadoTentativa> Enviar(int tentativaId, EnvioRespostas dados) =>
        await avaliacao.EnviarAsync(await atual.ObterAsync(), tentativaId, dados.Respostas);
}
