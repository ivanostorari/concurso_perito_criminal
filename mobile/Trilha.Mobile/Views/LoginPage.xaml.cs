using Trilha.Mobile.Models;
using Trilha.Mobile.ViewModels;

namespace Trilha.Mobile.Views;

public partial class LoginPage : PaginaBase
{
    private readonly LoginViewModel _vm;

    public LoginPage(LoginViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
