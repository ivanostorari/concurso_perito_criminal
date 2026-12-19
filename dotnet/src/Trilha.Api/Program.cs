// =====================================================================================================
// Program.cs — Ponto de entrada da API em C# (ASP.NET Core 10)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ (na ordem em que roda)
//   1. Lê e valida a seção "Trilha" do appsettings.json (TrilhaOptions).
//   2. Registra o banco (EF Core + SQLite), a autenticação JWT e o JSON em snake_case.
//   3. Registra os serviços da aplicação (injeção de dependência).
//   4. Cria o banco e, se configurado, os dados de exemplo.
//   5. Liga o pipeline HTTP: erros → CORS → autenticação → autorização → controllers.
//
// COMO RODAR
//   dotnet run --project src/Trilha.Api        →  http://localhost:5080  (OpenAPI em /openapi/v1.json)
//
// QUANDO MEXER AQUI
//   - Serviço novo em Services/: registre-o na seção "Serviços da aplicação" (AddScoped).
//   - Trocar SQLite por PostgreSQL: troque UseSqlite por UseNpgsql e o pacote do provider.
// =====================================================================================================
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Trilha.Api.Infra;
using Trilha.Api.Services;
using Trilha.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------- 1. Configuração
var secao = builder.Configuration.GetSection(TrilhaOptions.Secao);
builder.Services.Configure<TrilhaOptions>(secao);
var opcoes = secao.Get<TrilhaOptions>() ?? new TrilhaOptions();
// Em produção a API se recusa a subir com chave de exemplo, dados de exemplo, CORS aberto ou sem contato de LGPD
var producao = builder.Environment.IsProduction();
ConfiguracaoSegura.Validar(opcoes, producao);

// ---------------------------------------------------------------- 2a. Banco
builder.Services.AddDbContext<TrilhaDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Trilha") ?? "Data Source=trilha.db"));

// ---------------------------------------------------------------- 2b. Autenticação JWT
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // mantém "sub" e "papel" com os nomes originais
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = opcoes.JwtEmissor,
            ValidAudience = opcoes.JwtEmissor,
            IssuerSigningKey = TokenService.Chave(opcoes.JwtSecret),
            NameClaimType = TokenService.ClaimId,
            RoleClaimType = TokenService.ClaimPapel, // faz [Authorize(Roles = "Professor")] funcionar
            ClockSkew = TimeSpan.FromSeconds(30),
        };
        // Recusa tokens emitidos antes da última troca de senha (claim "ver" ≠ VersaoToken do usuário)
        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = async ctx =>
            {
                var db = ctx.HttpContext.RequestServices.GetRequiredService<TrilhaDbContext>();
                var id = ctx.Principal?.FindFirst(TokenService.ClaimId)?.Value;
                var ver = ctx.Principal?.FindFirst(TokenService.ClaimVersao)?.Value ?? "0";
                var usuario = int.TryParse(id, out var uid) ? await db.Usuarios.FindAsync(uid) : null;
                if (usuario is null || usuario.VersaoToken.ToString() != ver)
                    ctx.Fail("Sessão encerrada: a senha foi alterada.");
            },
        };
    });
builder.Services.AddAuthorization();

// ---------------------------------------------------------------- 2c. MVC + JSON em snake_case (igual à API Python)
builder.Services
    .AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        o.JsonSerializerOptions.DictionaryKeyPolicy = null; // chaves de dicionário (ids) ficam como estão
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()); // enums como texto
    })
    .ConfigureApiBehaviorOptions(o =>
    {
        // Erros de validação → 422 (mesmo código do FastAPI)
        o.InvalidModelStateResponseFactory = ctx => new UnprocessableEntityObjectResult(new ValidationProblemDetails(ctx.ModelState));
    });

builder.Services.AddOpenApi();
builder.Services.AddHttpContextAccessor();
builder.Services.AddExceptionHandler<TratadorErrosDominio>();
builder.Services.AddProblemDetails();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(opcoes.CorsOrigens.Length > 0 ? opcoes.CorsOrigens : TrilhaOptions.CorsPadrao)
     .WithHeaders("Authorization", "Content-Type").WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")));
// Sem AllowCredentials: a sessão vai no cabeçalho Authorization, não em cookie

// ---------------------------------------------------------------- 3. Serviços da aplicação
// Singleton = uma instância para a API inteira; Scoped = uma por requisição (o padrão para quem usa o banco)
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LimiteTentativas>();
builder.Services.AddScoped<PrivacidadeService>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<EmailService>();
builder.Services.AddScoped<UsuarioAtual>();
builder.Services.AddScoped<AcessoService>();
builder.Services.AddScoped<ContaService>();
builder.Services.AddScoped<SenhaService>();
builder.Services.AddScoped<EstudoService>();
builder.Services.AddScoped<AprendizagemService>();
builder.Services.AddScoped<AvaliacaoService>();
builder.Services.AddScoped<CertificadoService>();
builder.Services.AddScoped<MaterialService>();
builder.Services.AddScoped<PainelService>();

var app = builder.Build();

// ---------------------------------------------------------------- 4. Banco + dados de exemplo
using (var escopo = app.Services.CreateScope())
{
    var db = escopo.ServiceProvider.GetRequiredService<TrilhaDbContext>();
    // EnsureCreated só cria o que não existe. Em produção troque por migrações:
    // dotnet ef migrations add Inicial && dotnet ef database update
    db.Database.EnsureCreated();
    if (opcoes.CriarDadosExemplo)
        DadosExemplo.Popular(db, opcoes.PastaMateriais);
}

// ---------------------------------------------------------------- 5. Pipeline HTTP (a ordem importa)
app.UsarCabecalhosDeSeguranca(producao); // antes de tudo: vale também para as respostas de erro
if (producao) app.UseHsts();
app.UseExceptionHandler();   // primeiro: captura exceções de tudo que vem depois
app.UseCors();
app.UseAuthentication();     // lê o token...
app.UseAuthorization();      // ...e só então decide se a rota é permitida

if (!producao) app.MapOpenApi(); // /openapi/v1.json; fora de produção: menos superfície para quem procura brechas
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

/// <summary>Torna Program visível para WebApplicationFactory&lt;Program&gt; em testes de integração.</summary>
public partial class Program;
