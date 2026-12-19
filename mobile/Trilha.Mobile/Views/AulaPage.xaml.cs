using Trilha.Mobile.Models;
using Trilha.Mobile.ViewModels;

namespace Trilha.Mobile.Views;

public partial class AulaPage : PaginaBase
{
    private readonly AulaViewModel _vm;

    public AulaPage(AulaViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
