// =====================================================================================================
// SenhaService.cs — E-mail, troca de senha e redefinição (RN-08)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   EmailService  → envia por SMTP; sem Trilha:SmtpHost, guarda na CaixaDeSaida (memória) e escreve no log.
//   SenhaService  → SolicitarAsync ("Esqueci minha senha"), RedefinirAsync (com o token do e-mail) e
//                   AlterarAsync (logado, com a senha atual). Espelho de python/app/services/senhas.py.
//
// DECISÕES DE SEGURANÇA
//   - Token aleatório de 256 bits, válido por 30 min e de uso único; no banco fica só o SHA-256.
//   - A resposta de "esqueci a senha" é sempre a mesma, exista ou não a conta.
//   - No máximo um e-mail por minuto por conta.
//   - Trocar/redefinir incrementa VersaoToken: sessões abertas em outros aparelhos caem.
//
// QUANDO MEXER AQUI
//   Textos dos e-mails: métodos Email* no fim da classe. Tempos: TrilhaOptions (Redefinicao*).
// =====================================================================================================
using System.Collections.Concurrent;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trilha.Api.Infra;
using Trilha.Domain;
using Trilha.Infrastructure;

namespace Trilha.Api.Services;

/// <summary>Registro de um e-mail na caixa de saída de desenvolvimento.</summary>
public sealed record EmailEnviado(string Para, string Assunto, string Corpo, DateTime EnviadoEm);

/// <summary>
/// Envio de e-mail. Com Trilha:SmtpHost usa SMTP com TLS; sem ele, a mensagem vai para a caixa de saída
/// de desenvolvimento (memória + log). Para produção, considere MailKit ou um serviço transacional.
/// </summary>
public sealed class EmailService(IOptions<TrilhaOptions> opcoes, ILogger<EmailService> log)
{
    private const int LimiteCaixa = 50;

    /// <summary>Últimos 50 e-mails "enviados" sem SMTP (lida por GET /auth/dev/caixa-de-saida).</summary>
    public static readonly ConcurrentQueue<EmailEnviado> CaixaDeSaida = new();
    private readonly TrilhaOptions _op = opcoes.Value;

    public async Task EnviarAsync(string para, string assunto, string corpo)
    {
        if (string.IsNullOrWhiteSpace(_op.SmtpHost))
        {
            CaixaDeSaida.Enqueue(new EmailEnviado(para, assunto, corpo, DateTime.UtcNow));
            while (CaixaDeSaida.Count > LimiteCaixa) CaixaDeSaida.TryDequeue(out _); // descarta os mais antigos
            log.LogWarning("E-mail de desenvolvimento para {Para} — {Assunto}\n{Corpo}", para, assunto, corpo);
            return;
        }

        using var smtp = new SmtpClient(_op.SmtpHost, _op.SmtpPorta) { EnableSsl = true };
        if (!string.IsNullOrEmpty(_op.SmtpUsuario))
            smtp.Credentials = new NetworkCredential(_op.SmtpUsuario, _op.SmtpSenha);
        using var msg = new MailMessage(_op.SmtpRemetente, para, assunto, corpo);
        await smtp.SendMailAsync(msg);
    }
}

public sealed class SenhaService(TrilhaDbContext db, EmailService email, IOptions<TrilhaOptions> opcoes)
{
    public const string MensagemPadrao =
        "Se houver uma conta com esse e-mail, enviamos um link para criar uma nova senha. " +
        "Confira a caixa de entrada e o spam; o link vale por 30 minutos.";
    private const string LinkInvalido = "Link de redefinição inválido ou expirado. Peça um novo em “Esqueci minha senha”.";

    private readonly TrilhaOptions _op = opcoes.Value;

    /// <summary>Aplica a RN-08 e lança 422 com a mensagem da regra se a senha for fraca.</summary>
    public static void GarantirSenhaValida(string senha, string email)
    {
        var erro = Regras.ValidarSenha(senha, email);
        if (erro is not null) throw new RegraVioladaException(erro);
    }

    // ================================================================= Operações públicas

    /// <summary>Passo 1 do "Esqueci minha senha". Sempre devolve <see cref="MensagemPadrao"/>.</summary>
    public async Task<string> SolicitarAsync(string emailInformado)
    {
        var normalizado = ContaService.NormalizarEmail(emailInformado);
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == normalizado);
        if (usuario is null) return MensagemPadrao;
        if (await PedidoRecenteAsync(usuario.Id)) return MensagemPadrao; // já enviamos há menos de 1 min

