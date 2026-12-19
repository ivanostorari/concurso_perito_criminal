// =====================================================================================================
// Autenticacao.cs — Emissão de token JWT e usuário da requisição atual
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   TokenService → emite o JWT com as claims sub (id), papel e ver (versão da senha).
//                  A validação (assinatura, expiração e "ver") está configurada no Program.cs.
//   UsuarioAtual → carrega do banco o usuário dono do token, uma vez por requisição (cache).
// QUANDO MEXER AQUI: claim nova no token → adicione em Emitir e leia com User.FindFirstValue(...).
// =====================================================================================================
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Infra;

public sealed class TokenService(IOptions<TrilhaOptions> opcoes)
{
    // Nomes curtos de claim ("sub", "papel"). O Program.cs desliga o mapeamento automático
    // de claims do ASP.NET, então lemos exatamente estes nomes.
    public const string ClaimId = "sub";
    public const string ClaimPapel = "papel";
    public const string ClaimVersao = "ver";

    private readonly TrilhaOptions _op = opcoes.Value;

    public static SymmetricSecurityKey Chave(string segredo) => new(Encoding.UTF8.GetBytes(segredo));

    public TokenSaida Emitir(Usuario usuario)
    {
        var expira = DateTime.UtcNow.AddMinutes(_op.JwtExpiracaoMinutos);
        var descritor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(ClaimId, usuario.Id.ToString()),
                new Claim(ClaimPapel, usuario.Papel.ToString()),
                new Claim(ClaimVersao, usuario.VersaoToken.ToString()),
            }),
            Issuer = _op.JwtEmissor,
            Audience = _op.JwtEmissor,
            Expires = expira,
            SigningCredentials = new SigningCredentials(Chave(_op.JwtSecret), SecurityAlgorithms.HmacSha256),
        };
        var token = new JsonWebTokenHandler().CreateToken(descritor);
        return new TokenSaida(token, "bearer", expira, UsuarioSaida.De(usuario));
    }
}

/// <summary>Carrega o usuário do token da requisição atual (scoped: uma consulta por requisição).</summary>
public sealed class UsuarioAtual(IHttpContextAccessor http, TrilhaDbContext db)
{
    private Usuario? _cache;

    public int? Id =>
        int.TryParse(http.HttpContext?.User.FindFirstValue(TokenService.ClaimId), out var id) ? id : null;

    /// <summary>Usuário logado ou null (rotas públicas).</summary>
    public async Task<Usuario?> ObterOuNuloAsync()
    {
        if (_cache is null && Id is { } id)
            _cache = await db.Usuarios.FindAsync(id);
        return _cache;
    }

    /// <summary>Usuário logado; use em rotas com [Authorize].</summary>
    public async Task<Usuario> ObterAsync() =>
        await ObterOuNuloAsync() ?? throw new AcessoNegadoException("Usuário do token não existe mais");
}
