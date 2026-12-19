// =====================================================================================================
// TrilhaOptions.cs — Configurações da API
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Representa a seção "Trilha" do appsettings.json. Cada propriedade pode ser sobrescrita por variável
//   de ambiente com dois sublinhados, ex.: Trilha__JwtSecret, Trilha__CorsOrigens__0.
//   Equivalente às variáveis TRILHA_* da versão Python (python/app/config.py).
//
// QUANDO MEXER AQUI
//   Parâmetro novo: crie a propriedade com valor padrão seguro, ponha um exemplo no appsettings.json e
//   injete IOptions<TrilhaOptions> no serviço que precisar.
// =====================================================================================================
namespace Trilha.Api.Infra;

public sealed class TrilhaOptions
{
    public const string Secao = "Trilha";

    // ------------------------------------------------------------ Identidade
    /// <summary>Aparece no OpenAPI e no assunto/corpo dos e-mails.</summary>
    public string NomePlataforma { get; set; } = "Plataforma de Estudos para Concurso";

    // ------------------------------------------------------------ Segurança
    /// <summary>Obrigatório, ≥ 32 caracteres. Em produção use a variável Trilha__JwtSecret.</summary>
    public string JwtSecret { get; set; } = "";
    public string JwtEmissor { get; set; } = "trilha-api";
    public int JwtExpiracaoMinutos { get; set; } = 480;

    /// <summary>
    /// Sites autorizados a chamar a API pelo navegador. Em produção, coloque o domínio real.
    /// Começa vazio de propósito: o binder do .NET ACRESCENTA itens a um array já preenchido em vez de
    /// substituí-lo. Se ficar vazio, o Program.cs usa <see cref="CorsPadrao"/>.
    /// </summary>
    public string[] CorsOrigens { get; set; } = [];
    public static readonly string[] CorsPadrao = ["http://localhost:5173", "http://localhost:3000"];

    // ------------------------------------------------------------ Materiais em PDF (RN-06)
    public string PastaMateriais { get; set; } = "storage/materiais";
    public int TamanhoMaximoPdfMb { get; set; } = 20;

    // ------------------------------------------------------------ Simulados (RN-03)
    /// <summary>Folga após o tempo-limite para aceitar o envio (cobre a latência da rede).</summary>
    public int ToleranciaEnvioSegundos { get; set; } = 60;

    // ------------------------------------------------------------ Pomodoro e tempo mínimo (RN-07)
    public int PomodoroFocoMinutos { get; set; } = 25;
    public int PomodoroPausaCurtaMinutos { get; set; } = 5;
    public int PomodoroPausaLongaMinutos { get; set; } = 15;
    public int PomodoroCiclosAtePausaLonga { get; set; } = 4;
    public int MinutosMinimosPorAula { get; set; } = 20;

    // ------------------------------------------------------------ Redefinição de senha (RN-08)
    public int RedefinicaoMinutos { get; set; } = 30;
    public int RedefinicaoIntervaloSegundos { get; set; } = 60; // no máximo um e-mail por minuto por conta
    public string UrlRedefinicao { get; set; } = "http://localhost:5173/redefinir-senha?token=";

    // ------------------------------------------------------------ E-mail
    // Sem SmtpHost, as mensagens vão para a caixa de saída de desenvolvimento (memória + log)
    public string? SmtpHost { get; set; }
    public int SmtpPorta { get; set; } = 587;
    public string? SmtpUsuario { get; set; }
    public string? SmtpSenha { get; set; }
    public string SmtpRemetente { get; set; } = "nao-responda@trilha.dev";
    /// <summary>Liga GET /api/v1/auth/dev/caixa-de-saida. NUNCA em produção.</summary>
    public bool ExporCaixaDeSaida { get; set; }

    // ------------------------------------------------------------ Dados de exemplo
    /// <summary>Popula usuários e um curso de demonstração no primeiro start. Desligue em produção.</summary>
    public bool CriarDadosExemplo { get; set; } = true;

    // ------------------------------------------------------------ Limite de tentativas (força bruta e abuso)
    public int LimiteJanelaSegundos { get; set; } = 15 * 60;
    public int LimiteLoginFalhas { get; set; } = 8;       // senhas erradas por IP + e-mail na janela
    public int LimiteCadastrosPorIp { get; set; } = 10;   // contas criadas por IP na janela
    public int LimiteEsqueciPorIp { get; set; } = 10;     // pedidos de "esqueci minha senha" por IP na janela

    // ------------------------------------------------------------ Privacidade (LGPD)
    public string AvisoPrivacidadeVersao { get; set; } = "2026-11-14"; // mude ao alterar o aviso; fica em cada cadastro
    public string? ControladorNome { get; set; }       // quem responde pelo tratamento (art. 9º, III)
    public string? ContatoPrivacidade { get; set; }    // e-mail do encarregado ou canal de atendimento (art. 9º, IV)
}
