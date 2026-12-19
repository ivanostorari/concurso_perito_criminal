// =====================================================================================================
// Regras.cs — Regras de negócio PURAS (RN-01 a RN-08)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Funções estáticas sem banco, sem HTTP e sem relógio implícito (quem chama passa "agora").
//   Espelho 1:1 de python/app/services/regras.py — mesmos nomes (em PascalCase), mesmas mensagens.
//   Testadas em tests/Trilha.Tests/RegrasTests.cs. O app MAUI também usa este arquivo.
//
//   | Regra | Assunto                              | Métodos                                          |
//   |-------|--------------------------------------|--------------------------------------------------|
//   | RN-01 | Progresso do curso                   | CalcularProgresso                                |
//   | RN-02 | Correção de quiz/simulado            | Corrigir                                         |
//   | RN-03 | Prazo do simulado                    | PrazoFinal, EnvioDentroDoPrazo                   |
//   | RN-04 | Quando mostrar o gabarito            | PodeRevelarGabarito                              |
//   | RN-05 | Certificado                          | PendenciasCertificado, NotaFinal, GerarCodigo... |
//   | RN-06 | Validação de PDF                     | ValidarPdf                                       |
//   | RN-07 | Pomodoro e tempo mínimo por aula     | MinutosCreditados, CicloVencido, PausaSeguinte,  |
//   |       |                                      | PendenciaEstudo                                  |
//   | RN-08 | Senhas e redefinição                 | ValidarSenha, HashToken, TokenUtilizavel         |
//
// QUANDO MEXER AQUI
//   Toda mudança de regra começa aqui + no teste. Depois replique em regras.py e test_regras.py.
// =====================================================================================================
using System.Security.Cryptography;

namespace Trilha.Domain;

public static class Regras
{
    // ================================================================= RN-01 Progresso

    /// <summary>Percentual inteiro de 0 a 100, arredondado PARA BAIXO: 99,9% não vira 100%.</summary>
    public static int CalcularProgresso(int aulasConcluidas, int totalAulas)
    {
        if (totalAulas <= 0) return 0;
        var concluidas = Math.Clamp(aulasConcluidas, 0, totalAulas);
        return concluidas * 100 / totalAulas; // divisão inteira = floor para números não negativos
    }

    // ================================================================= RN-02 Correção

    /// <summary>O mínimo de uma questão que a correção precisa conhecer.</summary>
    public sealed record QuestaoGabarito(int Id, int IndiceCorreto, string Explicacao = "");

    /// <summary>Resultado de uma questão. <c>Escolhida</c> null = deixou em branco.</summary>
    public sealed record ItemCorrecao(int QuestaoId, int? Escolhida, int Correta, bool Acertou, string Explicacao);

    public sealed record ResultadoCorrecao(int Acertos, int Total, double Nota, IReadOnlyList<ItemCorrecao> Itens);

    /// <summary>
    /// Nota = acertos ÷ total × 100, com 2 casas. Em branco conta como erro; respostas a questões que
    /// não pertencem ao questionário são ignoradas.
    /// </summary>
    public static ResultadoCorrecao Corrigir(IReadOnlyList<QuestaoGabarito> questoes, IReadOnlyDictionary<int, int> respostas)
    {
        var itens = questoes.Select(q =>
        {
            int? escolhida = respostas.TryGetValue(q.Id, out var r) ? r : null;
            return new ItemCorrecao(q.Id, escolhida, q.IndiceCorreto, escolhida == q.IndiceCorreto, q.Explicacao);
        }).ToList();

        var acertos = itens.Count(i => i.Acertou);
        var total = questoes.Count;
        // ToEven = mesmo arredondamento do round() do Python
        var nota = total == 0 ? 0 : Math.Round(acertos * 100.0 / total, 2, MidpointRounding.ToEven);
        return new ResultadoCorrecao(acertos, total, nota, itens);
    }

    // ================================================================= RN-03 Prazo do simulado

    /// <summary>Quando a tentativa vence. null = sem limite de tempo (quizzes).</summary>
    public static DateTime? PrazoFinal(DateTime iniciadaEm, int? tempoLimiteMinutos) =>
        tempoLimiteMinutos is > 0 ? iniciadaEm.AddMinutes(tempoLimiteMinutos.Value) : null;

    /// <summary>true se o envio chegou até o prazo + tolerância (a folga cobre a latência da rede).</summary>
    public static bool EnvioDentroDoPrazo(DateTime iniciadaEm, int? tempoLimiteMinutos, DateTime enviadoEm, int toleranciaSegundos)
    {
        var prazo = PrazoFinal(iniciadaEm, tempoLimiteMinutos);
        return prazo is null || enviadoEm <= prazo.Value.AddSeconds(toleranciaSegundos);
    }

    // ================================================================= RN-04 Gabarito

    /// <summary>
    /// Quiz é formativo: sempre mostra o gabarito. Simulado só mostra quando o aluno foi aprovado
    /// ou esgotou as tentativas; antes disso o gabarito viraria "cola" para a próxima tentativa.
    /// </summary>
    public static bool PodeRevelarGabarito(bool ehSimulado, bool aprovado, int tentativasUsadas, int maxTentativas) =>
        !ehSimulado || aprovado || tentativasUsadas >= maxTentativas;

    // ================================================================= RN-05 Certificado

    /// <summary>Como o aluno está numa avaliação obrigatória. <c>MelhorNota</c> null = nunca fez.</summary>
    public sealed record SituacaoQuestionario(string Titulo, double NotaMinima, double? MelhorNota);

