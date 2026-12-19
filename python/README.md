# Plataforma de Estudos para Concurso — API em Python (FastAPI)

Implementação de referência da **Plataforma de Estudos para Concurso** (código interno: Trilha) em Python 3.12+, FastAPI, SQLAlchemy 2.0 e Pydantic v2.
É funcionalmente idêntica à versão C# (`../dotnet`): mesmas rotas, mesmas regras, mesmos dados de exemplo.

## Rodando

```bash
python -m venv .venv
source .venv/bin/activate          # Windows: .venv\Scripts\activate
pip install -r requirements.txt
cp .env.example .env               # opcional
uvicorn app.main:app --reload
```

- Swagger: http://localhost:8000/docs
- Na primeira execução o banco SQLite é criado e populado (ver `app/seed.py`).

| Usuário | Papel | Senha |
|---|---|---|
| prof@trilha.dev | Professor | Trilha@2026 |
| ana@trilha.dev | Aluno | Trilha@2026 |
| bruno@trilha.dev | Aluno | Trilha@2026 |
| admin@trilha.dev | Admin | Trilha@2026 |

No Swagger: faça `POST /api/v1/auth/login`, copie o `access_token` e clique em **Authorize**.

## Testes

```bash
pytest -q        # 63 testes: regras unitárias + jornadas completas pela API (Pomodoro e senhas incluídos)
```

## Estrutura

```
app/
├── main.py             # FastAPI, handler de erros de domínio, registro das rotas
├── config.py           # Settings (variáveis TRILHA_*)
├── database.py         # Engine/Session SQLAlchemy
├── models.py           # Entidades (15 tabelas)
├── schemas.py          # DTOs de entrada/saída
├── security.py         # PBKDF2 + JWT
├── deps.py             # Usuário atual, checagem de papel
├── errors.py           # Exceções de domínio → HTTP (401, 403, 404, 409, 422)
├── seed.py             # Dados de exemplo
├── services/
│   ├── regras.py       # ★ Regras de negócio puras (RN-01..RN-08)
│   ├── acesso.py       # Busca por id (404) e permissões: gestor, matriculado, visível
│   ├── contas.py       # Cadastro e login
│   ├── estudo.py       # Pomodoro e tempo mínimo por aula
│   ├── senhas.py       # Troca e redefinição de senha (RN-08)
│   ├── email.py        # SMTP ou caixa de saída de desenvolvimento
│   ├── aprendizagem.py # Matrícula e progresso
│   ├── avaliacao.py    # Quizzes, simulados, tentativas
│   ├── certificados.py # Emissão e verificação
│   ├── materiais.py    # Upload/download de PDF
│   └── painel.py       # Indicadores do professor
└── routers/            # Camada HTTP fina: valida, chama o serviço, devolve DTO
tests/
├── test_regras.py      # Unitários (sem banco)
└── test_api.py         # Integração (TestClient + SQLite temporário)
```

## Docker

```bash
docker build -t trilha-py .
docker run -p 8000:8000 -v trilha-dados:/data trilha-py
```

## Cadastro, login e redefinição de senha

| Rota | O que faz |
|---|---|
| `POST /api/v1/auth/registrar` | Cria a conta (senha: 8+ caracteres, letras e números) e já devolve o token |
| `POST /api/v1/auth/login` | Entra e devolve o token JWT |
| `POST /api/v1/auth/esqueci-senha` | Envia o link por e-mail; resposta igual exista ou não a conta |
| `POST /api/v1/auth/redefinir-senha` | Troca a senha com o token do e-mail (30 min, uso único) |
| `POST /api/v1/auth/alterar-senha` | Troca a senha estando logado; devolve token novo e derruba os antigos |

E-mail de verdade: configure `TRILHA_SMTP_HOST`, `TRILHA_SMTP_PORTA`, `TRILHA_SMTP_USUARIO`, `TRILHA_SMTP_SENHA`
e `TRILHA_SMTP_REMETENTE`. Sem SMTP, as mensagens aparecem no log do servidor; para vê-las também em
`GET /api/v1/auth/dev/caixa-de-saida`, ligue `TRILHA_EXPOR_CAIXA_DE_SAIDA=true` (somente em desenvolvimento).

Banco criado antes desta versão: apague `trilha.db` (ou rode uma migração) para criar a tabela `tokens_redefinicao`
e a coluna `versao_token`.

## Como o código está organizado

Cada arquivo começa com um bloco **O QUE FAZ / QUANDO MEXER AQUI**. A regra geral:

1. **Rota** (`routers/`) só recebe, valida o formato e chama o serviço.
2. **Serviço** (`services/`) faz o caso de uso e lança exceções de `errors.py` quando algo não pode.
3. **Regra pura** (`services/regras.py`) faz o cálculo, sem banco e sem HTTP, e é testada isoladamente.

Mudou uma regra? Altere `regras.py` + `tests/test_regras.py` e replique em `dotnet/src/Trilha.Domain/Regras.cs`.
