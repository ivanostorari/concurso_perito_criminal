// =====================================================================================================
// LoginViewModel.cs — Tela de entrada: e-mail, senha, endereço do servidor e links para cadastro/esqueci a senha.
// =====================================================================================================
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

public partial class LoginViewModel(ApiClient api, Sessao sessao) : BaseViewModel
{
    [ObservableProperty] private string email = "";
    [ObservableProperty] private string senha = "";
    [ObservableProperty] private string urlApi = sessao.UrlApi;
    [ObservableProperty] private bool mostrarServidor;

    private bool _verificouSessao;

    public override async Task AoAparecerAsync()
    {
        UrlApi = sessao.UrlApi;
        if (_verificouSessao) return;
        _verificouSessao = true;
        if (await sessao.RestaurarAsync())
            await IrParaInicioAsync();
    }

    [RelayCommand]
    private Task EntrarAsync() => ExecutarAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Senha))
        {
            Erro = "Informe e-mail e senha.";
            return;
        }
        sessao.UrlApi = UrlApi;
        var token = await api.LoginAsync(Email.Trim(), Senha);
        await sessao.SalvarAsync(token);
        Senha = "";
        await IrParaInicioAsync();
    });

    [RelayCommand]
    private Task CriarContaAsync() => IrAsync("cadastro");

    [RelayCommand]
    private Task EsqueciSenhaAsync() => IrAsync("esqueci-senha", new Dictionary<string, object> { ["Email"] = Email });

    [RelayCommand]
    private void AlternarServidor() => MostrarServidor = !MostrarServidor;

    private Task IrParaInicioAsync() =>
        IrAsync(sessao.Usuario?.EhProfessor == true ? "//main/painel" : "//main/estudos");
}
