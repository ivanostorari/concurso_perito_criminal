// =====================================================================================================
// CursosController.cs — Catálogo, gestão de cursos/módulos/aulas e matrículas   (prefixo /api/v1)
// -----------------------------------------------------------------------------------------------------
// | Método | Caminho                    | Quem                | O que faz                                      |
// |--------|----------------------------|---------------------|------------------------------------------------|
// | GET    | cursos                     | público             | Catálogo de publicados (?busca= &categoria=)   |
// | GET    | cursos/{id}                | público*            | Detalhe com módulos e aulas (*rascunho: gestor)|
// | POST   | cursos                     | professor/admin     | Cria curso (nasce em Rascunho)                 |
// | PUT    | cursos/{id}                | gestor              | Edita dados do curso                           |
// | POST   | cursos/{id}/publicar       | gestor              | Publica (exige ao menos uma aula)              |
// | POST   | cursos/{id}/arquivar       | gestor              | Tira do catálogo; matriculados continuam       |
// | POST   | cursos/{id}/modulos        | gestor              | Cria módulo                                    |
// | POST   | modulos/{id}/aulas         | gestor              | Cria aula no módulo                            |
// | GET    | aulas/{id}                 | gestor/matriculado  | Conteúdo da aula                               |
// | POST   | aulas/{id}/concluir        | matriculado         | Conclui a aula (exige 20 min de Pomodoro)      |
// | POST   | cursos/{id}/matricula      | logado              | Matricula no curso                             |
// | GET    | me/matriculas              | logado              | "Meus estudos"                                 |
// Espelho de python/app/routers/cursos.py.
// =====================================================================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Trilha.Api.Infra;
using Trilha.Api.Services;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Controllers;

