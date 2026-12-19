// =====================================================================================================
// ForumViewModels.cs — Fórum: lista de tópicos do curso (ForumViewModel) e um tópico com respostas (TopicoViewModel).
// =====================================================================================================
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Mobile.Models;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

public partial class ForumViewModel(ApiClient api) : BaseViewModel, IQueryAttributable
{
    public ObservableCollection<TopicoResumoDto> Topicos { get; } = [];

    [ObservableProperty] private int cursoId;
    [ObservableProperty] private string cursoTitulo = "";
    [ObservableProperty] private bool vazio;
    [ObservableProperty] private bool mostrarFormulario;
    [ObservableProperty] private string novoTitulo = "";
    [ObservableProperty] private string novoConteudo = "";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("CursoId", out var id)) CursoId = Convert.ToInt32(id);
        if (query.TryGetValue("CursoTitulo", out var t)) CursoTitulo = t?.ToString() ?? "";
    }

    public override Task AoAparecerAsync() => CarregarAsync();

    private Task CarregarAsync() => ExecutarAsync(async () =>
    {
        var lista = await api.TopicosAsync(CursoId);
        Topicos.Clear();
        foreach (var t in lista) Topicos.Add(t);
        Vazio = Topicos.Count == 0;
    });

    [RelayCommand]
    private void AlternarFormulario() => MostrarFormulario = !MostrarFormulario;

    [RelayCommand]
    private async Task PublicarAsync()
    {
        if (NovoTitulo.Trim().Length < 5 || NovoConteudo.Trim().Length < 5)
        {
            Erro = "Escreva um título e uma descrição com pelo menos 5 caracteres.";
            return;
        }
        await ExecutarAsync(async () =>
        {
            await api.CriarTopicoAsync(CursoId, new TopicoEntrada(NovoTitulo.Trim(), NovoConteudo.Trim(), null));
            NovoTitulo = NovoConteudo = "";
            MostrarFormulario = false;
        });
        if (!TemErro) await CarregarAsync();
    }

    [RelayCommand]
    private Task AbrirAsync(TopicoResumoDto topico) =>
        IrAsync("topico", new Dictionary<string, object> { ["TopicoId"] = topico.Id });
}

public partial class TopicoViewModel(ApiClient api) : BaseViewModel, IQueryAttributable
{
    public ObservableCollection<RespostaDto> Respostas { get; } = [];

    [ObservableProperty] private int topicoId;
    [ObservableProperty] private TopicoDetalheDto? topico;
    [ObservableProperty] private string novaResposta = "";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("TopicoId", out var id)) TopicoId = Convert.ToInt32(id);
    }

    public override Task AoAparecerAsync() => CarregarAsync();

    private Task CarregarAsync() => ExecutarAsync(async () => Mostrar(await api.TopicoAsync(TopicoId)));

    private void Mostrar(TopicoDetalheDto t)
    {
        Topico = t;
        Respostas.Clear();
        foreach (var r in t.Respostas) Respostas.Add(r);
    }

    [RelayCommand]
    private async Task ResponderAsync()
    {
        if (NovaResposta.Trim().Length < 2) return;
        await ExecutarAsync(async () =>
        {
            await api.ResponderAsync(TopicoId, NovaResposta.Trim());
            NovaResposta = "";
        });
        if (!TemErro) await CarregarAsync();
    }

    /// <summary>Só o autor do tópico ou o professor podem marcar; a API confere e recusa os demais.</summary>
    [RelayCommand]
    private Task MarcarSolucaoAsync(RespostaDto resposta) =>
        ExecutarAsync(async () => Mostrar(await api.MarcarSolucaoAsync(resposta.Id)));
}
