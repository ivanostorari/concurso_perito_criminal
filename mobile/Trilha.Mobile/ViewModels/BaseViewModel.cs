// =====================================================================================================
// BaseViewModel.cs — Base de todos os ViewModels (MVVM com CommunityToolkit.Mvvm)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Ocupado/Livre e Erro/TemErro → a tela mostra carregando e mensagens sem código extra.
//   ExecutarAsync(acao)          → roda a ação, trata ApiException, falta de internet e timeout.
//   AoAparecerAsync / AoSumir    → chamados pela PaginaBase quando a tela aparece/some.
//   [ObservableProperty] gera a propriedade pública (campo "ocupado" → propriedade "Ocupado").
// =====================================================================================================
using CommunityToolkit.Mvvm.ComponentModel;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

public abstract partial class BaseViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Livre))]
    private bool ocupado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TemErro))]
    private string? erro;

    public bool Livre => !Ocupado;

    /// <summary>Chamado pela página em OnAppearing (inclusive ao voltar de outra tela).</summary>
    public virtual Task AoAparecerAsync() => Task.CompletedTask;

    /// <summary>Chamado pela página em OnDisappearing.</summary>
    public virtual void AoSumir() { }
    public bool TemErro => !string.IsNullOrEmpty(Erro);

    /// <summary>Roda uma ação da tela mostrando carregamento e transformando falhas em mensagem legível.</summary>
    protected async Task ExecutarAsync(Func<Task> acao, bool mostrarOcupado = true)
    {
        if (mostrarOcupado && Ocupado) return;
        if (mostrarOcupado) Ocupado = true;
        Erro = null;
        try
        {
            await acao();
        }
        catch (ApiException ex)
        {
            Erro = ex.Message;
        }
        catch (HttpRequestException)
        {
            Erro = "Não foi possível falar com o servidor. Confira a internet e o endereço da API na tela de entrada.";
        }
        catch (TaskCanceledException)
        {
            Erro = "O servidor demorou para responder. Tente de novo.";
        }
        finally
        {
            if (mostrarOcupado) Ocupado = false;
        }
    }

    protected static Task IrAsync(string rota, IDictionary<string, object>? parametros = null) =>
        parametros is null ? Shell.Current.GoToAsync(rota) : Shell.Current.GoToAsync(rota, parametros);

    protected static Task AvisarAsync(string titulo, string mensagem) =>
        Shell.Current.DisplayAlertAsync(titulo, mensagem, "OK");
}
