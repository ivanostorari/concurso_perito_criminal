// =====================================================================================================
// RegrasTests.cs — Testes unitários das regras puras (xUnit)
// -----------------------------------------------------------------------------------------------------
// Mesmos casos de python/tests/test_regras.py: se uma regra mudar, os dois arquivos mudam juntos.
// Rodar: dotnet test
// =====================================================================================================
using System.Text;
using Trilha.Domain;
using Trilha.Infrastructure;
using static Trilha.Domain.Regras;

namespace Trilha.Tests;

/// <summary>Mesmos casos de python/tests/test_regras.py — as duas implementações precisam concordar.</summary>
public class RegrasTests
{
    [Theory]
    [InlineData(0, 4, 0)]
    [InlineData(1, 4, 25)]
    [InlineData(2, 3, 66)]
    [InlineData(3, 3, 100)]
    [InlineData(5, 3, 100)]
    [InlineData(0, 0, 0)]
    [InlineData(-1, 4, 0)]
    public void Progresso(int feitas, int total, int esperado) =>
        Assert.Equal(esperado, CalcularProgresso(feitas, total));

    [Fact]
    public void Progresso_arredonda_para_baixo_e_nao_chega_a_100_antes_da_hora() =>
        Assert.Equal(99, CalcularProgresso(999, 1000));

    [Fact]
    public void Correcao_conta_branco_como_erro_e_ignora_questao_estranha()
    {
        var gabarito = new[] { new QuestaoGabarito(1, 0), new QuestaoGabarito(2, 2), new QuestaoGabarito(3, 1) };
        var r = Corrigir(gabarito, new Dictionary<int, int> { [1] = 0, [2] = 1, [99] = 3 });

        Assert.Equal(1, r.Acertos);
        Assert.Equal(3, r.Total);
        Assert.Equal(33.33, r.Nota);
        Assert.Equal(new[] { true, false, false }, r.Itens.Select(i => i.Acertou).ToArray());
        Assert.Null(r.Itens[2].Escolhida);
    }

    [Fact]
    public void Prazo_com_tolerancia()
    {
        var inicio = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        Assert.True(EnvioDentroDoPrazo(inicio, 20, inicio.AddMinutes(20).AddSeconds(59), 60));
        Assert.False(EnvioDentroDoPrazo(inicio, 20, inicio.AddMinutes(21).AddSeconds(1), 60));
        Assert.True(EnvioDentroDoPrazo(inicio, null, inicio.AddDays(3), 60)); // quiz sem limite
    }

    [Theory]
    [InlineData(false, false, 1, 3, true)]
    [InlineData(true, false, 1, 3, false)]
    [InlineData(true, true, 1, 3, true)]
    [InlineData(true, false, 3, 3, true)]
    public void Revelar_gabarito(bool simulado, bool aprovado, int usadas, int maximo, bool esperado) =>
        Assert.Equal(esperado, PodeRevelarGabarito(simulado, aprovado, usadas, maximo));

    [Fact]
    public void Pendencias_do_certificado()
    {
        var p = PendenciasCertificado(80, [new("Simulado", 70, 60), new("Prova 2", 70, null)]);
        Assert.Equal(3, p.Count);
        Assert.Contains("80%", p[0]);
        Assert.Contains("Simulado", p[1]);
        Assert.Contains("Prova 2", p[2]);

        Assert.Empty(PendenciasCertificado(100, [new("S", 70, 70)]));
    }

    [Fact]
    public void Nota_final_e_media_das_melhores()
    {
        Assert.Equal((double?)85, NotaFinal([new("a", 70, 80), new("b", 70, 90)]));
        Assert.Null(NotaFinal([]));
    }

    [Fact]
    public void Codigo_certificado_formato()
    {
        var c = GerarCodigoCertificado();
        Assert.Equal(13, c.Length);
        Assert.StartsWith("TRL-", c);
        Assert.Equal('-', c[8]);
        Assert.DoesNotMatch("[01IO]", c);
    }

    [Theory]
    [InlineData("apostila.pdf", "%PDF-1.7", 1000L, true)]
    [InlineData("APOSTILA.PDF", "%PDF-1.4", 1000L, true)]
    [InlineData("virus.exe", "MZ", 1000L, false)]
    [InlineData("disfarcado.pdf", "MZ", 1000L, false)] // extensão certa, conteúdo errado
    [InlineData("vazio.pdf", "", 0L, false)]
    [InlineData("grande.pdf", "%PDF-1.7", 21L * 1024 * 1024, false)]
    public void Validar_pdf(string nome, string cabecalho, long tamanho, bool ok)
    {
        var erro = ValidarPdf(nome, Encoding.ASCII.GetBytes(cabecalho), tamanho, 20L * 1024 * 1024);
        Assert.Equal(ok, erro is null);
    }

    [Fact]
    public void Minutos_creditados_limita_ao_ciclo()
    {
        var inicio = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        Assert.Equal(12, MinutosCreditados(inicio, inicio.AddMinutes(12).AddSeconds(59), 25));
        Assert.Equal(25, MinutosCreditados(inicio, inicio.AddHours(2), 25));
        Assert.Equal(0, MinutosCreditados(inicio, inicio.AddMinutes(-1), 25));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 5)]
    [InlineData(3, 5)]
    [InlineData(4, 15)]
    [InlineData(5, 5)]
    [InlineData(8, 15)]
    public void Pausa_seguinte(int ciclos, int esperado) =>
        Assert.Equal(esperado, PausaSeguinte(ciclos, 5, 15, 4));

    [Fact]
    public void Pendencia_estudo()
    {
        Assert.Null(PendenciaEstudo(20, 20));
        Assert.Contains("faltam 8 min", PendenciaEstudo(12, 20));
    }

    [Theory]
    [InlineData("Trilha@2026", true)]
    [InlineData("curta1", false)]
    [InlineData("somenteletras", false)]
    [InlineData("12345678", false)]
    [InlineData("ana2026segura", false)]
    public void Validar_senha(string senha, bool ok) =>
        Assert.Equal(ok, ValidarSenha(senha, "ana@trilha.dev") is null);

    [Fact]
    public void Token_de_redefinicao()
    {
        var agora = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        Assert.True(TokenUtilizavel(agora.AddMinutes(1), null, agora));
        Assert.False(TokenUtilizavel(agora.AddSeconds(-1), null, agora));
        Assert.False(TokenUtilizavel(agora.AddMinutes(1), agora, agora));
        Assert.Equal(64, HashToken("abc").Length);
        Assert.Equal(HashToken("abc"), HashToken("abc"));
    }

    [Fact]
    public void Hash_de_senha_verifica_e_rejeita()
    {
        var hash = HashSenha.Gerar("Trilha@2026");
        Assert.StartsWith("pbkdf2_sha256$", hash);
        Assert.True(HashSenha.Verificar("Trilha@2026", hash));
        Assert.False(HashSenha.Verificar("outra", hash));
        Assert.False(HashSenha.Verificar("x", "lixo"));
    }
}
