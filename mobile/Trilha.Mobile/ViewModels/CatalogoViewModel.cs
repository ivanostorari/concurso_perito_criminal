// =====================================================================================================
// CatalogoViewModel.cs — Aba "Catálogo": cursos publicados com busca por texto.
// =====================================================================================================
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Mobile.Models;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

public partial class CatalogoViewModel(ApiClient api) : BaseViewModel
{
    public ObservableCollection<CursoResumoDto> Cursos { get; } = [];

    [ObservableProperty] private string busca = "";
    [ObservableProperty] private bool vazio;

    public override Task AoAparecerAsync() => Cursos.Count == 0 ? BuscarAsync() : Task.CompletedTask;

    [RelayCommand]
    private Task BuscarAsync() => ExecutarAsync(async () =>
    {
        var lista = await api.CatalogoAsync(Busca);
        Cursos.Clear();
        foreach (var c in lista) Cursos.Add(c);
        Vazio = Cursos.Count == 0;
    });

    [RelayCommand]
    private Task AbrirAsync(CursoResumoDto curso) =>
        IrAsync("curso", new Dictionary<string, object> { ["CursoId"] = curso.Id });
}
