// =====================================================================================================
// AulaViewModel.cs — Tela da aula com o cronômetro Pomodoro (RN-07)
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ
//   Fases: Pronto → Foco (25 min) → Pausa (5 ou 15 min) → Pronto...
//   O SERVIDOR grava início e fim do ciclo e decide quantos minutos valem; o app só desenha a contagem
//   regressiva a partir do termina_em recebido. Por isso o tempo continua certo com o app em segundo plano.
//   O botão "Concluir" só libera quando a API diz pode_concluir (20 min de foco na aula).
//   Durante o foco a tela fica ligada; o celular vibra no fim do foco e da pausa.
// =====================================================================================================
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Domain;
using Trilha.Mobile.Models;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

public enum FasePomodoro { Pronto, Foco, Pausa }

/// <summary>
/// Aula + cronômetro Pomodoro (RN-07). O servidor marca início e fim de cada ciclo e decide
/// quantos minutos valem; o app só mostra a contagem regressiva a partir do "termina_em" recebido.
/// Assim o cronômetro continua certo mesmo se o app for para segundo plano ou for fechado.
/// </summary>
public partial class AulaViewModel : BaseViewModel, IQueryAttributable
{
    /// <summary>Ciclos de foco até a pausa longa. Igual a PomodoroCiclosAtePausaLonga das APIs (padrão 4).</summary>
    private const int CiclosPorSerie = 4;

    private readonly ApiClient _api;
    private readonly IDispatcherTimer _timer;

    private DateTimeOffset _inicioFase;  // início da fase atual (foco ou pausa)
    private DateTimeOffset _fimFase;     // fim previsto: no foco vem do servidor (termina_em)
    private int? _sessaoId;              // ciclo aberto no servidor, se houver
    private bool _finalizando;           // evita finalizar duas vezes quando o timer chega a zero

