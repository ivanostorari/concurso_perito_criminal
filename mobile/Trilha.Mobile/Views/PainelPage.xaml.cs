using Trilha.Mobile.Models;
using Trilha.Mobile.ViewModels;

namespace Trilha.Mobile.Views;

public partial class PainelPage : PaginaBase
{
    private readonly PainelViewModel _vm;

    public PainelPage(PainelViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
