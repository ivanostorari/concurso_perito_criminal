using Trilha.Mobile.Models;
using Trilha.Mobile.ViewModels;

namespace Trilha.Mobile.Views;

public partial class CursoPage : PaginaBase
{
    private readonly CursoViewModel _vm;

    public CursoPage(CursoViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    /// <summary>Toque num item da lista: executa o comando e limpa a seleção (para poder tocar de novo).</summary>
    private void AoSelecionar(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is AulaItem item)
            _vm.AbrirAulaCommand.Execute(item);
        if (sender is CollectionView lista) lista.SelectedItem = null;
    }
}
