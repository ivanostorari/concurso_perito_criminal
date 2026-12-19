// =====================================================================================================
// CursoViewModel.cs — Tela do curso: módulos e aulas (✓ nas concluídas), matrícula e atalhos para PDFs, avaliações, fórum e certificado.
// =====================================================================================================
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Domain;
using Trilha.Mobile.Models;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

public sealed record AulaItem(int Id, string Titulo, string Detalhe, bool Concluida)
{
    public string Marca => Concluida ? "✓" : "○";
}

/// <summary>Um módulo com suas aulas (CollectionView agrupada).</summary>
public sealed class ModuloGrupo(string titulo, IEnumerable<AulaItem> aulas) : List<AulaItem>(aulas)
{
    public string Titulo { get; } = titulo;
}

public partial class CursoViewModel(ApiClient api, Sessao sessao) : BaseViewModel, IQueryAttributable
{
    public ObservableCollection<ModuloGrupo> Modulos { get; } = [];

    [ObservableProperty] private int cursoId;
    [ObservableProperty] private CursoDetalheDto? curso;
    [ObservableProperty] private MatriculaDto? matricula;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PodeMatricular))]
    private bool matriculado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PodeMatricular))]
    private bool ehGestor;

    public bool PodeMatricular => !Matriculado && !EhGestor;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("CursoId", out var id)) CursoId = Convert.ToInt32(id);
    }

    // Recarrega sempre que a tela volta a aparecer: a aula pode ter sido concluída
    public override Task AoAparecerAsync() => CarregarAsync();

    private Task CarregarAsync() => ExecutarAsync(async () =>
    {
        Curso = await api.CursoAsync(CursoId);
        var usuario = sessao.Usuario!;
        EhGestor = usuario.Papel == Papel.Admin || Curso.ProfessorId == usuario.Id;
        Matricula = EhGestor ? null : (await api.MinhasMatriculasAsync()).FirstOrDefault(m => m.Curso.Id == CursoId);
        Matriculado = Matricula is not null;

        var feitas = Matricula?.AulasConcluidasIds.ToHashSet() ?? new HashSet<int>();
        Modulos.Clear();
        foreach (var (m, i) in Curso.Modulos.OrderBy(x => x.Ordem).Select((x, n) => (x, n)))
            Modulos.Add(new ModuloGrupo($"Módulo {i + 1} · {m.Titulo}",
                m.Aulas.OrderBy(a => a.Ordem).Select(a => new AulaItem(
                    a.Id, a.Titulo, $"{(a.Tipo == TipoAula.Video ? "Vídeo" : "Texto")} · {a.DuracaoMinutos} min", feitas.Contains(a.Id)))));
    });

    [RelayCommand]
    private async Task MatricularAsync()
    {
        await ExecutarAsync(async () =>
        {
            await api.MatricularAsync(CursoId);
            await AvisarAsync("Matrícula confirmada", "Boa trilha! Cada aula pede pelo menos 20 min de foco no Pomodoro.");
        });
        if (!TemErro) await CarregarAsync();
    }

    [RelayCommand]
    private async Task AbrirAulaAsync(AulaItem aula)
    {
        if (!Matriculado && !EhGestor)
        {
            Erro = "Matricule-se para acessar as aulas.";
            return;
        }
        await IrAsync("aula", new Dictionary<string, object> { ["AulaId"] = aula.Id, ["Concluida"] = aula.Concluida });
    }

    [RelayCommand]
    private Task AbrirSecaoAsync(string rota) =>
        IrAsync(rota, new Dictionary<string, object> { ["CursoId"] = CursoId, ["CursoTitulo"] = Curso?.Titulo ?? "" });
}