        await InvalidarPendentesAsync(usuario.Id); // só o link mais novo vale
        var token = Base64UrlEncode(RandomNumberGenerator.GetBytes(32)); // 256 bits
        db.TokensRedefinicao.Add(new TokenRedefinicao
        {
            UsuarioId = usuario.Id,
            TokenHash = Regras.HashToken(token),
            ExpiraEm = DateTime.UtcNow.AddMinutes(_op.RedefinicaoMinutos),
        });
        await db.SaveChangesAsync();

        await EmailLinkRedefinicaoAsync(usuario, token);
        return MensagemPadrao;
    }

    /// <summary>Passo 2: troca a senha se o token for válido, não usado e não vencido.</summary>
    public async Task RedefinirAsync(string token, string novaSenha)
    {
        var hash = Regras.HashToken(token.Trim());
        var registro = await db.TokensRedefinicao.Include(t => t.Usuario).FirstOrDefaultAsync(t => t.TokenHash == hash);
        if (registro is null || !Regras.TokenUtilizavel(registro.ExpiraEm, registro.UsadoEm, DateTime.UtcNow))
            throw new RegraVioladaException(LinkInvalido);

        var usuario = registro.Usuario!;
        await GravarNovaSenhaAsync(usuario, novaSenha); // também marca este token como usado
        await EmailSenhaAlteradaAsync(usuario);
    }

    /// <summary>Troca a senha de quem está logado. Quem chama deve emitir um token novo em seguida.</summary>
    public async Task<Usuario> AlterarAsync(Usuario usuario, string senhaAtual, string novaSenha)
    {
        if (!HashSenha.Verificar(senhaAtual, usuario.SenhaHash))
            throw new RegraVioladaException("A senha atual está incorreta");
        if (senhaAtual == novaSenha)
            throw new RegraVioladaException("A nova senha precisa ser diferente da atual");
        await GravarNovaSenhaAsync(usuario, novaSenha);
        return usuario;
    }

    // ================================================================= Auxiliares

    /// <summary>Valida, grava o hash, derruba sessões antigas e cancela links pendentes.</summary>
    private async Task GravarNovaSenhaAsync(Usuario usuario, string novaSenha)
    {
        GarantirSenhaValida(novaSenha, usuario.Email);
        usuario.SenhaHash = HashSenha.Gerar(novaSenha);
        usuario.VersaoToken++; // tokens JWT com a versão anterior passam a ser recusados (Program.cs)
        await db.SaveChangesAsync();
        await InvalidarPendentesAsync(usuario.Id);
    }

    /// <summary>true se já houve pedido de redefinição desta conta dentro do intervalo mínimo.</summary>
    private async Task<bool> PedidoRecenteAsync(int usuarioId)
    {
        var ultimo = await db.TokensRedefinicao.Where(t => t.UsuarioId == usuarioId)
            .OrderByDescending(t => t.CriadoEm).Select(t => (DateTime?)t.CriadoEm).FirstOrDefaultAsync();
        return ultimo is not null && DateTime.UtcNow - ultimo.Value < TimeSpan.FromSeconds(_op.RedefinicaoIntervaloSegundos);
    }

    /// <summary>Marca como usados todos os tokens ainda não usados da conta (UPDATE direto no banco).</summary>
    private Task InvalidarPendentesAsync(int usuarioId) =>
        db.TokensRedefinicao
            .Where(t => t.UsuarioId == usuarioId && t.UsadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsadoEm, DateTime.UtcNow));

    /// <summary>Base64 seguro para URL (sem + / =), igual ao secrets.token_urlsafe do Python.</summary>
    private static string Base64UrlEncode(byte[] dados) =>
        Convert.ToBase64String(dados).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private Task EmailLinkRedefinicaoAsync(Usuario usuario, string token) =>
        email.EnviarAsync(usuario.Email, $"{_op.NomePlataforma} — redefinição de senha",
            $"Olá, {usuario.Nome}.\n\nRecebemos um pedido para criar uma nova senha na {_op.NomePlataforma}.\n" +
            $"Abra o link abaixo em até {_op.RedefinicaoMinutos} minutos:\n\n{_op.UrlRedefinicao}{token}\n\n" +
            $"No aplicativo, cole este código na tela \"Criar nova senha\":\n{token}\n\n" +
            "Se não foi você, ignore este e-mail: sua senha atual continua valendo.");

    private Task EmailSenhaAlteradaAsync(Usuario usuario) =>
        email.EnviarAsync(usuario.Email, $"{_op.NomePlataforma} — sua senha foi alterada",
            $"Olá, {usuario.Nome}.\n\nA senha da sua conta na {_op.NomePlataforma} acabou de ser alterada. " +
            "Se não foi você, peça uma nova redefinição e avise o suporte.");
}
