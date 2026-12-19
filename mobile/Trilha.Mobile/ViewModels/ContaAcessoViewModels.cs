// =====================================================================================================
// ContaAcessoViewModels.cs — Cadastro, "Esqueci minha senha" (pedir código e criar nova senha) e troca de senha logado.
// =====================================================================================================
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Domain;
using Trilha.Mobile.Models;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

/// <summary>Criação de conta. A API valida a senha (RN-08) e devolve o token já logado.</summary>
public partial class CadastroViewModel(ApiClient api, Sessao sessao) : BaseViewModel
{
    [ObservableProperty] private string nome = "";
    [ObservableProperty] private string email = "";
    [ObservableProperty] private string senha = "";
    [ObservableProperty] private string confirmacao = "";
    [ObservableProperty] private bool souProfessor;

    // Mesma regra do servidor, para avisar antes de enviar
    public string? AvisoSenha => string.IsNullOrEmpty(Senha) ? null : Regras.ValidarSenha(Senha, Email);
    partial void OnSenhaChanged(string value) => OnPropertyChanged(nameof(AvisoSenha));
    partial void OnEmailChanged(string value) => OnPropertyChanged(nameof(AvisoSenha));

    [RelayCommand]
    private Task CriarAsync() => ExecutarAsync(async () =>
    {
        if (Nome.Trim().Length < 2 || string.IsNullOrWhiteSpace(Email))
        {
            Erro = "Informe seu nome e e-mail.";
            return;
        }
        if (Regras.ValidarSenha(Senha, Email) is { } erroSenha)
        {
            Erro = erroSenha;
            return;
        }
        if (Senha != Confirmacao)
        {
            Erro = "A confirmação não confere com a senha.";
            return;
        }
        var token = await api.RegistrarAsync(new RegistroEntrada(Nome.Trim(), Email.Trim(), Senha, SouProfessor ? Papel.Professor : Papel.Aluno));
        await sessao.SalvarAsync(token);
        Senha = Confirmacao = "";
        await IrAsync(token.Usuario.EhProfessor ? "//main/painel" : "//main/catalogo");
    });
}

/// <summary>
/// "Esqueci minha senha" em duas etapas: pedir o e-mail com o código e, depois, colar o código e criar a nova senha.
/// </summary>
public partial class EsqueciSenhaViewModel(ApiClient api) : BaseViewModel, IQueryAttributable
{
    [ObservableProperty] private string email = "";
    [ObservableProperty] private string codigo = "";
    [ObservableProperty] private string novaSenha = "";
    [ObservableProperty] private string confirmacao = "";
    [ObservableProperty] private string mensagem = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PedindoCodigo))]
    private bool codigoEnviado;

    public bool PedindoCodigo => !CodigoEnviado;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Email", out var e)) Email = e?.ToString() ?? "";
    }

    [RelayCommand]
    private Task EnviarCodigoAsync() => ExecutarAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(Email))
        {
            Erro = "Informe o e-mail da sua conta.";
            return;
        }
        Mensagem = (await api.EsqueciSenhaAsync(Email.Trim())).Mensagem;
        CodigoEnviado = true;
    });

    [RelayCommand]
    private void JaTenhoCodigo() => CodigoEnviado = true;

    [RelayCommand]
    private Task RedefinirAsync() => ExecutarAsync(async () =>
    {
        if (Regras.ValidarSenha(NovaSenha, Email) is { } erroSenha)
        {
            Erro = erroSenha;
            return;
        }
        if (NovaSenha != Confirmacao)
        {
            Erro = "A confirmação não confere com a nova senha.";
            return;
        }
        var r = await api.RedefinirSenhaAsync(Codigo.Trim(), NovaSenha);
        await AvisarAsync("Pronto", r.Mensagem);
        await Shell.Current.GoToAsync("..");
    });
}

/// <summary>Troca de senha estando logado (na aba Conta).</summary>
public partial class AlterarSenhaParte(ApiClient api, Sessao sessao) : ObservableObject
{
    [ObservableProperty] private string senhaAtual = "";
    [ObservableProperty] private string novaSenha = "";
    [ObservableProperty] private string? resultado;
    [ObservableProperty] private bool sucesso;

    [RelayCommand]
    private async Task AlterarAsync()
    {
        Sucesso = false;
        if (Regras.ValidarSenha(NovaSenha, sessao.Usuario?.Email ?? "") is { } erroSenha)
        {
            Resultado = erroSenha;
            return;
        }
        try
        {
            var token = await api.AlterarSenhaAsync(SenhaAtual, NovaSenha);
            await sessao.SalvarAsync(token); // o token antigo foi invalidado no servidor
            SenhaAtual = NovaSenha = "";
            Sucesso = true;
            Resultado = "Senha alterada. Outros aparelhos conectados precisarão entrar de novo.";
        }
        catch (ApiException ex)
        {
            Resultado = ex.Message;
        }
        catch (HttpRequestException)
        {
            Resultado = "Não foi possível falar com o servidor.";
        }
    }
}
