// =====================================================================================================
// MateriaisViewModel.cs — PDFs do curso: baixa para o cache do app e abre no leitor de PDF do aparelho.
// =====================================================================================================
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Mobile.Models;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

/// <summary>PDFs do curso: baixa para o cache do app e abre no leitor de PDF do aparelho.</summary>
public partial class MateriaisViewModel(ApiClient api) : BaseViewModel, IQueryAttributable
{
    public ObservableCollection<MaterialDto> Materiais { get; } = [];

    [ObservableProperty] private int cursoId;
    [ObservableProperty] private string cursoTitulo = "";
    [ObservableProperty] private bool vazio;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("CursoId", out var id)) CursoId = Convert.ToInt32(id);
        if (query.TryGetValue("CursoTitulo", out var t)) CursoTitulo = t?.ToString() ?? "";
    }

    public override Task AoAparecerAsync() => ExecutarAsync(async () =>
    {
        var lista = await api.MateriaisAsync(CursoId);
        Materiais.Clear();
        foreach (var m in lista) Materiais.Add(m);
        Vazio = Materiais.Count == 0;
    });

    [RelayCommand]
    private Task AbrirAsync(MaterialDto material) => ExecutarAsync(async () =>
    {
        var caminho = await api.BaixarMaterialAsync(material);
        await Launcher.Default.OpenAsync(new OpenFileRequest(material.Titulo, new ReadOnlyFile(caminho, "application/pdf")));
    });
}
