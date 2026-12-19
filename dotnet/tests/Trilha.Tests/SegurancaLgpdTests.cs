// =====================================================================================================
// SegurancaLgpdTests.cs — Testes de segurança e de privacidade (LGPD) da API, de ponta a ponta
// -----------------------------------------------------------------------------------------------------
// Sobem a API inteira em memória (WebApplicationFactory) com um banco SQLite temporário por teste.
// Cobrem: cabeçalhos, CORS, limite de tentativas, tokens adulterados, entradas maliciosas, aviso de
// privacidade, cópia dos dados, exclusão da conta e a trava de configuração de produção.
// Espelham python/tests/test_seguranca_lgpd.py.
// =====================================================================================================
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Trilha.Api.Infra;
using Trilha.Infrastructure;

namespace Trilha.Tests;

public sealed class SegurancaLgpdTests : IDisposable
{
    private const string Api = "/api/v1";
    private const string Ana = "ana@trilha.dev";
    private const string Senha = DadosExemplo.SenhaPadrao;
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "trilha-testes-" + Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _fabrica;
    private readonly HttpClient _http;

    public SegurancaLgpdTests()
    {
        Directory.CreateDirectory(_pasta);
        _fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("ConnectionStrings:Trilha", $"Data Source={Path.Combine(_pasta, "teste.db")}");
            b.UseSetting("Trilha:PastaMateriais", Path.Combine(_pasta, "materiais"));
        });
        _http = _fabrica.CreateClient();
    }

    public void Dispose()
    {
        _http.Dispose();
        _fabrica.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_pasta, recursive: true); } catch (IOException) { /* arquivo ainda em uso: o SO limpa a pasta temporária */ }
    }

    // ------------------------------------------------------------------ Apoio
    private Task<HttpResponseMessage> Entrar(string email, string senha) =>
        _http.PostAsJsonAsync($"{Api}/auth/login", new { email, senha });

    private async Task<string> Token(string email)
    {
        var r = await Entrar(email, Senha);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("access_token").GetString()!;
    }

    private async Task<HttpResponseMessage> Enviar(HttpMethod metodo, string caminho, string? token = null, object? corpo = null)
    {
        var req = new HttpRequestMessage(metodo, caminho);
        if (token is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        return await _http.SendAsync(req);
    }

    private static string B64(object o) =>
        Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(o)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    // ------------------------------------------------------------------ Cabeçalhos e CORS
    [Theory]
    [InlineData("/health")]
    [InlineData("/api/v1/cursos")]
    [InlineData("/api/v1/auth/me")] // 401 também leva os cabeçalhos
    public async Task Respostas_levam_cabecalhos_de_seguranca(string caminho)
    {
        var r = await _http.GetAsync(caminho);
        Assert.Equal("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", r.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", r.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("default-src 'none'", r.Headers.GetValues("Content-Security-Policy").Single());
        Assert.True(r.Headers.CacheControl?.NoStore);
        Assert.False(r.Headers.Contains("Strict-Transport-Security")); // só em produção (HTTPS)
    }

    [Fact]
    public async Task Cors_so_libera_origens_configuradas()
    {
        async Task<HttpResponseMessage> Preflight(string origem)
        {
            var req = new HttpRequestMessage(HttpMethod.Options, $"{Api}/auth/login");
            req.Headers.Add("Origin", origem);
            req.Headers.Add("Access-Control-Request-Method", "POST");
            return await _http.SendAsync(req);
        }
        var ok = await Preflight("http://localhost:5173");
        Assert.Equal("http://localhost:5173", ok.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.False(ok.Headers.Contains("Access-Control-Allow-Credentials"));
        Assert.False((await Preflight("https://site-malicioso.example")).Headers.Contains("Access-Control-Allow-Origin"));
    }

    // ------------------------------------------------------------------ Limite de tentativas
    [Fact]
    public async Task Login_bloqueia_apos_varias_senhas_erradas_ate_para_a_senha_certa()
    {
        for (var i = 0; i < 8; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Entrar(Ana, "errada")).StatusCode);
        var bloqueado = await Entrar(Ana, "errada");
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueado.StatusCode);
        Assert.True(bloqueado.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Entrar(Ana, Senha)).StatusCode);     // nem a senha certa entra
        Assert.Equal(HttpStatusCode.OK, (await Entrar("bruno@trilha.dev", Senha)).StatusCode);  // outra conta segue normal
    }

    [Fact]
    public async Task Login_correto_zera_o_contador()
    {
        for (var i = 0; i < 7; i++) await Entrar(Ana, "errada");
        Assert.Equal(HttpStatusCode.OK, (await Entrar(Ana, Senha)).StatusCode);
        for (var i = 0; i < 7; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Entrar(Ana, "errada")).StatusCode);
    }

    [Fact]
    public async Task Cadastro_e_esqueci_senha_tem_limite_por_ip()
    {
        Task<HttpResponseMessage> Cadastrar(string email) =>
            _http.PostAsJsonAsync($"{Api}/auth/registrar", new { nome = "Pessoa", email, senha = "segura123" });
        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.Created, (await Cadastrar($"p{i}@x.com")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Cadastrar("extra@x.com")).StatusCode);

        Task<HttpResponseMessage> Esqueci() => _http.PostAsJsonAsync($"{Api}/auth/esqueci-senha", new { email = "ninguem@x.com" });
        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.Accepted, (await Esqueci()).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Esqueci()).StatusCode);
    }

    // ------------------------------------------------------------------ Tokens e entradas maliciosas
    [Fact]
    public async Task Token_adulterado_e_recusado()
    {
        var partes = (await Token(Ana)).Split('.');
        var admin = new { sub = "1", papel = "Admin", ver = 0, exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(), iss = "trilha-api", aud = "trilha-api" };
        string[] candidatos =
        [
            $"{partes[0]}.{B64(admin)}.{partes[2]}",                  // corpo trocado, assinatura antiga
            $"{B64(new { alg = "none", typ = "JWT" })}.{B64(admin)}.", // alg none
            "abc.def.ghi",                                              // lixo
        ];
        foreach (var t in candidatos)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(HttpMethod.Get, $"{Api}/auth/me", t)).StatusCode);
    }

    [Theory]
    [InlineData("' OR '1'='1")]
    [InlineData("ana@trilha.dev' --")]
    [InlineData("a@b.c; DROP TABLE usuarios;--")]
    public async Task Injecao_de_sql_no_login_nao_entra_nem_derruba(string email)
    {
        var r = await Entrar(email, "' OR '1'='1");
        Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.UnprocessableEntity });
        Assert.Equal(HttpStatusCode.OK, (await Entrar(Ana, Senha)).StatusCode); // tabela intacta
    }

    [Fact]
    public async Task Html_no_forum_volta_como_texto_em_json()
    {
        const string carga = "<img src=x onerror=\"alert(1)\"><script>alert(1)</script>";
        var r = await Enviar(HttpMethod.Post, $"{Api}/cursos/1/topicos", await Token(Ana), new { titulo = carga, conteudo = carga });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal("application/json", r.Content.Headers.ContentType?.MediaType); // nunca text/html
        Assert.Equal(carga, (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("titulo").GetString());
    }

    [Fact]
    public async Task Respostas_nunca_trazem_hash_de_senha_e_aluno_nao_ve_o_painel()
    {
        var ana = await Token(Ana);
        foreach (var caminho in new[] { $"{Api}/auth/me", $"{Api}/auth/meus-dados", $"{Api}/cursos/1/topicos" })
        {
            var texto = await (await Enviar(HttpMethod.Get, caminho, ana)).Content.ReadAsStringAsync();
            Assert.DoesNotContain("pbkdf2", texto);
            Assert.DoesNotContain("senha_hash", texto);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Get, $"{Api}/professor/cursos/1/painel", ana)).StatusCode);
    }

    // ------------------------------------------------------------------ LGPD
    [Fact]
    public async Task Aviso_de_privacidade_e_publico_e_completo()
    {
        var r = await _http.GetAsync($"{Api}/auth/privacidade");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var a = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2026-11-14", a.GetProperty("versao").GetString());
        foreach (var campo in new[] { "controlador", "contato", "dados_tratados", "compartilhamento", "retencao", "direitos" })
            Assert.True(a.TryGetProperty(campo, out _), campo);
        Assert.Contains(a.GetProperty("direitos").EnumerateArray(), d => d.GetProperty("direito").GetString() == "Eliminação");
    }

    [Fact]
    public async Task Meus_dados_traz_tudo_do_usuario_e_so_dele()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync($"{Api}/auth/meus-dados")).StatusCode);
        var ana = await Token(Ana);
        await Enviar(HttpMethod.Post, $"{Api}/cursos/1/topicos", ana, new { titulo = "Minha dúvida LGPD", conteudo = "Texto" });
        var d = await (await Enviar(HttpMethod.Get, $"{Api}/auth/meus-dados", ana)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(Ana, d.GetProperty("conta").GetProperty("email").GetString());
        Assert.True(d.GetProperty("matriculas").GetArrayLength() >= 1);
        Assert.Contains(d.GetProperty("forum").GetProperty("topicos").EnumerateArray(), t => t.GetProperty("titulo").GetString() == "Minha dúvida LGPD");

        var bruno = await (await Enviar(HttpMethod.Get, $"{Api}/auth/meus-dados", await Token("bruno@trilha.dev"))).Content.ReadAsStringAsync();
        Assert.DoesNotContain(Ana, bruno);
    }

    [Fact]
    public async Task Cadastro_registra_a_versao_do_aviso()
    {
        var r = await _http.PostAsJsonAsync($"{Api}/auth/registrar", new { nome = "Lia", email = "lia@x.com", senha = "segura123" });
        var token = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("access_token").GetString();
        var d = await (await Enviar(HttpMethod.Get, $"{Api}/auth/meus-dados", token)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2026-11-14", d.GetProperty("conta").GetProperty("aviso_de_privacidade_no_cadastro").GetString());
    }

    [Fact]
    public async Task Excluir_conta_pede_senha_e_apaga_tudo()
    {
        var ana = await Token(Ana);
        var bruno = await Token("bruno@trilha.dev");
        await Enviar(HttpMethod.Post, $"{Api}/cursos/1/topicos", ana, new { titulo = "Tópico da Ana", conteudo = "some com a conta" });

        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(HttpMethod.Delete, $"{Api}/auth/minha-conta", null, new { senha = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Enviar(HttpMethod.Delete, $"{Api}/auth/minha-conta", ana, new { senha = "errada" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Get, $"{Api}/auth/me", ana)).StatusCode); // senha errada não apaga nada

        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Delete, $"{Api}/auth/minha-conta", ana, new { senha = Senha })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(HttpMethod.Get, $"{Api}/auth/me", ana)).StatusCode); // o token deixou de valer
        Assert.Equal(HttpStatusCode.Unauthorized, (await Entrar(Ana, Senha)).StatusCode);
        var forum = await (await Enviar(HttpMethod.Get, $"{Api}/cursos/1/topicos", bruno)).Content.ReadAsStringAsync();
        Assert.DoesNotContain("Tópico da Ana", forum);
        Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Get, $"{Api}/auth/me", bruno)).StatusCode); // as outras contas seguem
    }

    [Fact]
    public async Task Professor_com_cursos_nao_exclui_a_conta()
    {
        var prof = await Token("prof@trilha.dev");
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Delete, $"{Api}/auth/minha-conta", prof, new { senha = Senha })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Get, $"{Api}/auth/me", prof)).StatusCode);
    }

    // ------------------------------------------------------------------ Configuração de produção
    private static TrilhaOptions Boa() => new()
    {
        JwtSecret = new string('k', 48), CriarDadosExemplo = false, CorsOrigens = ["https://app.exemplo.com"],
        ControladorNome = "Fulano", ContatoPrivacidade = "privacidade@exemplo.com",
    };

    [Fact]
    public void Producao_bem_configurada_sobe() => ConfiguracaoSegura.Validar(Boa(), producao: true);

    [Fact]
    public void Producao_mal_configurada_nao_sobe()
    {
        Action<TrilhaOptions>[] estragos =
        [
            o => o.JwtSecret = ConfiguracaoSegura.ChaveJwtDeExemplo, o => o.CriarDadosExemplo = true, o => o.ExporCaixaDeSaida = true,
            o => o.CorsOrigens = ["*"], o => o.CorsOrigens = ["http://app.exemplo.com"], o => o.CorsOrigens = [],
            o => o.ContatoPrivacidade = null, o => o.ControladorNome = " ",
        ];
        foreach (var estragar in estragos)
        {
            var o = Boa();
            estragar(o);
            Assert.Throws<InvalidOperationException>(() => ConfiguracaoSegura.Validar(o, producao: true));
        }
    }

    [Fact]
    public void Desenvolvimento_sobe_com_os_padroes_mas_exige_chave_de_32_caracteres()
    {
        ConfiguracaoSegura.Validar(new TrilhaOptions { JwtSecret = ConfiguracaoSegura.ChaveJwtDeExemplo }, producao: false);
        Assert.Throws<InvalidOperationException>(() => ConfiguracaoSegura.Validar(new TrilhaOptions { JwtSecret = "curta" }, producao: false));
    }
}
