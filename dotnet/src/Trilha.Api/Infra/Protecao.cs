// =====================================================================================================
// Protecao.cs — Limite de tentativas, cabeçalhos de segurança e trava de configuração de produção
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   - LimiteTentativas: contador por chave (ex.: IP + e-mail no login). Passou do limite dentro da janela,
//     a API responde 429 com Retry-After. Dificulta adivinhar senhas e abusar do cadastro e do
//     "esqueci minha senha".
//   - UsarCabecalhosDeSeguranca: acrescenta os cabeçalhos de segurança a todas as respostas.
//   - ConfiguracaoSegura.Validar: em produção, a API se recusa a subir com configuração insegura.
//
// LIMITAÇÃO
//   O contador fica na memória do processo. Com mais de um servidor, troque por um cache distribuído
//   (Redis) mantendo a mesma interface.
//
// Equivalente a python/app/protecao.py e ao validador de python/app/config.py: mantenha os dois iguais.
// =====================================================================================================
using System.Collections.Concurrent;
using Trilha.Domain;

namespace Trilha.Api.Infra;

/// <summary>429: muitas tentativas. <see cref="EsperaSegundos"/> vira o cabeçalho Retry-After.</summary>
public sealed class MuitasTentativasException(int esperaSegundos)
    : ErroDominioException("Muitas tentativas. Aguarde alguns minutos e tente de novo.", StatusCodes.Status429TooManyRequests)
{
    public int EsperaSegundos { get; } = esperaSegundos;
}

public sealed class LimiteTentativas(TimeProvider relogio)
{
    private readonly ConcurrentDictionary<string, Queue<DateTimeOffset>> _tentativas = new();

    /// <summary>Lança 429 se a chave já tem <paramref name="limite"/> tentativas na janela; senão registra mais uma
    /// (se <paramref name="contar"/>). O login consulta com contar=false ANTES de conferir a senha: com o limite
    /// estourado nem a senha certa passa, senão o bloqueio não impediria ninguém de continuar adivinhando.</summary>
    public void Limitar(string chave, int limite, int janelaSegundos, bool contar = true)
    {
        var agora = relogio.GetUtcNow();
        var fila = _tentativas.GetOrAdd(chave, _ => new Queue<DateTimeOffset>());
        lock (fila)
        {
            while (fila.Count > 0 && (agora - fila.Peek()).TotalSeconds > janelaSegundos) fila.Dequeue();
            if (fila.Count >= limite)
                throw new MuitasTentativasException(Math.Max(1, (int)(janelaSegundos - (agora - fila.Peek()).TotalSeconds)));
            if (contar) fila.Enqueue(agora);
        }
    }

    /// <summary>Soma uma tentativa sem checar o limite (ex.: senha errada).</summary>
    public void Registrar(string chave)
    {
        var fila = _tentativas.GetOrAdd(chave, _ => new Queue<DateTimeOffset>());
        lock (fila) fila.Enqueue(relogio.GetUtcNow());
    }

    /// <summary>Zera o contador da chave (ex.: depois de um login correto).</summary>
    public void Liberar(string chave) => _tentativas.TryRemove(chave, out _);
}

public static class CabecalhosDeSeguranca
{
    // A API só devolve JSON e PDF: nada deve ser executado a partir dela
    private const string CspApi = "default-src 'none'; frame-ancestors 'none'";

    public static IApplicationBuilder UsarCabecalhosDeSeguranca(this IApplicationBuilder app, bool producao) =>
        app.Use(async (ctx, proximo) =>
        {
            ctx.Response.OnStarting(() =>
            {
                var h = ctx.Response.Headers;
                h.TryAdd("X-Content-Type-Options", "nosniff");   // o navegador não "adivinha" o tipo do arquivo
                h.TryAdd("X-Frame-Options", "DENY");             // a API não pode ser embutida em outra página
                h.TryAdd("Referrer-Policy", "no-referrer");
                h.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
                h.TryAdd("Cross-Origin-Resource-Policy", "same-site");
                h.TryAdd("Content-Security-Policy", CspApi);
                h.TryAdd("Cache-Control", "no-store");           // respostas trazem dados pessoais: sem cache
                if (producao) h.TryAdd("Strict-Transport-Security", "max-age=63072000; includeSubDomains");
                return Task.CompletedTask;
            });
            await proximo();
        });
}

public static class ConfiguracaoSegura
{
    public const string ChaveJwtDeExemplo = "troque-esta-chave-em-producao-com-pelo-menos-32-caracteres";

    /// <summary>Lista os problemas de configuração que impedem a subida em produção (vazia = tudo certo).</summary>
    public static List<string> Problemas(TrilhaOptions o)
    {
        var p = new List<string>();
        if (o.JwtSecret == ChaveJwtDeExemplo || o.JwtSecret.Length < 32)
            p.Add("Trilha:JwtSecret precisa ser uma chave própria com 32 caracteres ou mais");
        if (o.CriarDadosExemplo)
            p.Add("Trilha:CriarDadosExemplo precisa ser false (as contas de exemplo têm senha conhecida)");
        if (o.ExporCaixaDeSaida)
            p.Add("Trilha:ExporCaixaDeSaida precisa ser false (expõe links de redefinição de senha)");
        if (o.CorsOrigens.Length == 0 || o.CorsOrigens.Any(c => c == "*" || c.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
            p.Add("Trilha:CorsOrigens precisa listar só os endereços https do front-end");
        if (string.IsNullOrWhiteSpace(o.ControladorNome) || string.IsNullOrWhiteSpace(o.ContatoPrivacidade))
            p.Add("Trilha:ControladorNome e Trilha:ContatoPrivacidade são exigidos pela LGPD (art. 9º)");
        return p;
    }

    public static void Validar(TrilhaOptions o, bool producao)
    {
        if (o.JwtSecret.Length < 32)
            throw new InvalidOperationException("Trilha:JwtSecret precisa ter pelo menos 32 caracteres (HS256).");
        if (!producao) return;
        var problemas = Problemas(o);
        if (problemas.Count > 0)
            throw new InvalidOperationException("Configuração insegura para produção: " + string.Join("; ", problemas));
    }
}
