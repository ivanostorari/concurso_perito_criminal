# Plataforma de Estudos para Concurso — App Android e iOS (.NET MAUI)

Um único projeto em C# gera os dois aplicativos. Ele consome a API Trilha (versão C# ou Python, o contrato é o mesmo)
e reaproveita o projeto `Trilha.Domain` da API C#: enums e regras de negócio, como o cálculo de minutos do Pomodoro.

## O que o app faz

| Perfil | Telas |
|---|---|
| Todos | Entrar · Criar conta · Esqueci minha senha (pedir código e criar nova senha) · Alterar senha na aba Conta |
| Aluno | Meus estudos (progresso e minutos de foco) · Catálogo com busca · Curso (módulos e aulas com ✓) · Aula com **cronômetro Pomodoro** · Materiais em PDF · Quizzes e simulados com tempo · Fórum · Certificado |
| Professor | Tudo acima nos próprios cursos + aba **Turma** (painel com indicadores, avaliações e alunos do mais atrasado ao mais adiantado) |

**Pomodoro (RN-07):** 25 min de foco, pausa de 5 min e pausa longa de 15 min a cada 4 ciclos. A aula só pode ser
concluída com 20 min de foco registrados. O servidor grava início e fim de cada ciclo; o app só faz a contagem
regressiva a partir do `termina_em` que recebe. Por isso o tempo continua certo se o app for para segundo plano ou
for fechado. Durante o foco a tela fica ligada, e o celular vibra no fim do ciclo e da pausa.

## Pré-requisitos

- .NET SDK 10 e o workload MAUI: `dotnet workload install maui`
- **Android:** Android SDK (vem com o Android Studio ou o Visual Studio) e um emulador ou celular com depuração USB
- **iOS:** um Mac com Xcode. No Windows, o Visual Studio compila para iOS pareando com um Mac na rede.
- A API Trilha rodando (`../python` ou `../dotnet`)

## Rodando

```bash
# 1) suba a API (exemplo com a versão Python, porta 8000)
cd ../python && uvicorn app.main:app --host 0.0.0.0 --port 8000

# 2) rode o app
cd ../mobile
dotnet build Trilha.Mobile/Trilha.Mobile.csproj -t:Run -f net10.0-android   # emulador/celular Android
dotnet build Trilha.Mobile/Trilha.Mobile.csproj -t:Run -f net10.0-ios       # simulador iOS (no Mac)
```

Ou abra `Trilha.Mobile.sln` no Visual Studio 2022+ / Rider, escolha o destino (Android ou iOS) e aperte F5.

**Endereço da API** (botão "Endereço do servidor" na tela de entrada):

| Onde o app roda | Endereço |
|---|---|
| Emulador Android | `http://10.0.2.2:8000/api/v1` (Python) ou `http://10.0.2.2:5080/api/v1` (C#) |
| Simulador iOS | `http://localhost:8000/api/v1` |
| Celular de verdade | `http://<IP do computador na rede Wi-Fi>:8000/api/v1` — suba a API com `--host 0.0.0.0` |

Crie sua conta pelo próprio app. Com os dados de exemplo da API ligados, também existem `ana@trilha.dev` e `prof@trilha.dev` (senha `Trilha@2026`).

## Estrutura (MVVM)

```
Trilha.Mobile/
├── MauiProgram.cs          # Injeção de dependência (páginas, ViewModels, ApiClient, Sessao)
├── AppShell.xaml           # Login + abas (Estudos, Catálogo, Turma*, Conta) e rotas das telas internas
├── Models/Dtos.cs          # Contrato da API (records); enums vêm do Trilha.Domain
├── Services/
│   ├── ApiClient.cs        # HttpClient, JSON snake_case, erros das duas APIs viram mensagem legível
│   └── Sessao.cs           # Token no SecureStorage (Keystore/Keychain), endereço da API nas Preferences
├── ViewModels/             # CommunityToolkit.Mvvm ([ObservableProperty], [RelayCommand])
│   └── AulaViewModel.cs    # ★ Cronômetro Pomodoro
├── Views/                  # Páginas XAML com bindings compilados (x:DataType)
│   └── PaginaBase.cs       # Base de todas as telas: liga OnAppearing/OnDisappearing ao ViewModel
├── Resources/Styles/Tema.xaml   # Cores e estilos, tema claro e escuro
└── Platforms/Android | iOS      # Manifest, Info.plist, pontos de entrada
```

## Para publicar

- API com **HTTPS**; depois remova `android:usesCleartextTraffic` do `AndroidManifest.xml` e `NSAllowsLocalNetworking` do `Info.plist`.
- Troque `ApplicationId` (`dev.trilha.app`) pelo identificador da sua instituição.
- Android: `dotnet publish -f net10.0-android -c Release` gera o `.aab` para a Play Store (assine com a sua keystore).
- iOS: `dotnet publish -f net10.0-ios -c Release` no Mac, com certificado e provisioning profile da Apple Developer.

## Limitações desta versão

- Não foi compilado no ambiente em que foi gerado (sem SDK .NET/MAUI). Rode `dotnet build` primeiro e corrija o que aparecer.
- O vídeo abre no navegador do aparelho; um player embutido (`WebView` ou `MediaElement` do CommunityToolkit.Maui) fica para a próxima versão.
- Sem notificação local no fim do ciclo com o app fechado: o tempo é contado certo, mas o aviso só aparece ao voltar ao app.
  Próximo passo: um plugin de notificações locais agendado para o `termina_em`.
