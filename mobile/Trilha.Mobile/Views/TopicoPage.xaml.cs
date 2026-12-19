using Trilha.Mobile.Models;
using Trilha.Mobile.ViewModels;

namespace Trilha.Mobile.Views;

public partial class TopicoPage : PaginaBase
{
    private readonly TopicoViewModel _vm;

    public TopicoPage(TopicoViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    private void AoMarcarSolucao(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is RespostaDto resposta)
            _vm.MarcarSolucaoCommand.Execute(resposta);
    }
}