    /// <summary>Lista vazia = elegível. Senão, um motivo legível por pendência (100% das aulas + nota mínima).</summary>
    public static IReadOnlyList<string> PendenciasCertificado(int progresso, IEnumerable<SituacaoQuestionario> obrigatorios)
    {
        var pendencias = new List<string>();
        if (progresso < 100)
            pendencias.Add($"Conclua todas as aulas (progresso atual: {progresso}%)");

        foreach (var q in obrigatorios)
        {
            if (q.MelhorNota is null)
                pendencias.Add($"Faça a avaliação '{q.Titulo}'");
            else if (q.MelhorNota < q.NotaMinima)
                pendencias.Add($"Atinja {q.NotaMinima:0.##} em '{q.Titulo}' (melhor nota: {q.MelhorNota:0.##})");
        }
        return pendencias;
    }

    /// <summary>Média simples das melhores notas nas avaliações obrigatórias (impressa no certificado).</summary>
    public static double? NotaFinal(IEnumerable<SituacaoQuestionario> obrigatorios)
    {
        var notas = obrigatorios.Where(q => q.MelhorNota is not null).Select(q => q.MelhorNota!.Value).ToList();
        return notas.Count == 0 ? null : Math.Round(notas.Average(), 2);
    }

    private const string AlfabetoCodigo = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // sem 0/O e 1/I: evita confusão

    /// <summary>Código público TRL-XXXX-XXXX (32⁸ ≈ 1,1 trilhão de combinações), com gerador criptográfico.</summary>
    public static string GerarCodigoCertificado()
    {
        var bruto = RandomNumberGenerator.GetString(AlfabetoCodigo, 8);
        return $"TRL-{bruto[..4]}-{bruto[4..]}";
    }

    // ================================================================= RN-06 Validação de PDF

    private static readonly byte[] AssinaturaPdf = "%PDF-"u8.ToArray(); // "magic bytes" de todo PDF

    /// <summary>
    /// null = arquivo aceito; senão, a mensagem de erro. Confere a extensão E a assinatura do conteúdo:
    /// renomear um .exe para .pdf não passa.
    /// </summary>
    public static string? ValidarPdf(string nomeArquivo, ReadOnlySpan<byte> primeirosBytes, long tamanho, long limiteBytes)
    {
        if (!nomeArquivo.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return "Apenas arquivos .pdf são aceitos";
        if (tamanho == 0)
            return "Arquivo vazio";
        if (tamanho > limiteBytes)
            return $"Arquivo excede o limite de {limiteBytes / (1024 * 1024)} MB";
        if (!primeirosBytes.StartsWith(AssinaturaPdf.AsSpan()))
            return "O conteúdo do arquivo não é um PDF válido";
        return null;
    }

    // ================================================================= RN-07 Pomodoro e tempo mínimo por aula

    /// <summary>
    /// Minutos inteiros de foco entre início e fim, limitados à duração do ciclo.
    /// Interrompido aos 12 min vale 12; esquecido aberto por 2 h vale só os 25 planejados.
    /// </summary>
    public static int MinutosCreditados(DateTime iniciadaEm, DateTime finalizadaEm, int duracaoPlanejada)
    {
        var segundos = Math.Clamp((finalizadaEm - iniciadaEm).TotalSeconds, 0, duracaoPlanejada * 60.0);
        return (int)(segundos / 60);
    }

    /// <summary>true se o ciclo passou do fim planejado + tolerância e deve ser fechado automaticamente.</summary>
    public static bool CicloVencido(DateTime iniciadaEm, int duracaoPlanejada, DateTime agora, int toleranciaSegundos) =>
        agora > iniciadaEm.AddMinutes(duracaoPlanejada).AddSeconds(toleranciaSegundos);

    /// <summary>Minutos da próxima pausa: longa depois do 4º, 8º, 12º... ciclo completo; curta nos demais.</summary>
    public static int PausaSeguinte(int ciclosCompletos, int curta, int longa, int ciclosAteLonga) =>
        ciclosCompletos > 0 && ciclosCompletos % ciclosAteLonga == 0 ? longa : curta;

    /// <summary>null = pode concluir a aula. Senão, a mensagem dizendo quanto falta.</summary>
    public static string? PendenciaEstudo(int minutosEstudados, int minimo) =>
        minutosEstudados >= minimo
            ? null
            : $"Estude pelo menos {minimo} min desta aula antes de concluí-la " +
              $"(registrados: {minutosEstudados} min, faltam {minimo - minutosEstudados} min). Use o cronômetro Pomodoro.";

    // ================================================================= RN-08 Senhas e redefinição

    public const int SenhaMin = 8;
    public const int SenhaMax = 128;

    /// <summary>
    /// null = senha aceita. Regras: 8 a 128 caracteres, com letra e número, sem conter o usuário do e-mail
    /// (para joao.silva@x.com, "joao.silva2026" é recusada).
    /// </summary>
    public static string? ValidarSenha(string senha, string email = "")
    {
        if (senha.Length < SenhaMin) return $"A senha precisa ter pelo menos {SenhaMin} caracteres";
        if (senha.Length > SenhaMax) return $"A senha pode ter no máximo {SenhaMax} caracteres";
        if (!senha.Any(char.IsLetter) || !senha.Any(char.IsDigit)) return "A senha precisa ter letras e números";
        var usuario = email.Split('@')[0].ToLowerInvariant();
        if (usuario.Length >= 3 && senha.ToLowerInvariant().Contains(usuario))
            return "A senha não pode conter o seu nome de usuário do e-mail";
        return null;
    }

    /// <summary>SHA-256 em hexadecimal minúsculo. O banco guarda só isto; o token existe apenas no e-mail.</summary>
    public static string HashToken(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));

    /// <summary>Um token de redefinição vale uma única vez e só até expirar.</summary>
    public static bool TokenUtilizavel(DateTime expiraEm, DateTime? usadoEm, DateTime agora) =>
        usadoEm is null && agora <= expiraEm;
}
