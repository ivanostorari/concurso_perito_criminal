// =====================================================================================================
// MauiProgram.cs — Ponto de entrada do app (Android e iOS)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ: registra os serviços na injeção de dependência.
//   Singleton (um para o app todo): Sessao, HttpClient, ApiClient, AppShell.
//   Transient (um novo a cada navegação): cada Page e o seu ViewModel.
// QUANDO MEXER AQUI: tela nova → AddTransient<NovaPage>().AddTransient<NovaViewModel>() e a rota no AppShell.
// =====================================================================================================
using Microsoft.Extensions.Logging;
using Trilha.Mobile.Services;
using Trilha.Mobile.ViewModels;
using Trilha.Mobile.Views;

namespace Trilha.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        // Infraestrutura
        builder.Services.AddSingleton<Sessao>();
        builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(20) });
        builder.Services.AddSingleton<ApiClient>();
        builder.Services.AddSingleton<AppShell>();

        // Telas e ViewModels (transientes: cada navegação abre uma tela nova)
        builder.Services.AddTransient<LoginPage>().AddTransient<LoginViewModel>();
        builder.Services.AddTransient<CadastroPage>().AddTransient<CadastroViewModel>();
        builder.Services.AddTransient<EsqueciSenhaPage>().AddTransient<EsqueciSenhaViewModel>();
        builder.Services.AddTransient<InicioPage>().AddTransient<InicioViewModel>();
        builder.Services.AddTransient<CatalogoPage>().AddTransient<CatalogoViewModel>();
        builder.Services.AddTransient<CursoPage>().AddTransient<CursoViewModel>();
        builder.Services.AddTransient<AulaPage>().AddTransient<AulaViewModel>();
        builder.Services.AddTransient<MateriaisPage>().AddTransient<MateriaisViewModel>();
        builder.Services.AddTransient<AvaliacoesPage>().AddTransient<AvaliacoesViewModel>();
        builder.Services.AddTransient<ProvaPage>().AddTransient<ProvaViewModel>();
        builder.Services.AddTransient<ForumPage>().AddTransient<ForumViewModel>();
        builder.Services.AddTransient<TopicoPage>().AddTransient<TopicoViewModel>();
        builder.Services.AddTransient<CertificadoPage>().AddTransient<CertificadoViewModel>();
        builder.Services.AddTransient<PainelPage>().AddTransient<PainelViewModel>();
        builder.Services.AddTransient<ContaPage>().AddTransient<ContaViewModel>();

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
