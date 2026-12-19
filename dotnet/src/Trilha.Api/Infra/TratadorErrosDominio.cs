// =====================================================================================================
// TratadorErrosDominio.cs — Converte exceções de domínio em resposta HTTP
// -----------------------------------------------------------------------------------------------------
// Qualquer ErroDominioException (Trilha.Domain/Excecoes.cs) lançada por serviço ou controller vira
// { "detail": "mensagem" } com o StatusCode da exceção. É o mesmo formato do FastAPI, então o app
// funciona igual com qualquer das duas APIs. Outras exceções seguem para o tratador padrão (500).
// =====================================================================================================
using Microsoft.AspNetCore.Diagnostics;
using Trilha.Domain;

namespace Trilha.Api.Infra;

public sealed class TratadorErrosDominio : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        if (ex is not ErroDominioException erro) return false; // não é nossa: deixa o próximo tratador cuidar
        ctx.Response.StatusCode = erro.StatusCode;
        if (erro is MuitasTentativasException muitas) ctx.Response.Headers.RetryAfter = muitas.EsperaSegundos.ToString();
        await ctx.Response.WriteAsJsonAsync(new { detail = erro.Message }, ct);
        return true;
    }
}
