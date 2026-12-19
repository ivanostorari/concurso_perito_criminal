// =====================================================================================================
// HashSenha.cs — Hash de senha (PBKDF2-SHA256)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Gera e confere o hash gravado em usuarios.senha_hash. A senha em si nunca é gravada.
//   Formato: pbkdf2_sha256$<iterações>$<salt base64>$<hash base64> — o MESMO de python/app/security.py,
//   então as duas APIs podem usar o mesmo banco. As iterações ficam no próprio hash: dá para aumentá-las
//   no futuro sem invalidar senhas antigas.
//
// QUANDO MEXER AQUI
//   Raramente. Se aumentar Iteracoes, faça o mesmo no Python (ITERACOES em security.py).
// =====================================================================================================
using System.Security.Cryptography;
using System.Text;

namespace Trilha.Infrastructure;

public static class HashSenha
{
    private const string Algoritmo = "pbkdf2_sha256";
    private const int Iteracoes = 210_000; // recomendação OWASP para PBKDF2-HMAC-SHA256
    private const int TamanhoSalt = 16;
    private const int TamanhoHash = 32;

    /// <summary>Gera o hash com salt aleatório (duas chamadas com a mesma senha dão hashes diferentes).</summary>
    public static string Gerar(string senha)
    {
        var salt = RandomNumberGenerator.GetBytes(TamanhoSalt);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(senha), salt, Iteracoes, HashAlgorithmName.SHA256, TamanhoHash);
        return $"{Algoritmo}${Iteracoes}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    /// <summary>true se a senha corresponde ao hash. Nunca lança exceção: hash corrompido = false.</summary>
    public static bool Verificar(string senha, string senhaHash)
    {
        var partes = senhaHash.Split('$');
        if (partes.Length != 4 || partes[0] != Algoritmo || !int.TryParse(partes[1], out var iteracoes))
            return false;
        try
        {
            var salt = Convert.FromBase64String(partes[2]);
            var esperado = Convert.FromBase64String(partes[3]);
            var calculado = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(senha), salt, iteracoes, HashAlgorithmName.SHA256, esperado.Length);
            // FixedTimeEquals leva o mesmo tempo acertando ou errando: não vaza informação pelo tempo de resposta
            return CryptographicOperations.FixedTimeEquals(calculado, esperado);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
