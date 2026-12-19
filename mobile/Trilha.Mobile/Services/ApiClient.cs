// =====================================================================================================
// ApiClient.cs — Todas as chamadas HTTP do app
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Um método por rota da API (LoginAsync, CursoAsync, IniciarPomodoroAsync...). Todos passam por EnviarAsync:
//   monta a URL com o endereço salvo na Sessao, põe o token Bearer, serializa em snake_case e converte erros
//   em ApiException com mensagem pronta para a tela. Resposta 401 com sessão aberta → encerra a sessão.
//   Funciona com as duas APIs (C# e Python): o contrato e o formato de erro são os mesmos.
// QUANDO MEXER AQUI: rota nova na API → um método de uma linha na seção correspondente.
// =====================================================================================================
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Trilha.Mobile.Models;

namespace Trilha.Mobile.Services;

/// <summary>Erro devolvido pela API, já com a mensagem pronta para mostrar ao usuário.</summary>
public sealed class ApiException(HttpStatusCode status, string mensagem) : Exception(mensagem)
{
    public HttpStatusCode Status { get; } = status;
}

/// <summary>
/// Cliente da API Trilha. Funciona com as duas versões (C# e Python) porque o contrato é o mesmo:
/// JSON em snake_case, enums como texto e erros no formato { "detail": "…" }.
/// </summary>
public sealed class ApiClient(HttpClient http, Sessao sessao)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter() },
    };

    // ---------------------------------------------------------------- Auth
    public Task<TokenDto> LoginAsync(string email, string senha) =>
        EnviarAsync<TokenDto>(HttpMethod.Post, "/auth/login", new LoginEntrada(email, senha), autenticar: false);

    public Task<UsuarioDto> MeAsync() => EnviarAsync<UsuarioDto>(HttpMethod.Get, "/auth/me");

    public Task<TokenDto> RegistrarAsync(RegistroEntrada dados) =>
        EnviarAsync<TokenDto>(HttpMethod.Post, "/auth/registrar", dados, autenticar: false);

    public Task<MensagemDto> EsqueciSenhaAsync(string email) =>
        EnviarAsync<MensagemDto>(HttpMethod.Post, "/auth/esqueci-senha", new EsqueciSenhaEntrada(email), autenticar: false);

    public Task<MensagemDto> RedefinirSenhaAsync(string token, string novaSenha) =>
        EnviarAsync<MensagemDto>(HttpMethod.Post, "/auth/redefinir-senha", new RedefinirSenhaEntrada(token, novaSenha), autenticar: false);

    /// <summary>Devolve um token novo: o antigo deixa de valer no servidor.</summary>
    public Task<TokenDto> AlterarSenhaAsync(string atual, string nova) =>
        EnviarAsync<TokenDto>(HttpMethod.Post, "/auth/alterar-senha", new AlterarSenhaEntrada(atual, nova));

    // ---------------------------------------------------------------- Cursos e matrículas
    public Task<List<CursoResumoDto>> CatalogoAsync(string? busca) =>
        EnviarAsync<List<CursoResumoDto>>(HttpMethod.Get,
            string.IsNullOrWhiteSpace(busca) ? "/cursos" : $"/cursos?busca={Uri.EscapeDataString(busca)}");

    public Task<CursoDetalheDto> CursoAsync(int id) => EnviarAsync<CursoDetalheDto>(HttpMethod.Get, $"/cursos/{id}");
    public Task<MatriculaDto> MatricularAsync(int cursoId) => EnviarAsync<MatriculaDto>(HttpMethod.Post, $"/cursos/{cursoId}/matricula");
    public Task<List<MatriculaDto>> MinhasMatriculasAsync() => EnviarAsync<List<MatriculaDto>>(HttpMethod.Get, "/me/matriculas");
    public Task<AulaDetalheDto> AulaAsync(int id) => EnviarAsync<AulaDetalheDto>(HttpMethod.Get, $"/aulas/{id}");
    public Task<MatriculaDto> ConcluirAulaAsync(int id) => EnviarAsync<MatriculaDto>(HttpMethod.Post, $"/aulas/{id}/concluir");

    // ---------------------------------------------------------------- Pomodoro
    public Task<EstadoEstudoDto> EstudoAsync(int aulaId) => EnviarAsync<EstadoEstudoDto>(HttpMethod.Get, $"/aulas/{aulaId}/estudo");
    public Task<EstadoEstudoDto> IniciarPomodoroAsync(int aulaId) => EnviarAsync<EstadoEstudoDto>(HttpMethod.Post, $"/aulas/{aulaId}/pomodoro");
    public Task<EstadoEstudoDto> FinalizarPomodoroAsync(int sessaoId) => EnviarAsync<EstadoEstudoDto>(HttpMethod.Post, $"/pomodoro/{sessaoId}/finalizar");

    // ---------------------------------------------------------------- Materiais
    public Task<List<MaterialDto>> MateriaisAsync(int cursoId) => EnviarAsync<List<MaterialDto>>(HttpMethod.Get, $"/cursos/{cursoId}/materiais");

    /// <summary>Baixa o PDF para o cache do app e devolve o caminho local (para abrir no leitor do aparelho).</summary>
    public async Task<string> BaixarMaterialAsync(MaterialDto material)
    {
        using var req = Requisicao(HttpMethod.Get, $"/materiais/{material.Id}/download", null, autenticar: true);
        using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
        await GarantirSucessoAsync(resp);
        var destino = Path.Combine(FileSystem.CacheDirectory, $"material-{material.Id}-{Path.GetFileName(material.NomeOriginal)}");
        await using var arquivo = File.Create(destino);
        await resp.Content.CopyToAsync(arquivo);
        return destino;
    }

    // ---------------------------------------------------------------- Avaliações
    public Task<List<QuestionarioDto>> QuestionariosAsync(int cursoId) => EnviarAsync<List<QuestionarioDto>>(HttpMethod.Get, $"/cursos/{cursoId}/questionarios");
    public Task<List<TentativaDto>> MinhasTentativasAsync(int questionarioId) => EnviarAsync<List<TentativaDto>>(HttpMethod.Get, $"/questionarios/{questionarioId}/tentativas");
    public Task<TentativaIniciadaDto> IniciarTentativaAsync(int questionarioId) => EnviarAsync<TentativaIniciadaDto>(HttpMethod.Post, $"/questionarios/{questionarioId}/tentativas");
    public Task<ResultadoDto> EnviarRespostasAsync(int tentativaId, Dictionary<int, int> respostas) =>
        EnviarAsync<ResultadoDto>(HttpMethod.Post, $"/tentativas/{tentativaId}/enviar", new EnvioRespostas(respostas));

    // ---------------------------------------------------------------- Fórum
    public Task<List<TopicoResumoDto>> TopicosAsync(int cursoId) => EnviarAsync<List<TopicoResumoDto>>(HttpMethod.Get, $"/cursos/{cursoId}/topicos");
    public Task<TopicoDetalheDto> TopicoAsync(int id) => EnviarAsync<TopicoDetalheDto>(HttpMethod.Get, $"/topicos/{id}");
    public Task<TopicoDetalheDto> CriarTopicoAsync(int cursoId, TopicoEntrada dados) => EnviarAsync<TopicoDetalheDto>(HttpMethod.Post, $"/cursos/{cursoId}/topicos", dados);
    public Task<RespostaDto> ResponderAsync(int topicoId, string conteudo) => EnviarAsync<RespostaDto>(HttpMethod.Post, $"/topicos/{topicoId}/respostas", new RespostaEntrada(conteudo));
    public Task<TopicoDetalheDto> MarcarSolucaoAsync(int respostaId) => EnviarAsync<TopicoDetalheDto>(HttpMethod.Post, $"/respostas/{respostaId}/solucao");

    // ---------------------------------------------------------------- Certificado e painel
    public Task<CertificadoDto> EmitirCertificadoAsync(int cursoId) => EnviarAsync<CertificadoDto>(HttpMethod.Post, $"/cursos/{cursoId}/certificado");
    public Task<List<CursoResumoDto>> MeusCursosProfessorAsync() => EnviarAsync<List<CursoResumoDto>>(HttpMethod.Get, "/professor/cursos");
    public Task<PainelDto> PainelAsync(int cursoId) => EnviarAsync<PainelDto>(HttpMethod.Get, $"/professor/cursos/{cursoId}/painel");

    // ---------------------------------------------------------------- Infra
    private HttpRequestMessage Requisicao(HttpMethod metodo, string caminho, object? corpo, bool autenticar)
    {
        var req = new HttpRequestMessage(metodo, sessao.UrlApi.TrimEnd('/') + caminho);
        if (autenticar && sessao.Token is { } token)
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (corpo is not null)
            req.Content = JsonContent.Create(corpo, corpo.GetType(), options: Json);
        return req;
    }

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string caminho, object? corpo = null, bool autenticar = true)
    {
        using var req = Requisicao(metodo, caminho, corpo, autenticar);
        using var resp = await http.SendAsync(req);
        await GarantirSucessoAsync(resp);
        return await resp.Content.ReadFromJsonAsync<T>(Json)
               ?? throw new ApiException(resp.StatusCode, "Resposta vazia do servidor");
    }

    private async Task GarantirSucessoAsync(HttpResponseMessage resp)
    {
        if (resp.IsSuccessStatusCode) return;
        if (resp.StatusCode == HttpStatusCode.Unauthorized && sessao.Token is not null)
        {
            sessao.Encerrar();
            throw new ApiException(resp.StatusCode, "Sua sessão expirou. Entre de novo.");
        }
        var texto = await resp.Content.ReadAsStringAsync();
        throw new ApiException(resp.StatusCode, ExtrairMensagem(texto, resp.StatusCode));
    }

    /// <summary>
    /// Entende os três formatos de erro possíveis: { "detail": "…" } (regras de negócio nas duas APIs),
    /// { "detail": [ {msg} ] } (validação do FastAPI) e { "errors": {campo: [msg]} } (validação do ASP.NET).
    /// </summary>
    internal static string ExtrairMensagem(string corpo, HttpStatusCode status)
    {
        try
        {
            using var doc = JsonDocument.Parse(corpo);
            var raiz = doc.RootElement;
            if (raiz.TryGetProperty("detail", out var detail))
            {
                if (detail.ValueKind == JsonValueKind.String) return detail.GetString()!;
                if (detail.ValueKind == JsonValueKind.Array)
                    return string.Join("\n", detail.EnumerateArray()
                        .Select(e => e.TryGetProperty("msg", out var m) ? m.GetString() : e.ToString()));
            }
            if (raiz.TryGetProperty("errors", out var erros) && erros.ValueKind == JsonValueKind.Object)
                return string.Join("\n", erros.EnumerateObject().SelectMany(p => p.Value.EnumerateArray()).Select(v => v.GetString()));
            if (raiz.TryGetProperty("title", out var titulo)) return titulo.GetString() ?? $"Erro {(int)status}";
        }
        catch (JsonException)
        {
        }
        return $"O servidor respondeu com erro {(int)status}.";
    }
}
