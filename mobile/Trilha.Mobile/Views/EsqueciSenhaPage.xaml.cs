using Trilha.Mobile.ViewModels;

namespace Trilha.Mobile.Views;

public partial class EsqueciSenhaPage : PaginaBase
{
    private readonly EsqueciSenhaViewModel _vm;

    public EsqueciSenhaPage(EsqueciSenhaViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
