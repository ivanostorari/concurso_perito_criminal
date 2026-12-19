using Trilha.Mobile.Models;
using Trilha.Mobile.ViewModels;

namespace Trilha.Mobile.Views;

public partial class ProvaPage : PaginaBase
{
    private readonly ProvaViewModel _vm;

    public ProvaPage(ProvaViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