    public AulaViewModel(ApiClient api)
    {
        _api = api;
        _timer = Application.Current!.Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1); // só redesenha o relógio; quem mede o tempo é o servidor
        _timer.Tick += (_, _) => Atualizar();
    }

    [ObservableProperty] private int aulaId;
    [ObservableProperty] private AulaDetalheDto? aula;
    [ObservableProperty] private EstadoEstudoDto? estado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PodeConcluir))]
    private bool concluida;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmFoco), nameof(EmPausa), nameof(Pronto), nameof(FaseTexto))]
    private FasePomodoro fase = FasePomodoro.Pronto;

    [ObservableProperty] private string tempoTexto = "25:00";
    [ObservableProperty] private double progressoFase;
    [ObservableProperty] private string minutosTexto = "";
    [ObservableProperty] private double progressoMinimo;
    [ObservableProperty] private string ciclosTexto = "";
    [ObservableProperty] private string dica = "";

    public bool EmFoco => Fase == FasePomodoro.Foco;
    public bool EmPausa => Fase == FasePomodoro.Pausa;
    public bool Pronto => Fase == FasePomodoro.Pronto;
    public string FaseTexto => Fase switch { FasePomodoro.Foco => "FOCO", FasePomodoro.Pausa => "PAUSA", _ => "PRONTO" };

    public bool EhVideo => Aula?.Tipo == TipoAula.Video;
    public bool EhTexto => Aula?.Tipo == TipoAula.Texto;
    public bool PodeConcluir => !Concluida && Estado?.PodeConcluir == true;
    public bool MostrarBloqueio => !Concluida && Estado is { PodeConcluir: false };
    public string TextoBloqueio => Estado is null ? "" : $"Concluir · faltam {Estado.FaltamMinutos} min de foco";

    partial void OnAulaChanged(AulaDetalheDto? value)
    {
        OnPropertyChanged(nameof(EhVideo));
        OnPropertyChanged(nameof(EhTexto));
    }

    partial void OnEstadoChanged(EstadoEstudoDto? value)
    {
        OnPropertyChanged(nameof(PodeConcluir));
        OnPropertyChanged(nameof(MostrarBloqueio));
        OnPropertyChanged(nameof(TextoBloqueio));
    }

    partial void OnConcluidaChanged(bool value) => OnPropertyChanged(nameof(MostrarBloqueio));

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("AulaId", out var id)) AulaId = Convert.ToInt32(id);
        if (query.TryGetValue("Concluida", out var c)) Concluida = c is true;
    }

    public override Task AoAparecerAsync() => ExecutarAsync(async () =>
    {
        Aula ??= await _api.AulaAsync(AulaId);
        AplicarEstado(await _api.EstudoAsync(AulaId));
        _timer.Start();
    });

    public override void AoSumir()
    {
        _timer.Stop();
        DefinirTelaLigada(false);
    }

    // ---------------------------------------------------------------- Comandos
    [RelayCommand]
    private Task IniciarFocoAsync() => ExecutarAsync(async () =>
    {
        AplicarEstado(await _api.IniciarPomodoroAsync(AulaId));
        Dica = "Celular no silencioso, uma aba só. Bom foco!";
    });

    [RelayCommand]
    private Task EncerrarCicloAsync() => FinalizarCicloAsync(completo: false);

    [RelayCommand]
    private void PularPausa()
    {
        Fase = FasePomodoro.Pronto;
        Dica = "Pronto para o próximo ciclo.";
        Atualizar();
    }

    [RelayCommand]
    private Task ConcluirAsync() => ExecutarAsync(async () =>
    {
        var m = await _api.ConcluirAulaAsync(AulaId);
        Concluida = true;
        await AvisarAsync("Aula concluída", $"Progresso no curso: {m.Progresso}%.");
    });

    [RelayCommand]
    private async Task AbrirVideoAsync()
    {
        if (Aula?.VideoUrl is { } url)
            await Browser.Default.OpenAsync(url, BrowserLaunchMode.SystemPreferred);
    }

    // ---------------------------------------------------------------- Cronômetro
    private void AplicarEstado(EstadoEstudoDto e)
    {
        Estado = e;
        if (e.SessaoAberta is { } s)
        {
            _sessaoId = s.Id;
            _inicioFase = s.IniciadaEm;
            _fimFase = s.TerminaEm;
            Fase = FasePomodoro.Foco;
            DefinirTelaLigada(true);
        }
        else if (Fase == FasePomodoro.Foco)
        {
            Fase = FasePomodoro.Pronto;
            _sessaoId = null;
            DefinirTelaLigada(false);
        }
        Atualizar();
    }

    private async Task FinalizarCicloAsync(bool completo)
    {
        if (_sessaoId is not { } id || _finalizando) return;
        _finalizando = true;
        var antes = Estado?.MinutosEstudados ?? 0;
        await ExecutarAsync(async () =>
        {
            var e = await _api.FinalizarPomodoroAsync(id);
            _sessaoId = null;
            Estado = e;
            DefinirTelaLigada(false);
            Vibrar();
            var ganho = e.MinutosEstudados - antes;
            if (completo)
            {
                Fase = FasePomodoro.Pausa;
                _inicioFase = DateTimeOffset.UtcNow;
                _fimFase = _inicioFase.AddMinutes(e.ProximaPausaMinutos);
                Dica = $"+{ganho} min registrados. Pausa de {e.ProximaPausaMinutos} min: levante, beba água, descanse a vista.";
            }
            else
            {
                Fase = FasePomodoro.Pronto;
                Dica = $"Ciclo interrompido: +{ganho} min registrados.";
            }
        }, mostrarOcupado: false);
        if (TemErro)
        {
            // Ex.: o servidor já encerrou o ciclo. Volta ao estado que ele conhece, sem insistir a cada segundo.
            _sessaoId = null;
            Fase = FasePomodoro.Pronto;
            DefinirTelaLigada(false);
            try { Estado = await _api.EstudoAsync(AulaId); } catch (Exception) { }
        }
        _finalizando = false;
        Atualizar();
    }

    private void Atualizar()
    {
        var e = Estado;
        if (e is null) return;
        var agora = DateTimeOffset.UtcNow;
        var minutosAoVivo = e.MinutosEstudados;

        switch (Fase)
        {
            case FasePomodoro.Pronto:
                TempoTexto = $"{e.FocoMinutos:00}:00";
                ProgressoFase = 0;
                break;

            case FasePomodoro.Foco or FasePomodoro.Pausa:
                var restante = _fimFase - agora;
                if (restante <= TimeSpan.Zero)
                {
                    if (Fase == FasePomodoro.Foco)
                        _ = FinalizarCicloAsync(completo: true);
                    else
                    {
                        Fase = FasePomodoro.Pronto;
                        Vibrar();
                        Dica = "Pausa encerrada. Pronto para o próximo ciclo?";
                    }
                    restante = TimeSpan.Zero;
                }
                var total = (_fimFase - _inicioFase).TotalSeconds;
                TempoTexto = $"{(int)restante.TotalMinutes:00}:{restante.Seconds:00}";
                ProgressoFase = total <= 0 ? 0 : Math.Clamp(1 - restante.TotalSeconds / total, 0, 1);
                if (Fase == FasePomodoro.Foco)
                    // Mesma regra do servidor (Trilha.Domain.Regras), só para mostrar a prévia ao vivo
                    minutosAoVivo += Regras.MinutosCreditados(_inicioFase.UtcDateTime, agora.UtcDateTime, e.FocoMinutos);
                break;
        }

        MinutosTexto = $"{minutosAoVivo} de {e.MinimoMinutos} min de foco";
        ProgressoMinimo = e.MinimoMinutos <= 0 ? 1 : Math.Min(1, minutosAoVivo / (double)e.MinimoMinutos);
        // Bolinhas da série atual: ●●○○ = 2 de 4 ciclos até a pausa longa
        var naSerie = e.CiclosCompletos > 0 && e.CiclosCompletos % CiclosPorSerie == 0
            ? CiclosPorSerie
            : e.CiclosCompletos % CiclosPorSerie;
        CiclosTexto = $"{new string('●', naSerie)}{new string('○', CiclosPorSerie - naSerie)}  {e.CiclosCompletos} ciclo(s) completo(s)";
    }

    private static void Vibrar()
    {
        try { Vibration.Default.Vibrate(TimeSpan.FromMilliseconds(600)); }
        catch (FeatureNotSupportedException) { }
    }

    private static void DefinirTelaLigada(bool ligada)
    {
        try { DeviceDisplay.Current.KeepScreenOn = ligada; }
        catch (FeatureNotSupportedException) { }
    }
}
