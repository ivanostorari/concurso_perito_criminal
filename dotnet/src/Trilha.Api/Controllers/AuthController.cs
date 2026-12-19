// =====================================================================================================
// AuthController.cs — Cadastro, login e senhas   (prefixo /api/v1/auth)
// -----------------------------------------------------------------------------------------------------
// | Método | Caminho              | Login? | O que faz                                              |
// |--------|----------------------|--------|--------------------------------------------------------|
// | POST   | registrar            | não    | Cria a conta e devolve o token                         |
// | POST   | login                | não    | Entra e devolve o token                                |
// | GET    | me                   | sim    | Dados do usuário logado                                |
// | POST   | esqueci-senha        | não    | Envia o link (resposta igual exista ou não a conta)    |
// | POST   | redefinir-senha      | não    | Troca a senha com o token do e-mail                    |
// | POST   | alterar-senha        | sim    | Troca a senha logado; devolve token novo               |
// | GET    | dev/caixa-de-saida   | não    | Só em desenvolvimento: e-mails que seriam enviados     |
// | GET    | privacidade          | não    | Aviso de privacidade (LGPD)                            |
// | GET    | meus-dados           | sim    | Cópia de todos os dados do usuário                     |
// | DELETE | minha-conta          | sim    | Exclui a conta e os dados pessoais (pede a senha)      |
//
// Login, cadastro e "esqueci minha senha" têm limite de tentativas (Infra/Protecao.cs): passou, 429.
//
// O controller é fino: recebe, valida o formato (DataAnnotations em Dtos.cs) e chama o serviço.
// =====================================================================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Trilha.Api.Infra;
using Trilha.Api.Services;
using Trilha.Domain;

namespace Trilha.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[Tags("Autenticação")]
public sealed class AuthController(
    ContaService contas, TokenService tokens, UsuarioAtual atual, SenhaService senhas, IOptions<TrilhaOptions> opcoes,
    LimiteTentativas limite, PrivacidadeService privacidade) : ControllerBase
{
    private string Ip => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";

    [HttpPost("registrar")]
    public async Task<ActionResult<TokenSaida>> Registrar(RegistroEntrada dados)
    {
        limite.Limitar($"cadastro:{Ip}", opcoes.Value.LimiteCadastrosPorIp, opcoes.Value.LimiteJanelaSegundos);
        return StatusCode(StatusCodes.Status201Created, await contas.RegistrarAsync(dados));
    }

    [HttpPost("login")]
    public async Task<TokenSaida> Login(LoginEntrada dados)
    {
        // Só as senhas erradas contam; um login correto zera o contador daquele IP + e-mail.
        // Com o limite estourado a resposta é 429 antes mesmo de conferir a senha.
        var chave = $"login:{Ip}:{ContaService.NormalizarEmail(dados.Email)}";
        limite.Limitar(chave, opcoes.Value.LimiteLoginFalhas, opcoes.Value.LimiteJanelaSegundos, contar: false);
        try
        {
            var sessao = await contas.AutenticarAsync(dados.Email, dados.Senha);
            limite.Liberar(chave);
            return sessao;
        }
        catch (NaoAutenticadoException)
        {
            limite.Registrar(chave);
            throw;
        }
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<UsuarioSaida> Me() => UsuarioSaida.De(await atual.ObterAsync());

    /// <summary>Envia o link de redefinição. A resposta é a mesma exista ou não a conta.</summary>
    [HttpPost("esqueci-senha")]
    public async Task<IActionResult> EsqueciSenha(EsqueciSenhaEntrada dados)
    {
        limite.Limitar($"esqueci:{Ip}", opcoes.Value.LimiteEsqueciPorIp, opcoes.Value.LimiteJanelaSegundos);
        return StatusCode(StatusCodes.Status202Accepted, new MensagemSaida(await senhas.SolicitarAsync(dados.Email)));
    }

    /// <summary>Troca a senha usando o token recebido por e-mail (uso único, 30 min).</summary>
    [HttpPost("redefinir-senha")]
    public async Task<MensagemSaida> RedefinirSenha(RedefinirSenhaEntrada dados)
    {
        await senhas.RedefinirAsync(dados.Token, dados.NovaSenha);
        return new MensagemSaida("Senha alterada. Entre com a nova senha.");
    }

    /// <summary>Troca a senha de quem está logado e devolve um token novo (os antigos deixam de valer).</summary>
    [Authorize]
    [HttpPost("alterar-senha")]
    public async Task<TokenSaida> AlterarSenha(AlterarSenhaEntrada dados) =>
        tokens.Emitir(await senhas.AlterarAsync(await atual.ObterAsync(), dados.SenhaAtual, dados.NovaSenha));

    /// <summary>Só para desenvolvimento (Trilha:ExporCaixaDeSaida = true e sem SMTP). Senão, 404.</summary>
    /// <summary>Aviso de privacidade (LGPD): quais dados, para quê, base legal, compartilhamento, prazo e direitos.</summary>
    [HttpGet("privacidade")]
    public object Privacidade() => privacidade.Aviso();

    /// <summary>Cópia de tudo o que a plataforma guarda sobre você (LGPD, art. 18, II e V). Sem senha nem tokens.</summary>
    [Authorize]
    [HttpGet("meus-dados")]
    public async Task<object> MeusDados() => await privacidade.ExportarAsync(await atual.ObterAsync());

    /// <summary>Exclui a conta e os dados pessoais ligados a ela (LGPD, art. 18, VI). Não dá para desfazer.</summary>
    [Authorize]
    [HttpDelete("minha-conta")]
    public async Task<IActionResult> ExcluirMinhaConta(ExcluirContaEntrada dados)
    {
        await privacidade.ExcluirContaAsync(await atual.ObterAsync(), dados.Senha);
        return NoContent();
    }

    [HttpGet("dev/caixa-de-saida")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public IActionResult CaixaDeSaida()
    {
        var op = opcoes.Value;
        if (!op.ExporCaixaDeSaida || !string.IsNullOrWhiteSpace(op.SmtpHost)) return NotFound();
        return Ok(EmailService.CaixaDeSaida.Reverse());
    }
}
