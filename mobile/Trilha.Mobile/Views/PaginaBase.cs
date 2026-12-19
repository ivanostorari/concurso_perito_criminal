// =====================================================================================================
// PaginaBase.cs — Página-base de todas as telas do app
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Liga o ciclo de vida da tela ao ViewModel, para nenhuma página precisar repetir este código:
//     OnAppearing    → BaseViewModel.AoAparecerAsync()  (carregar dados; roda também ao VOLTAR para a tela)
//     OnDisappearing → BaseViewModel.AoSumir()          (parar timers, liberar a tela ligada...)
//
// COMO USAR NUMA TELA NOVA
//   XAML:        <v:PaginaBase xmlns:v="clr-namespace:Trilha.Mobile.Views" x:Class="..." x:DataType="vm:...">
//   Code-behind: public partial class MinhaPage : PaginaBase
//                { public MinhaPage(MeuViewModel vm) { InitializeComponent(); BindingContext = vm; } }
// =====================================================================================================
using Trilha.Mobile.ViewModels;

namespace Trilha.Mobile.Views;

public abstract class PaginaBase : ContentPage
{
    private BaseViewModel? ViewModel => BindingContext as BaseViewModel;

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        // "async void" é aceitável só em eventos de UI como este; ExecutarAsync já trata os erros
        if (ViewModel is { } vm) await vm.AoAparecerAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        ViewModel?.AoSumir();
    }
}
