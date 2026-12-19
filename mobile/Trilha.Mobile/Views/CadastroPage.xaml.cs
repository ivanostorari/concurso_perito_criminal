using Trilha.Mobile.ViewModels;

namespace Trilha.Mobile.Views;

public partial class CadastroPage : PaginaBase
{
    private readonly CadastroViewModel _vm;

    public CadastroPage(CadastroViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
