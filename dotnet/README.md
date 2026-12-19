# Plataforma de Estudos para Concurso — API em C# (ASP.NET Core 10)

Implementação de referência da **Plataforma de Estudos para Concurso** (código interno: Trilha) em C# / .NET 10, ASP.NET Core (controllers),
Entity Framework Core 10 com SQLite e autenticação JWT. Contrato idêntico ao da versão Python (`../python`):
mesmas rotas, JSON em `snake_case`, mesmas regras e mesmos dados de exemplo.

## Rodando

Pré-requisito: [.NET SDK 10](https://dotnet.microsoft.com/download).

```bash
dotnet restore
dotnet run --project src/Trilha.Api      # http://localhost:5080
dotnet test                              # testes das regras de negócio
```

- Contrato OpenAPI: http://localhost:5080/openapi/v1.json
- Requisições prontas: `src/Trilha.Api/Trilha.Api.http` (abre no Visual Studio, Rider ou REST Client do VS Code)
- Na primeira execução o banco `trilha.db` é criado e populado.

| Usuário | Papel | Senha |
|---|---|---|
| prof@trilha.dev | Professor | Trilha@2026 |
| ana@trilha.dev | Aluno | Trilha@2026 |
| bruno@trilha.dev | Aluno | Trilha@2026 |
| admin@trilha.dev | Admin | Trilha@2026 |

> Para ter Swagger UI, adicione o pacote `Scalar.AspNetCore` e chame `app.MapScalarApiReference()` depois de `app.MapOpenApi()`.

## Estrutura (camadas)

```
Trilha.sln
├── src/
│   ├── Trilha.Domain/            # Sem dependências externas
│   │   ├── Entidades.cs          # 14 entidades (inclui SessaoEstudo do Pomodoro)
│   │   ├── Enums.cs
│   │   ├── Excecoes.cs           # NaoAutenticado(401), AcessoNegado(403), NaoEncontrado(404), Conflito(409), RegraViolada(422)
│   │   └── Regras.cs             # ★ Regras de negócio puras RN-01..RN-08
│   ├── Trilha.Infrastructure/    # EF Core + SQLite
│   │   ├── TrilhaDbContext.cs    # Mapeamento (enums como texto, JSON, índices únicos)
│   │   ├── HashSenha.cs          # PBKDF2-SHA256 (mesmo formato do Python)
│   │   └── DadosExemplo.cs       # Seed
│   └── Trilha.Api/               # ASP.NET Core
│       ├── Program.cs            # DI, JWT, JSON snake_case, 422 em validação
│       ├── Dtos.cs               # Entrada (com DataAnnotations) e saída (records)
│       ├── Infra/                # TokenService, UsuarioAtual, tratador de erros, opções
│       ├── Services/             # Casos de uso (Acesso, Conta, Senha, Estudo, Aprendizagem, Avaliação, Certificado, Material, Painel)
│       └── Controllers/          # Camada HTTP fina
└── tests/
    └── Trilha.Tests/             # xUnit — mesmos casos de python/tests/test_regras.py
```

## Banco de dados

O modelo usa `EnsureCreated()` para subir sem passos extras. Para evoluir o esquema em produção, troque por migrações:

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add Inicial -p src/Trilha.Infrastructure -s src/Trilha.Api
dotnet ef database update      -p src/Trilha.Infrastructure -s src/Trilha.Api
```

Para PostgreSQL: troque `Microsoft.EntityFrameworkCore.Sqlite` por `Npgsql.EntityFrameworkCore.PostgreSQL`
e `UseSqlite` por `UseNpgsql`. Em SQL Server, revise as exclusões em cascata (ele não aceita múltiplos caminhos de cascata
para `progresso_aulas` e `materiais`).

## Configuração (`appsettings.json` → seção `Trilha`)

| Chave | Padrão | Observação |
|---|---|---|
| NomePlataforma | Plataforma de Estudos para Concurso | Usado nos e-mails |
| CorsOrigens | localhost:5173 e :3000 | Sites que podem chamar a API pelo navegador |
| JwtSecret | — | **Obrigatório**, ≥ 32 caracteres. Em produção use variável de ambiente `Trilha__JwtSecret` |
| JwtExpiracaoMinutos | 480 | |
| PastaMateriais | storage/materiais | Onde os PDFs são gravados |
| TamanhoMaximoPdfMb | 20 | |
| ToleranciaEnvioSegundos | 60 | Folga após o tempo-limite do simulado |
| CriarDadosExemplo | true | Desligue em produção |

## Cadastro, login e redefinição de senha

Rotas iguais às da API Python: `registrar`, `login`, `esqueci-senha`, `redefinir-senha` e `alterar-senha` (em `/api/v1/auth`).
O token JWT leva a claim `ver`; o `OnTokenValidated` recusa tokens emitidos antes da última troca de senha.
E-mail: configure `Trilha:SmtpHost`, `SmtpPorta`, `SmtpUsuario`, `SmtpSenha` e `SmtpRemetente` (de preferência por variáveis
de ambiente, como `Trilha__SmtpSenha`). Sem SMTP, as mensagens vão para o log. Banco antigo: apague `trilha.db` para recriar o esquema.

## Verificação

Este código não foi compilado no ambiente em que foi gerado (sem SDK .NET). A sintaxe de todos os `.cs` foi
conferida com um parser de C#; rode `dotnet build` e `dotnet test` antes de usar e corrija o que aparecer.
