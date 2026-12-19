// =====================================================================================================
// AvaliacoesViewModel.cs — Lista de quizzes e simulados do curso com as tentativas já feitas.
// =====================================================================================================
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Domain;
using Trilha.Mobile.Models;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

public sealed record AvaliacaoItem(QuestionarioDto Questionario, int Usadas, double? Melhor)
{
    public string Titulo => Questionario.Titulo;
    public string Detalhe => Questionario.Detalhe;
    public bool Esgotada => Usadas >= Questionario.MaxTentativas;
    public bool Aprovado => Melhor is { } n && n >= Questionario.NotaMinima;
    public string Situacao =>
        $"{Usadas} de {Questionario.MaxTentativas} tentativas" + (Melhor is { } n ? $" · melhor nota {n:0.##}" : "");
}

public partial class AvaliacoesViewModel(ApiClient api) : BaseViewModel, IQueryAttributable
{
    public ObservableCollection<AvaliacaoItem> Itens { get; } = [];

    [ObservableProperty] private int cursoId;
    [ObservableProperty] private string cursoTitulo = "";
    [ObservableProperty] private bool vazio;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("CursoId", out var id)) CursoId = Convert.ToInt32(id);
        if (query.TryGetValue("CursoTitulo", out var t)) CursoTitulo = t?.ToString() ?? "";
    }

    public override Task AoAparecerAsync() => ExecutarAsync(async () =>
    {
        var questionarios = await api.QuestionariosAsync(CursoId);
        Itens.Clear();
        foreach (var q in questionarios)
        {
            var tentativas = await api.MinhasTentativasAsync(q.Id);
            var finalizadas = tentativas.Where(t => t.Status == StatusTentativa.Finalizada).ToList();
            Itens.Add(new AvaliacaoItem(q, tentativas.Count, finalizadas.Count == 0 ? null : (double?)finalizadas.Max(t => t.Nota)));
        }
        Vazio = Itens.Count == 0;
    });

    [RelayCommand]
    private async Task AbrirAsync(AvaliacaoItem item)
    {
        if (item.Esgotada)
        {
            Erro = $"Você já usou as {item.Questionario.MaxTentativas} tentativas de “{item.Titulo}”.";
            return;
        }
        var q = item.Questionario;
        var aviso = q.TempoLimiteMinutos is { } t
            ? $"Você terá {t} minutos. O tempo começa a contar agora e a tentativa conta no limite de {q.MaxTentativas}."
            : $"A tentativa conta no limite de {q.MaxTentativas}.";
        if (await Shell.Current.DisplayAlertAsync(q.Titulo, aviso, "Começar", "Cancelar"))
            await IrAsync("prova", new Dictionary<string, object> { ["QuestionarioId"] = q.Id });
    }
}
