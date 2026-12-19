using Trilha.Mobile.Models;
using Trilha.Mobile.ViewModels;

namespace Trilha.Mobile.Views;

public partial class ContaPage : PaginaBase
{
    private readonly ContaViewModel _vm;

    public ContaPage(ContaViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
