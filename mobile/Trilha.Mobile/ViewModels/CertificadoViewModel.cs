// =====================================================================================================
// CertificadoViewModel.cs — Emite o certificado ou mostra as pendências devolvidas pela API (RN-05).
// =====================================================================================================
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Trilha.Mobile.Models;
using Trilha.Mobile.Services;

namespace Trilha.Mobile.ViewModels;

public partial class CertificadoViewModel(ApiClient api, Sessao sessao) : BaseViewModel, IQueryAttributable
{
    [ObservableProperty] private int cursoId;
    [ObservableProperty] private string cursoTitulo = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Emitido), nameof(NaoEmitido), nameof(NotaTexto), nameof(EmitidoEmTexto))]
    private CertificadoDto? certificado;

    public bool Emitido => Certificado is not null;
    public bool NaoEmitido => Certificado is null;
    public string NotaTexto => Certificado?.NotaFinal is { } n ? $"Nota final {n:0.##}" : "";
    public string EmitidoEmTexto => Certificado is null ? "" : $"Emitido em {Certificado.EmitidoEm.ToLocalTime():dd/MM/yyyy}";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("CursoId", out var id)) CursoId = Convert.ToInt32(id);
        if (query.TryGetValue("CursoTitulo", out var t)) CursoTitulo = t?.ToString() ?? "";
    }

    /// <summary>
    /// A emissão é idempotente na API: pedir de novo devolve o mesmo código.
    /// Se faltar algo, a API responde 422 com a lista de pendências, que aparece na tela.
    /// </summary>
    [RelayCommand]
    private Task EmitirAsync() => ExecutarAsync(async () => Certificado = await api.EmitirCertificadoAsync(CursoId));

    [RelayCommand]
    private async Task CompartilharAsync()
    {
        if (Certificado is null) return;
        await Share.Default.RequestAsync(new ShareTextRequest
        {
            Title = "Certificado Trilha",
            Text = $"{Certificado.NomeAluno} concluiu “{Certificado.TituloCurso}” ({Certificado.CargaHoraria} h). " +
                   $"Código de verificação: {Certificado.Codigo} — confira em {sessao.UrlApi.TrimEnd('/')}/certificados/{Certificado.Codigo}",
        });
    }
}
