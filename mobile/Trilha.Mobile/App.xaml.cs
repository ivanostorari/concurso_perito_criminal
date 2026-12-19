// =====================================================================================================
// App.xaml.cs — Aplicação: cria a janela com o AppShell e volta para a tela de entrada quando a sessão acaba
// (botão Sair ou token expirado/derrubado por troca de senha).
// =====================================================================================================
using Trilha.Mobile.Services;

namespace Trilha.Mobile;

public partial class App : Application
{
    private readonly AppShell _shell;

    public App(AppShell shell, Sessao sessao)
    {
        InitializeComponent();
        _shell = shell;

        // Sessão encerrada (sair ou token expirado) → volta para a tela de entrada
        sessao.Mudou += (_, _) =>
        {
            if (!sessao.Logado)
                MainThread.BeginInvokeOnMainThread(async () => await Shell.Current.GoToAsync("//login"));
        };
    }

    protected override Window CreateWindow(IActivationState? activationState) => new(_shell);
}
