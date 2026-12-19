// =====================================================================================================
// InicioViewModel.cs — Aba "Meus estudos": cursos matriculados com progresso e minutos de foco.
// =====================================================================================================
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Mobile.Models;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

/// <summary>"Meus estudos": cursos em que o aluno está matriculado, com progresso e minutos de foco.</summary>
public partial class InicioViewModel(ApiClient api, Sessao sessao) : BaseViewModel
{
    public ObservableCollection<MatriculaDto> Matriculas { get; } = [];

    [ObservableProperty] private string saudacao = "";
    [ObservableProperty] private bool vazio;
    [ObservableProperty] private bool atualizando;

    public override Task AoAparecerAsync() => CarregarAsync();

    [RelayCommand]
    private async Task CarregarAsync()
    {
        await ExecutarAsync(async () =>
        {
            Saudacao = $"Olá, {sessao.Usuario?.Nome.Split(' ')[0]}.";
            var lista = await api.MinhasMatriculasAsync();
            Matriculas.Clear();
            foreach (var m in lista) Matriculas.Add(m);
            Vazio = Matriculas.Count == 0;
        }, mostrarOcupado: !Atualizando);
        Atualizando = false; // encerra o "puxar para atualizar" mesmo se der erro
    }

    [RelayCommand]
    private Task AbrirAsync(MatriculaDto matricula) =>
        IrAsync("curso", new Dictionary<string, object> { ["CursoId"] = matricula.Curso.Id });

    [RelayCommand]
    private Task VerCatalogoAsync() => IrAsync("//main/catalogo");
}
