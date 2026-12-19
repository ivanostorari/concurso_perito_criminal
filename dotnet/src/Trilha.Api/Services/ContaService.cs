// =====================================================================================================
// ContaService.cs — Cadastro e login
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   RegistrarAsync  → cria a conta (e-mail único, senha validada pela RN-08) e devolve o token de sessão.
//   AutenticarAsync → confere e-mail e senha e devolve o token de sessão.
//   Troca e redefinição de senha ficam em SenhaService.cs. Espelho de python/app/services/contas.py.
//
// QUANDO MEXER AQUI
//   Mais dados no cadastro (CPF, telefone...): propriedade em Usuario, campo em RegistroEntrada (Dtos.cs)
//   e atribuição em RegistrarAsync.
// =====================================================================================================
using Microsoft.EntityFrameworkCore;
using Trilha.Api.Infra;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Services;

public sealed class ContaService(TrilhaDbContext db, TokenService tokens, Microsoft.Extensions.Options.IOptions<TrilhaOptions> opcoes)
{
    /// <summary>E-mails são gravados e buscados sempre em minúsculas e sem espaços nas pontas.</summary>
    public static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();

    /// <summary>Cria a conta e já devolve a sessão (o usuário entra direto, sem novo login).</summary>
    public async Task<TokenSaida> RegistrarAsync(RegistroEntrada dados)
    {
        var email = NormalizarEmail(dados.Email);
        SenhaService.GarantirSenhaValida(dados.Senha, email);
        if (await db.Usuarios.AnyAsync(u => u.Email == email))
            throw new ConflitoException("E-mail já cadastrado");

        var usuario = new Usuario
        {
            Nome = dados.Nome.Trim(),
            Email = email,
            SenhaHash = HashSenha.Gerar(dados.Senha),
            Papel = dados.Papel,
            AvisoPrivacidadeVersao = opcoes.Value.AvisoPrivacidadeVersao,
        };
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        return tokens.Emitir(usuario);
    }

    /// <summary>Login. A mesma mensagem para e-mail inexistente e senha errada: não revela quais e-mails existem.</summary>
    public async Task<TokenSaida> AutenticarAsync(string email, string senha)
    {
        var normalizado = NormalizarEmail(email);
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == normalizado);
        if (usuario is null || !HashSenha.Verificar(senha, usuario.SenhaHash))
            throw new NaoAutenticadoException("E-mail ou senha inválidos");
        return tokens.Emitir(usuario);
    }
}
