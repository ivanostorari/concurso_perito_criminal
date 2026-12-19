// =====================================================================================================
// ProvaViewModel.cs — Resolução de quiz/simulado: questões, cronômetro do simulado (expira_em) e correção.
// =====================================================================================================
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Domain;
using Trilha.Mobile.Models;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

public sealed record OpcaoVM(int Indice, string Texto);

/// <summary>Uma questão na tela da prova: alternativas, escolha do aluno e, depois, a correção.</summary>
public partial class QuestaoVM(QuestaoParaAlunoDto q, int numero) : ObservableObject
{
    public int Id { get; } = q.Id;
    public string Enunciado { get; } = $"{numero}. {q.Enunciado}";
    public string Grupo { get; } = $"q{q.Id}";
    public List<OpcaoVM> Opcoes { get; } = q.Alternativas.Select((t, i) => new OpcaoVM(i, $"{(char)('A' + i)}) {t}")).ToList();

    /// <summary>Valor do RadioButton escolhido (índice da alternativa, boxed).</summary>
    [ObservableProperty] private object? escolhida;

    [ObservableProperty] private string feedback = "";
    [ObservableProperty] private bool acertou;
    [ObservableProperty] private bool corrigida;
}

public partial class ProvaViewModel : BaseViewModel, IQueryAttributable
{
    private readonly ApiClient _api;
    private readonly IDispatcherTimer _timer;
    private int _questionarioId;
    private TentativaIniciadaDto? _tentativa;
    private bool _enviando;

    public ProvaViewModel(ApiClient api)
    {
        _api = api;
        _timer = Application.Current!.Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => AtualizarTempo();
    }

    public ObservableCollection<QuestaoVM> Questoes { get; } = [];

    [ObservableProperty] private string titulo = "";
    [ObservableProperty] private string tempoTexto = "";
    [ObservableProperty] private bool temTempo;
    [ObservableProperty] private bool tempoAcabando;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmProva))]
    private bool finalizada;

    [ObservableProperty] private string notaTexto = "";
    [ObservableProperty] private string situacaoTexto = "";
    [ObservableProperty] private bool aprovado;
    [ObservableProperty] private string avisoGabarito = "";

    public bool EmProva => !Finalizada;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("QuestionarioId", out var id)) _questionarioId = Convert.ToInt32(id);
    }

    public override async Task AoAparecerAsync()
    {
        if (_tentativa is not null)
        {
            if (!Finalizada) _timer.Start();
            return;
        }
        // Inicia (ou retoma, se já houver uma aberta) a tentativa: as questões vêm SEM gabarito
        await ExecutarAsync(async () =>
        {
            _tentativa = await _api.IniciarTentativaAsync(_questionarioId);
            Titulo = _tentativa.Questionario.Titulo;
            Questoes.Clear();
            foreach (var (q, i) in _tentativa.Questoes.Select((x, n) => (x, n)))
                Questoes.Add(new QuestaoVM(q, i + 1));
            TemTempo = _tentativa.ExpiraEm is not null;
            AtualizarTempo();
            _timer.Start();
        });
    }

    public override void AoSumir() => _timer.Stop();

    private void AtualizarTempo()
    {
        if (_tentativa?.ExpiraEm is not { } expira || Finalizada) return;
        var restante = expira - DateTimeOffset.UtcNow;
        if (restante <= TimeSpan.Zero)
        {
            TempoTexto = "00:00";
            _ = EnviarAsync(); // tempo esgotado: envia o que tiver
            return;
        }
        TempoTexto = $"{(int)restante.TotalMinutes:00}:{restante.Seconds:00}";
        TempoAcabando = restante < TimeSpan.FromMinutes(2);
    }

    [RelayCommand]
    private async Task EnviarAsync()
    {
        if (_tentativa is null || _enviando || Finalizada) return;
        var emBranco = Questoes.Count(q => q.Escolhida is not int);
        var tempoAcabou = _tentativa.ExpiraEm is { } e && e <= DateTimeOffset.UtcNow;
        if (emBranco > 0 && !tempoAcabou &&
            !await Shell.Current.DisplayAlertAsync("Enviar respostas?",
                $"{emBranco} questão(ões) em branco contam como erro.", "Enviar", "Revisar"))
            return;

        _enviando = true;
        await ExecutarAsync(async () =>
        {
            var respostas = Questoes.Where(q => q.Escolhida is int).ToDictionary(q => q.Id, q => (int)q.Escolhida!);
            var r = await _api.EnviarRespostasAsync(_tentativa.TentativaId, respostas);
            _timer.Stop();
            Finalizada = true;
            Aprovado = r.Aprovado;
            NotaTexto = $"{r.Nota:0.##}";
            SituacaoTexto = r.Status == StatusTentativa.Expirada
                ? "Tempo esgotado: a tentativa foi encerrada com nota 0."
                : $"{r.Acertos} de {r.Total} acertos · {(r.Aprovado ? "aprovado(a)" : $"abaixo do mínimo ({_tentativa.Questionario.NotaMinima:0.##})")}";
            AvisoGabarito = r.Correcao.Count == 0
                ? "Gabarito oculto: ainda há tentativas neste simulado. Revise as aulas e tente de novo."
                : "";

            foreach (var c in r.Correcao)
            {
                var q = Questoes.First(x => x.Id == c.QuestaoId);
                q.Corrigida = true;
                q.Acertou = c.Acertou;
                var letra = (char)('A' + c.Correta);
                q.Feedback = (c.Acertou ? "✓ Correta. " : $"✗ Resposta certa: {letra}. ") + c.Explicacao;
            }
        });
        _enviando = false;
    }

    [RelayCommand]
    private Task VoltarAsync() => Shell.Current.GoToAsync("..");
}
