// =====================================================================================================
// ProfessorEContaViewModels.cs — Aba "Turma" (painel do professor) e aba "Conta" (dados, troca de senha, sair).
// =====================================================================================================
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Mobile.Models;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

/// <summary>Painel da turma (professor/admin): indicadores, avaliações e alunos do mais atrasado ao mais adiantado.</summary>
public partial class PainelViewModel(ApiClient api) : BaseViewModel
{
    public ObservableCollection<CursoResumoDto> Cursos { get; } = [];
    public ObservableCollection<AlunoPainelDto> Alunos { get; } = [];
    public ObservableCollection<DesempenhoDto> Avaliacoes { get; } = [];

    [ObservableProperty] private CursoResumoDto? cursoSelecionado;
    [ObservableProperty] private PainelDto? painel;
    [ObservableProperty] private string focoMedioTexto = "";

    public override async Task AoAparecerAsync()
    {
        if (Cursos.Count == 0)
            await ExecutarAsync(async () =>
            {
                foreach (var c in await api.MeusCursosProfessorAsync()) Cursos.Add(c);
            });
        if (CursoSelecionado is null && Cursos.Count > 0)
            CursoSelecionado = Cursos[0];   // dispara o carregamento abaixo
        else if (CursoSelecionado is not null)
            await CarregarAsync();
    }

    partial void OnCursoSelecionadoChanged(CursoResumoDto? value) => _ = CarregarAsync();

    [RelayCommand]
    private Task CarregarAsync() => CursoSelecionado is null ? Task.CompletedTask : ExecutarAsync(async () =>
    {
        var p = await api.PainelAsync(CursoSelecionado.Id);
        Painel = p;
        Alunos.Clear();
        foreach (var a in p.Alunos) Alunos.Add(a);
        Avaliacoes.Clear();
        foreach (var q in p.Questionarios) Avaliacoes.Add(q);
        FocoMedioTexto = p.Alunos.Count == 0 ? "0" : $"{p.Alunos.Average(a => a.MinutosFoco):0}";
    });
}

public partial class ContaViewModel(Sessao sessao, ApiClient api) : BaseViewModel
{
    public AlterarSenhaParte TrocaDeSenha { get; } = new(api, sessao);

    [ObservableProperty] private string nome = "";
    [ObservableProperty] private string email = "";
    [ObservableProperty] private string papel = "";
    [ObservableProperty] private string urlApi = "";

    public override Task AoAparecerAsync()
    {
        Nome = sessao.Usuario?.Nome ?? "";
        Email = sessao.Usuario?.Email ?? "";
        Papel = sessao.Usuario?.Papel.ToString() ?? "";
        UrlApi = sessao.UrlApi;
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task SairAsync()
    {
        if (await Shell.Current.DisplayAlertAsync("Sair", "Deseja sair da sua conta neste aparelho?", "Sair", "Cancelar"))
            sessao.Encerrar(); // App.xaml.cs leva de volta à tela de entrada
    }
}