/// <summary>Catálogo, gestão de cursos, módulos, aulas e matrículas.</summary>
[ApiController]
[Route("api/v1")]
[Tags("Cursos e aulas")]
public sealed class CursosController(
    TrilhaDbContext db, AcessoService acesso, AprendizagemService aprendizagem, UsuarioAtual atual) : ControllerBase
{
    [HttpGet("cursos")]
    public async Task<List<CursoResumo>> Catalogo(string? busca, string? categoria)
    {
        var consulta = db.Cursos.Where(c => c.Status == StatusCurso.Publicado);
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = $"%{busca}%";
            consulta = consulta.Where(c => EF.Functions.Like(c.Titulo, termo) || EF.Functions.Like(c.Descricao, termo));
        }
        if (!string.IsNullOrWhiteSpace(categoria))
            consulta = consulta.Where(c => c.Categoria == categoria);

        var cursos = await consulta.OrderBy(c => c.Titulo).ToListAsync();
        return cursos.Select(CursoResumo.De).ToList();
    }

    [HttpGet("cursos/{cursoId:int}")]
    public async Task<CursoDetalhe> Detalhar(int cursoId)
    {
        var curso = await acesso.ObterCursoAsync(cursoId);
        AcessoService.GarantirVisivel(await atual.ObterOuNuloAsync(), curso);
        return CursoDetalhe.De(curso);
    }

    [Authorize(Roles = "Professor,Admin")]
    [HttpPost("cursos")]
    public async Task<ActionResult<CursoDetalhe>> Criar(CursoEntrada dados)
    {
        var professor = await atual.ObterAsync();
        var curso = new Curso
        {
            Titulo = dados.Titulo, Descricao = dados.Descricao, Categoria = dados.Categoria,
            CargaHoraria = dados.CargaHoraria, ProfessorId = professor.Id,
        };
        db.Cursos.Add(curso);
        await db.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, CursoDetalhe.De(curso));
    }

    [Authorize(Roles = "Professor,Admin")]
    [HttpPut("cursos/{cursoId:int}")]
    public async Task<CursoDetalhe> Atualizar(int cursoId, CursoEntrada dados)
    {
        var curso = await acesso.ObterCursoAsync(cursoId);
        AcessoService.GarantirGestor(await atual.ObterAsync(), curso);
        curso.Titulo = dados.Titulo;
        curso.Descricao = dados.Descricao;
        curso.Categoria = dados.Categoria;
        curso.CargaHoraria = dados.CargaHoraria;
        await db.SaveChangesAsync();
        return CursoDetalhe.De(curso);
    }

    [Authorize(Roles = "Professor,Admin")]
    [HttpPost("cursos/{cursoId:int}/publicar")]
    public async Task<CursoDetalhe> Publicar(int cursoId)
    {
        var curso = await acesso.ObterCursoAsync(cursoId);
        AcessoService.GarantirGestor(await atual.ObterAsync(), curso);
        if (!curso.Aulas.Any())
            throw new RegraVioladaException("Um curso precisa de ao menos uma aula para ser publicado");
        curso.Status = StatusCurso.Publicado;
        await db.SaveChangesAsync();
        return CursoDetalhe.De(curso);
    }

    /// <summary>Tira o curso do catálogo e bloqueia novas matrículas; quem já está matriculado continua.</summary>
    [Authorize(Roles = "Professor,Admin")]
    [HttpPost("cursos/{cursoId:int}/arquivar")]
    public async Task<CursoDetalhe> Arquivar(int cursoId)
    {
        var curso = await acesso.ObterCursoAsync(cursoId);
        AcessoService.GarantirGestor(await atual.ObterAsync(), curso);
        curso.Status = StatusCurso.Arquivado;
        await db.SaveChangesAsync();
        return CursoDetalhe.De(curso);
    }

    [Authorize(Roles = "Professor,Admin")]
    [HttpPost("cursos/{cursoId:int}/modulos")]
    public async Task<ActionResult<ModuloSaida>> CriarModulo(int cursoId, ModuloEntrada dados)
    {
        var curso = await acesso.ObterCursoAsync(cursoId);
        AcessoService.GarantirGestor(await atual.ObterAsync(), curso);
        var modulo = new Modulo { CursoId = curso.Id, Titulo = dados.Titulo, Ordem = dados.Ordem };
        db.Modulos.Add(modulo);
        await db.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, ModuloSaida.De(modulo));
    }

    [Authorize(Roles = "Professor,Admin")]
    [HttpPost("modulos/{moduloId:int}/aulas")]
    public async Task<ActionResult<AulaDetalhe>> CriarAula(int moduloId, AulaEntrada dados)
    {
        var modulo = await db.Modulos.Include(m => m.Curso).FirstOrDefaultAsync(m => m.Id == moduloId)
                     ?? throw new NaoEncontradoException("Módulo não encontrado");
        AcessoService.GarantirGestor(await atual.ObterAsync(), modulo.Curso!);
        var aula = new Aula
        {
            ModuloId = modulo.Id, Titulo = dados.Titulo, Tipo = dados.Tipo, VideoUrl = dados.VideoUrl,
            Conteudo = dados.Conteudo, DuracaoMinutos = dados.DuracaoMinutos, Ordem = dados.Ordem,
        };
        db.Aulas.Add(aula);
        await db.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, AulaDetalhe.De(aula));
    }

    private async Task<Aula> ObterAulaAsync(int aulaId) =>
        await db.Aulas.Include(a => a.Modulo).ThenInclude(m => m!.Curso).FirstOrDefaultAsync(a => a.Id == aulaId)
        ?? throw new NaoEncontradoException("Aula não encontrada");

    [Authorize]
    [HttpGet("aulas/{aulaId:int}")]
    public async Task<AulaDetalhe> Assistir(int aulaId)
    {
        var aula = await ObterAulaAsync(aulaId);
        await acesso.GarantirAcessoConteudoAsync(await atual.ObterAsync(), aula.Modulo!.Curso!);
        return AulaDetalhe.De(aula);
    }

    [Authorize]
    [HttpPost("aulas/{aulaId:int}/concluir")]
    public async Task<MatriculaSaida> Concluir(int aulaId) =>
        await aprendizagem.ConcluirAulaAsync(await atual.ObterAsync(), await ObterAulaAsync(aulaId));

    [Authorize]
    [HttpPost("cursos/{cursoId:int}/matricula")]
    public async Task<ActionResult<MatriculaSaida>> Matricular(int cursoId)
    {
        var saida = await aprendizagem.MatricularAsync(await atual.ObterAsync(), await acesso.ObterCursoAsync(cursoId));
        return StatusCode(StatusCodes.Status201Created, saida);
    }

    [Authorize]
    [HttpGet("me/matriculas")]
    public async Task<List<MatriculaSaida>> MinhasMatriculas() =>
        await aprendizagem.MinhasMatriculasAsync(await atual.ObterAsync());
}
