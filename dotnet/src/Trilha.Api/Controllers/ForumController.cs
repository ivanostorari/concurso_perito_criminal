// =====================================================================================================
// ForumController.cs — Fórum de dúvidas por curso   (prefixo /api/v1, exige login)
// -----------------------------------------------------------------------------------------------------
// | Método | Caminho                    | Quem                       | O que faz                          |
// |--------|----------------------------|----------------------------|------------------------------------|
// | GET    | cursos/{id}/topicos        | gestor/matriculado         | Lista (?aula_id= &abertos=true)    |
// | POST   | cursos/{id}/topicos        | gestor/matriculado         | Abre um tópico                     |
// | GET    | topicos/{id}               | gestor/matriculado         | Tópico com as respostas            |
// | POST   | topicos/{id}/respostas     | gestor/matriculado         | Responde                           |
// | POST   | respostas/{id}/solucao     | autor do tópico ou gestor  | Marca a resposta como solução      |
// =====================================================================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Trilha.Api.Infra;
using Trilha.Api.Services;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Controllers;

/// <summary>Fórum de dúvidas por curso (opcionalmente vinculado a uma aula).</summary>
[ApiController]
[Authorize]
[Route("api/v1")]
[Tags("Fórum")]
public sealed class ForumController(TrilhaDbContext db, AcessoService acesso, UsuarioAtual atual) : ControllerBase
{
    /// <summary>Tópico com autor e respostas (e o autor de cada resposta). 404 se não existir.</summary>
    private async Task<Topico> ObterTopicoAsync(int id) =>
        await db.Topicos
            .Include(t => t.Autor)
            .Include(t => t.Respostas).ThenInclude(r => r.Autor)
            .FirstOrDefaultAsync(t => t.Id == id)
        ?? throw new NaoEncontradoException("Tópico não encontrado");

    /// <summary>Carrega o tópico e garante que o usuário logado pode ver o curso dele.</summary>
    private async Task<(Topico Topico, Usuario Usuario)> TopicoComAcessoAsync(int topicoId)
    {
        var topico = await ObterTopicoAsync(topicoId);
        var usuario = await atual.ObterAsync();
        await acesso.GarantirAcessoConteudoAsync(usuario, await acesso.ObterCursoAsync(topico.CursoId));
        return (topico, usuario);
    }

    [HttpGet("cursos/{cursoId:int}/topicos")]
    public async Task<List<TopicoResumo>> Listar(int cursoId, [FromQuery(Name = "aula_id")] int? aulaId, bool abertos = false)
    {
        var curso = await acesso.ObterCursoAsync(cursoId);
        await acesso.GarantirAcessoConteudoAsync(await atual.ObterAsync(), curso);

        var consulta = db.Topicos.Where(t => t.CursoId == curso.Id);
        if (aulaId is not null) consulta = consulta.Where(t => t.AulaId == aulaId);
        if (abertos) consulta = consulta.Where(t => !t.Resolvido);

        return await consulta
            .OrderByDescending(t => t.CriadoEm)
            .Select(t => new TopicoResumo(
                t.Id, t.CursoId, t.AulaId, t.Titulo,
                new UsuarioSaida(t.Autor!.Id, t.Autor.Nome, t.Autor.Email, t.Autor.Papel),
                t.Resolvido, t.CriadoEm, t.Respostas.Count))
            .ToListAsync();
    }

    [HttpPost("cursos/{cursoId:int}/topicos")]
    public async Task<ActionResult<TopicoDetalhe>> Criar(int cursoId, TopicoEntrada dados)
    {
        var curso = await acesso.ObterCursoAsync(cursoId);
        var usuario = await atual.ObterAsync();
        await acesso.GarantirAcessoConteudoAsync(usuario, curso);
        AcessoService.GarantirAulaDoCurso(curso, dados.AulaId);

        var topico = new Topico { CursoId = curso.Id, AulaId = dados.AulaId, AutorId = usuario.Id, Titulo = dados.Titulo, Conteudo = dados.Conteudo };
        db.Topicos.Add(topico);
        await db.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, TopicoDetalhe.De(await ObterTopicoAsync(topico.Id)));
    }

    [HttpGet("topicos/{topicoId:int}")]
    public async Task<TopicoDetalhe> Detalhar(int topicoId)
    {
        var (topico, _) = await TopicoComAcessoAsync(topicoId);
        return TopicoDetalhe.De(topico);
    }

    [HttpPost("topicos/{topicoId:int}/respostas")]
    public async Task<ActionResult<RespostaSaida>> Responder(int topicoId, RespostaEntrada dados)
    {
        var (topico, usuario) = await TopicoComAcessoAsync(topicoId);

        var resposta = new Resposta { TopicoId = topico.Id, AutorId = usuario.Id, Autor = usuario, Conteudo = dados.Conteudo };
        db.Respostas.Add(resposta);
        await db.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, RespostaSaida.De(resposta));
    }

    /// <summary>Só o autor do tópico ou o professor do curso marcam a solução. Marcar outra resposta troca a solução.</summary>
    [HttpPost("respostas/{respostaId:int}/solucao")]
    public async Task<TopicoDetalhe> MarcarSolucao(int respostaId)
    {
        var resposta = await db.Respostas.FindAsync(respostaId) ?? throw new NaoEncontradoException("Resposta não encontrada");
        var topico = await ObterTopicoAsync(resposta.TopicoId);
        var curso = await acesso.ObterCursoAsync(topico.CursoId);
        var usuario = await atual.ObterAsync();
        if (topico.AutorId != usuario.Id && !AcessoService.EhGestor(usuario, curso))
            throw new AcessoNegadoException("Só o autor do tópico ou o professor podem marcar a solução");

        foreach (var r in topico.Respostas) r.EhSolucao = r.Id == resposta.Id; // só uma solução por tópico
        topico.Resolvido = true;
        await db.SaveChangesAsync();
        return TopicoDetalhe.De(topico);
    }
}
