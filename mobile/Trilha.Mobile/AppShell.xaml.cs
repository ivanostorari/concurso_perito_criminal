// =====================================================================================================
// AppShell.xaml.cs — Navegação
// -----------------------------------------------------------------------------------------------------
// O QUE FAZ: o AppShell.xaml define a tela de entrada e as abas (Estudos, Catálogo, Turma*, Conta).
//   Aqui ficam as rotas das telas internas (Shell.Current.GoToAsync("aula", parametros)) e a
//   visibilidade da aba Turma, atualizada sempre que a Sessao muda. *Turma só aparece para Professor/Admin.
// QUANDO MEXER AQUI: tela interna nova → Routing.RegisterRoute("nome", typeof(NovaPage)).
// =====================================================================================================
using Trilha.Mobile.Services;
using Trilha.Mobile.Views;

namespace Trilha.Mobile;

public partial class AppShell : Shell
{
    public AppShell(Sessao sessao)
    {
        InitializeComponent();

        // Telas abertas por cima das abas
        Routing.RegisterRoute("cadastro", typeof(CadastroPage));
        Routing.RegisterRoute("esqueci-senha", typeof(EsqueciSenhaPage));
        Routing.RegisterRoute("curso", typeof(CursoPage));
        Routing.RegisterRoute("aula", typeof(AulaPage));
        Routing.RegisterRoute("materiais", typeof(MateriaisPage));
        Routing.RegisterRoute("avaliacoes", typeof(AvaliacoesPage));
        Routing.RegisterRoute("prova", typeof(ProvaPage));
        Routing.RegisterRoute("forum", typeof(ForumPage));
        Routing.RegisterRoute("topico", typeof(TopicoPage));
        Routing.RegisterRoute("certificado", typeof(CertificadoPage));

        // A aba "Turma" só aparece para professor e admin
        AtualizarAbas(sessao);
        sessao.Mudou += (_, _) => MainThread.BeginInvokeOnMainThread(() => AtualizarAbas(sessao));
    }

    private void AtualizarAbas(Sessao sessao) => AbaPainel.IsVisible = sessao.Usuario?.EhProfessor == true;
}
