// =====================================================================================================
// Sessao.cs — Usuário logado e endereço da API
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ: guarda o token no SecureStorage (Keystore no Android, Keychain no iOS) e o endereço da API nas
//   Preferences. Dispara o evento Mudou ao entrar/sair, e o AppShell troca as abas.
// =====================================================================================================
using System.Text.Json;
using Trilha.Mobile.Models;

namespace Trilha.Mobile.Services;

/// <summary>
/// Usuário logado e endereço da API. O token fica no SecureStorage
/// (Keystore no Android, Keychain no iOS); o endereço, nas Preferences.
/// </summary>
public sealed class Sessao
{
    private const string ChaveToken = "trilha_token";
    private const string ChaveUsuario = "trilha_usuario";
    private const string ChaveUrl = "trilha_api_url";

    public string? Token { get; private set; }
    public UsuarioDto? Usuario { get; private set; }

    public event EventHandler? Mudou;

    /// <summary>
    /// No emulador Android, 10.0.2.2 é o "localhost" do computador; no simulador iOS, localhost funciona direto.
    /// Porta 8000 = API Python; para a API C#, use 5080.
    /// </summary>
    public static string UrlPadrao =>
        DeviceInfo.Platform == DevicePlatform.Android ? "http://10.0.2.2:8000/api/v1" : "http://localhost:8000/api/v1";

    public string UrlApi
    {
        get => Preferences.Default.Get(ChaveUrl, UrlPadrao);
        set => Preferences.Default.Set(ChaveUrl, string.IsNullOrWhiteSpace(value) ? UrlPadrao : value.Trim());
    }

    public bool Logado => Token is not null && Usuario is not null;

    public async Task SalvarAsync(TokenDto token)
    {
        Token = token.AccessToken;
        Usuario = token.Usuario;
        await SecureStorage.Default.SetAsync(ChaveToken, token.AccessToken);
        Preferences.Default.Set(ChaveUsuario, JsonSerializer.Serialize(token.Usuario, ApiClient.Json));
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Recupera a sessão salva ao abrir o app. Devolve false se não houver.</summary>
    public async Task<bool> RestaurarAsync()
    {
        try
        {
            Token = await SecureStorage.Default.GetAsync(ChaveToken);
            var json = Preferences.Default.Get<string?>(ChaveUsuario, null);
            Usuario = json is null ? null : JsonSerializer.Deserialize<UsuarioDto>(json, ApiClient.Json);
        }
        catch (Exception)
        {
            Token = null;
            Usuario = null;
        }
        return Logado;
    }

    public void Encerrar()
    {
        Token = null;
        Usuario = null;
        SecureStorage.Default.Remove(ChaveToken);
        Preferences.Default.Remove(ChaveUsuario);
        Mudou?.Invoke(this, EventArgs.Empty);
    }
}
