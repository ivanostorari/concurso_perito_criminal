using Trilha.Mobile.Models;
using Trilha.Mobile.ViewModels;

namespace Trilha.Mobile.Views;

public partial class CertificadoPage : PaginaBase
{
    private readonly CertificadoViewModel _vm;

    public CertificadoPage(CertificadoViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }
}
