"""Gera docs/documentacao.html (fonte do PDF) a partir do inventário extraído do código + textos fixos."""
import html, json, sys, pathlib
from datetime import date

inv = json.load(open(sys.argv[1]))
saida = pathlib.Path(sys.argv[2])
e = html.escape


def tabela(cab, linhas, classe=""):
    th = "".join(f"<th>{c}</th>" for c in cab)
    tr = "".join("<tr>" + "".join(f"<td>{c}</td>" for c in l) + "</tr>" for l in linhas)
    return f'<table class="{classe}"><thead><tr>{th}</tr></thead><tbody>{tr}</tbody></table>'


def code(t):
    return f"<code>{e(t)}</code>"


# ------------------------------------------------------------------ Requisitos
ATORES = [
    ("Visitante", "Pessoa sem conta. Vê o catálogo, cria conta, entra e confere um certificado pelo código."),
    ("Aluno", "Matricula-se, estuda as aulas com Pomodoro, baixa PDFs, faz quizzes e simulados, usa o fórum e emite o certificado."),
    ("Professor", "Cria e publica cursos, módulos, aulas, PDFs e avaliações; responde no fórum; acompanha a turma no painel."),
    ("Admin", "Tudo o que o professor faz, em qualquer curso. Não pode ser criado pelo cadastro público."),
    ("Verificador externo", "Qualquer pessoa (ex.: recrutador) que confere a autenticidade de um certificado, sem login."),
]

RF = [
    ("RF-01", "Cadastro de conta", "Nome, e-mail e senha; perfil Aluno ou Professor. Entra logado após o cadastro.", "Todos", "auth/registrar"),
    ("RF-02", "Login", "E-mail e senha; sessão por token JWT válida por 8 h.", "Todos", "auth/login"),
    ("RF-03", "Esqueci minha senha", "Envia link/código por e-mail (30 min, uso único) e permite criar nova senha.", "Todos", "auth/esqueci-senha, redefinir-senha"),
    ("RF-04", "Alterar senha", "Logado, informando a senha atual. Encerra as sessões em outros aparelhos.", "Todos", "auth/alterar-senha"),
    ("RF-05", "Catálogo de cursos", "Lista os cursos publicados, com busca por texto e filtro por categoria.", "Visitante, Aluno", "GET cursos"),
    ("RF-06", "Campo Curso / concurso", "Seleção do concurso (ex.: Concurso UFMS 2026), que agrupa as trilhas: Conhecimentos Gerais, Técnico em TI e Analista de TI — Desenvolvimento de Software.", "Aluno", "Protótipo (CONCURSOS)"),
    ("RF-07", "Gestão de cursos", "Criar/editar curso, módulos e aulas (vídeo ou texto); publicar e arquivar.", "Professor, Admin", "cursos, modulos/{id}/aulas"),
    ("RF-08", "Matrícula", "Inscrição em curso publicado; uma matrícula por aluno e curso.", "Aluno", "cursos/{id}/matricula"),
    ("RF-09", "Estudo da aula", "Vídeo ou texto da aula; no protótipo, resumo, pontos-chave e dica abaixo de cada tópico do edital.", "Aluno", "GET aulas/{id}"),
    ("RF-10", "Cronômetro Pomodoro", "25 min de foco, pausa de 5 min e pausa longa de 15 min a cada 4 ciclos, por aula.", "Aluno", "aulas/{id}/pomodoro"),
    ("RF-11", "Conclusão e progresso", "Aula só é concluída com 20 min de foco registrados; progresso em % por curso.", "Aluno", "aulas/{id}/concluir"),
    ("RF-12", "Materiais em PDF", "Professor envia PDFs (até 20 MB); aluno lista e baixa.", "Professor, Aluno", "cursos/{id}/materiais"),
    ("RF-13", "Leitor da apostila", "O aluno abre a própria apostila em PDF na página do tópico, dentro da plataforma.", "Aluno", "Protótipo (pdf.js)"),
    ("RF-14", "Quizzes e simulados", "Questões de múltipla escolha, limite de tentativas, tempo-limite no simulado, correção e gabarito.", "Professor, Aluno", "questionarios, tentativas"),
    ("RF-15", "Fórum de dúvidas", "Tópicos por curso/aula, respostas e marcação da solução.", "Aluno, Professor", "topicos, respostas"),
    ("RF-16", "Certificado", "Emissão quando o aluno cumpre os requisitos; código público verificável.", "Aluno, Verificador", "certificado, certificados/{codigo}"),
    ("RF-17", "Painel do professor", "Matriculados, concluintes, progresso, minutos de foco, desempenho nas avaliações, dúvidas sem resposta.", "Professor, Admin", "professor/cursos/{id}/painel"),
    ("RF-18", "App Android e iOS", "Todas as funções do aluno e a aba Turma do professor no celular.", "Aluno, Professor", "mobile/"),
    ("RF-20", "Estudo por tópico", "Cada tópico tem as abas Material (texto de estudo aprofundado, com tabelas, exemplos resolvidos e pegadinhas, escrito para a plataforma; 193 tópicos de Conhecimentos Gerais e do Técnico, listados também em Materiais), Resumo, Flashcards, 20 questões no formato Fapec (A–E) e Questões resolvidas com comentário; cada bloco tem um PDF completo. Cobertura: todos os 250 tópicos (90 de Conhecimentos Gerais, 103 do Técnico e 57 do Analista), 5.000 questões originais, mais 240 dos simulados por conteúdo (que entram no banco do tópico do Concurso UFMS); em Língua Inglesa, as questões trazem textos curtos originais. A primeira aba, Aula, mostra a seção do tópico na apostila (Conhecimentos Gerais e Técnico; no Analista, 15 tópicos usam as seções equivalentes da apostila do Técnico), a partir da apostila carregada pelo aluno ou dos PDFs por tópico de dividir_apostilas.py.", "Aluno", "Protótipo (QUESTOES, gerar_pdfs.py)"),
    ("RF-19", "Início zerado", "Cada conta começa sem progresso, matrículas ou dados fictícios (protótipo).", "Todos", "Protótipo"),
    ("RF-21", "Simulados por conteúdo", "No Concurso UFMS, a tela Simulados tem a aba Por conteúdo: 30 simulados de 8 questões inéditas no estilo da banca Fapec (Português 4, Inglês 2, Legislação 3, Raciocínio Lógico 3, Técnico 8 e Analista 10), um por bloco do edital, com modo cronometrado (4 min por questão) ou sem tempo, resultado com acertos e mapa de revisão por tópico e gabarito comentado. Os erros vão para o Caderno de erros e para as revisões.", "Aluno", "prototipo/conteudo/simulados_fapec.js · docs/fapec/gerador"),
]

RNF = [
    ("RNF-01", "Segurança de senha", "PBKDF2-SHA256 com 210 mil iterações e salt aleatório; a senha nunca é gravada."),
    ("RNF-02", "Sessões revogáveis", "Token JWT leva a versão da senha (claim ver); trocar a senha invalida tokens antigos."),
    ("RNF-03", "Privacidade de contas", "Login e \"esqueci a senha\" dão a mesma resposta exista ou não o e-mail."),
    ("RNF-04", "Tempo confiável", "Início e fim do Pomodoro são gravados pelo servidor; o aluno não consegue inventar minutos."),
    ("RNF-05", "Upload seguro", "Nome interno aleatório, conferência da assinatura %PDF-, limite de tamanho, gravação em blocos."),
    ("RNF-06", "Contrato único", "APIs Python e C# com as mesmas rotas, JSON em snake_case e erros no formato {\"detail\": ...}."),
    ("RNF-07", "Portabilidade", "SQLite por padrão; troca para PostgreSQL só pela configuração/provider."),
    ("RNF-08", "Usabilidade", "Português do Brasil, visual limpo e moderno, responsivo (celular a desktop), tema claro e escuro no app."),
    ("RNF-09", "Testabilidade", "Regras de negócio em funções puras; 63 testes automatizados na API Python."),
    ("RNF-10", "Configuração por ambiente", "Parâmetros (tempos, SMTP, chaves) por variável de ambiente, sem mudar código."),
    ("RNF-11", "Direitos autorais", "Conteúdo das aulas é resumo próprio; a apostila do aluno é lida só no navegador dele, nunca publicada."),
    ("RNF-12", "Implantação", "Protótipo estático na Vercel; APIs em Docker ou qualquer host .NET/Python."),
    ("RNF-13", "Manutenibilidade", "Cada arquivo abre com um bloco O QUE FAZ / QUANDO MEXER AQUI; regras espelhadas nas duas APIs."),
]

RN = [
    ("RN-01", "Progresso", "Percentual inteiro arredondado para baixo: 99,9% não vira 100%.", "calcular_progresso"),
    ("RN-02", "Correção", "Nota = acertos ÷ total × 100 (2 casas). Em branco conta como erro.", "corrigir"),
    ("RN-03", "Prazo do simulado", "Envio aceito até o tempo-limite + 60 s de tolerância; depois, Expirada com nota 0.", "envio_dentro_do_prazo"),
    ("RN-04", "Gabarito", "Quiz: sempre. Simulado: só se aprovado ou sem tentativas restantes.", "pode_revelar_gabarito"),
    ("RN-05", "Certificado", "100% das aulas e melhor nota ≥ mínima em cada avaliação obrigatória. Código TRL-XXXX-XXXX.", "pendencias_certificado"),
    ("RN-06", "PDF", "Extensão .pdf, não vazio, até 20 MB e conteúdo começando com %PDF-.", "validar_pdf"),
    ("RN-07", "Pomodoro", "Minutos creditados = tempo real, limitado a 25 por ciclo; aula concluída com 20 min.", "minutos_creditados, pendencia_estudo"),
    ("RN-08", "Senha", "8 a 128 caracteres, letras e números, sem conter o usuário do e-mail; token de 30 min, uso único.", "validar_senha, token_utilizavel"),
]

CASOS = [
    ("Estudar uma aula", "Aluno", "Abre o curso → escolhe a aula → inicia o Pomodoro → ao fim dos 25 min a API credita os minutos → com 20 min, \"Concluir\" é liberado → progresso sobe."),
    ("Fazer um simulado", "Aluno", "Inicia a tentativa (recebe questões sem gabarito e a hora de expirar) → responde → envia → recebe nota; gabarito só se a RN-04 permitir."),
    ("Emitir certificado", "Aluno", "Pede o certificado → a API lista o que falta, ou emite com código → qualquer pessoa confere em /certificados/{codigo}."),
    ("Recuperar senha", "Visitante", "Informa o e-mail → recebe link/código (30 min) → cria nova senha → sessões antigas caem."),
    ("Publicar curso", "Professor", "Cria curso (rascunho) → módulos e aulas → PDFs e avaliações → publica (exige ao menos uma aula)."),
    ("Acompanhar a turma", "Professor", "Abre o painel → vê alunos do mais atrasado ao mais adiantado, médias e dúvidas sem resposta."),
]

# ------------------------------------------------------------------ Refatoração ponto a ponto
REFAT = [
    ("Python", "deps.py", "usuario_atual e usuario_opcional repetiam a leitura do token.", "Função única _usuario_do_token; as duas dependências só decidem entre 401 e None."),
    ("Python", "services/acesso.py", "Busca por id + if None → 404 repetida para aula (em 2 rotas), tópico, módulo, material, resposta, ciclo e tentativa.", "obter(db, Modelo, id, mensagem) genérico + obter_aula; rotas e serviços usam esse padrão."),
    ("Python", "services/acesso.py", "A checagem \"a aula pertence a este curso\" estava duplicada em materiais e fórum.", "garantir_aula_do_curso, usada nos dois lugares."),
    ("Python", "services/contas.py (novo)", "Cadastro e login estavam escritos dentro da rota.", "Serviço contas.py; rota fina. Login inválido usa NaoAutenticadoError (401)."),
    ("Python", "services/senhas.py", "redefinir e alterar repetiam hash + versão + invalidação; textos de e-mail no meio da lógica.", "_gravar_nova_senha, _pedido_recente e funções _email_*; nome da plataforma vindo da configuração."),
    ("Python", "services/estudo.py", "Duas consultas de soma quase iguais; a mesma chamada de ciclo_vencido em dois lugares.", "_soma_minutos(*filtros) e _vencida(sessao)."),
    ("Python", "services/avaliacao.py", "Parâmetro db sem uso em _expirar_se_vencida; montagem manual da correção.", "Assinatura limpa; CorrecaoQuestao(**vars(item))."),
    ("Python", "services/painel.py", "Uma função de 55 linhas com quatro cálculos.", "Dividida em _alunos, _desempenho, _topicos_sem_resposta e _certificados."),
    ("Python", "services/regras.py", "Seções fora de ordem (RN-01, RN-08, RN-07, RN-02...) e import dentro de função.", "Ordem RN-01 → RN-08, como_utc no topo, constantes SENHA_MIN/SENHA_MAX."),
    ("Python", "config.py / main.py", "Origens do CORS fixas no main.py; nome antigo \"Trilha\" nos e-mails e no Swagger.", "cors_origens e nome_plataforma configuráveis (padrão: Plataforma de Estudos para Concurso)."),
    ("Python", "routers/cursos.py, forum.py", "obter_curso + garantir_gestor repetidos em 5 rotas; montagem de TopicoDetalhe duplicada.", "_curso_do_gestor, _topico_com_acesso e _detalhe."),
    ("C#", "Services/ContaService.cs (novo)", "Cadastro e login dentro do AuthController (acesso direto ao DbContext).", "ContaService; controller só chama serviços. NaoAutenticadoException (401)."),
    ("C#", "Services/SenhaService.cs", "Mesma duplicação da versão Python.", "GravarNovaSenhaAsync, PedidoRecenteAsync e e-mails com NomePlataforma."),
    ("C#", "AcessoService, MaterialService, ForumController", "Verificação de aula do curso duplicada; busca do tópico + permissão repetida.", "AcessoService.GarantirAulaDoCurso e ForumController.TopicoComAcessoAsync."),
    ("C#", "Trilha.Domain/Regras.cs", "Mesma desordem de seções do Python.", "Ordem RN-01 → RN-08 e constantes SenhaMin/SenhaMax (paridade)."),
    ("C#", "Infra/TrilhaOptions.cs, Program.cs", "CORS fixo no Program.cs.", "NomePlataforma e CorsOrigens. Array começa vazio porque o binder do .NET acrescenta itens em vez de substituir."),
    ("MAUI", "Views/PaginaBase.cs (novo)", "As 15 telas repetiam o mesmo OnAppearing/OnDisappearing (≈ 180 linhas).", "Página-base única; cada tela herda de PaginaBase."),
    ("MAUI", "ViewModels/AulaViewModel.cs", "Número mágico 4 (ciclos até a pausa longa) espalhado no cálculo das bolinhas.", "Constante CiclosPorSerie documentada."),
    ("Protótipo", "prototipo/build.py (novo)", "O script que monta o HTML existia só fora do repositório: ninguém conseguiria regerar o protótipo.", "build.py + conteudo/paginas.json no repositório; gera trilha-prototipo.html e public/index.html."),
    ("Protótipo", "build.py (correção de bug)", "O HTML não declarava UTF-8: aberto do disco ou servido sem charset, \"ç\" virava \"Ã§\".", "Cabeçalho com <!doctype html> e <meta charset=\"utf-8\"> gerado pelo build."),
    ("Protótipo", "template.html", "Sem visão geral do script; título \"Telas da aluna\" sobrando da troca para \"Aluno\".", "Mapa do código no topo, comentários por seção e \"Telas do aluno\"."),
    ("Todos", "Cabeçalhos e comentários", "Arquivos sem explicação de propósito.", "Bloco O QUE FAZ / QUANDO MEXER AQUI em todos os arquivos de código; docstrings e XML docs nas funções públicas."),
]

ONDE = [
    ("Mudar o tempo de foco, pausa ou mínimo por aula", "TRILHA_POMODORO_* / Trilha:Pomodoro* (config) e POMO no protótipo"),
    ("Mudar uma regra de negócio", "services/regras.py + tests/test_regras.py e Trilha.Domain/Regras.cs + RegrasTests.cs"),
    ("Adicionar um campo ao cadastro", "models.Usuario, schemas.RegistroEntrada, services/contas.py (e equivalentes em C# e Dtos do app)"),
    ("Criar uma rota nova", "Serviço em services/, rota fina em routers/, incluir em ROTAS (main.py); no C#, controller + AddScoped"),
    ("Mudar quem pode fazer algo", "services/acesso.py / AcessoService.cs (funções garantir_*)"),
    ("Texto dos e-mails de senha", "Funções _email_* em services/senhas.py e Email*Async em SenhaService.cs"),
    ("Outro concurso no campo \"Curso\"", "CONCURSOS no template.html do protótipo + conteúdo em conteudo/*.js; depois python build.py"),
    ("Nova trilha de cargo (como a de Analista)", "conteudo/<cargo>_*.js com <CARGO>.push(...), item em CURSOS e em CONCURSOS.cursos, avaliações em avaliacoes.js e o nome em ARQUIVOS do build.py"),
    ("Texto de uma aula do protótipo", "prototipo/conteudo/<arquivo>.js (formato [código, título, resumo, [pontos], dica])"),
    ("Tela nova no app", "View (herda PaginaBase) + ViewModel (herda BaseViewModel) + registro no MauiProgram e rota no AppShell"),
    ("Cores e estilos do app", "mobile/Trilha.Mobile/Resources/Styles/Tema.xaml"),
    ("Trocar SQLite por PostgreSQL", "TRILHA_DATABASE_URL (Python); UseNpgsql + pacote do provider (C#)"),
]

# ------------------------------------------------------------------ Montagem
arq = inv["arquivos"]
def resumo_padrao(a):
    n = pathlib.Path(a["arquivo"]).name
    if a["resumo"] and not n.endswith("Page.xaml.cs"): return a["resumo"]
    if n.endswith("Page.xaml.cs"):
        return f"Code-behind da tela {n[:-12]}: só liga o XAML ao ViewModel (ciclo de vida na PaginaBase)."
    if "Platforms" in a["arquivo"]: return "Ponto de entrada específico da plataforma (gerado pelo modelo MAUI)."
    if n == "conftest.py": return "Prepara banco temporário, cliente HTTP de teste e logins de exemplo para os testes."
    return ""

def tab_arquivos(camada):
    linhas = [(f"<code>{e(a['arquivo'])}</code>", a["linhas"], e(resumo_padrao(a))) for a in arq if a["camada"] == camada]
    return tabela(["Arquivo", "Linhas", "O que faz"], linhas, "arq")

grupos = {}
for r in inv["rotas"]:
    grupos.setdefault(r["grupo"], []).append(r)
tab_rotas = ""
for g, rs in grupos.items():
    tab_rotas += f"<h3>{e(g)}</h3>" + tabela(["Método", "Caminho", "Acesso"],
        [(f'<span class="m {r["metodo"].lower()}">{r["metodo"]}</span>', code(r["caminho"].replace("/api/v1", "")), r["acesso"]) for r in rs], "rotas")

total_linhas = {c: sum(a["linhas"] for a in arq if a["camada"] == c) for c in ("Python", "C#", "MAUI")}
n_aulas = sum(inv["aulas"].values())

TOPICOS = [
    ("1", "Visão geral"), ("2", "Levantamento de requisitos"), ("3", "Arquitetura"), ("4", "Modelo de dados"),
    ("5", "API: todas as rotas"), ("6", "O que cada parte faz"), ("7", "Refatoração ponto a ponto"),
    ("8", "Guia de manutenção"), ("9", "Verificação, limitações e próximos passos"),
]

corpo = f"""
<section class="capa">
  <div class="selo"><span></span><span></span></div>
  <p class="sobre">Documentação técnica</p>
  <h1>Plataforma de Estudos<br>para Concurso</h1>
  <p class="sub">Levantamento de requisitos, arquitetura, o que cada parte do código faz,<br>refatoração realizada e guia de manutenção</p>
  <dl class="meta">
    <div><dt>Curso configurado</dt><dd>Concurso UFMS 2026</dd></div>
    <div><dt>Componentes</dt><dd>API Python · API C# · App Android/iOS · Protótipo web</dd></div>
    <div><dt>Versão</dt><dd>1.7 · {date.today().strftime('%d/%m/%Y')}</dd></div>
  </dl>
</section>

<section class="sumario">
  <h2>Sumário</h2>
  <ol>{''.join(f'<li><a href="#s{n}"><span>{n}</span>{t}</a></li>' for n, t in TOPICOS)}</ol>
</section>

<section id="s1"><h2><span>1</span>Visão geral</h2>
<p>A <b>Plataforma de Estudos para Concurso</b> organiza o estudo por tópicos do edital. Cada aula tem um cronômetro
Pomodoro e só pode ser concluída depois de 20 minutos de foco registrados. Há materiais em PDF, quizzes e simulados,
fórum de dúvidas, certificado verificável e um painel para o professor acompanhar a turma. O curso configurado é o
<b>Concurso UFMS 2026</b> (edital PROGEP/UFMS 152/2026, banca Fapec), com três trilhas no protótipo: Conhecimentos Gerais ({inv["aulas"]["gerais"]} aulas), Técnico em TI ({inv["aulas"]["ti"]} aulas) e Analista de TI — Desenvolvimento de Software, cargo 506 ({inv["aulas"]["analista"]} aulas, nos 10 blocos do Anexo V). Total: {n_aulas} aulas.</p>
<p>O código interno do projeto é <code>Trilha</code> (nomes de pastas, namespaces e banco). O nome exibido ao usuário vem da configuração.</p>
{tabela(["Componente", "Pasta", "Tecnologia", "Para que serve"], [
  ("API Python", code("python/"), "FastAPI, SQLAlchemy 2, Pydantic 2, PyJWT, pytest", f"Implementação de referência, testada ({total_linhas['Python']:,} linhas)".replace(",", ".")),
  ("API C#", code("dotnet/"), "ASP.NET Core 10, EF Core 10, JWT, xUnit", f"Mesma API, mesmo contrato ({total_linhas['C#']:,} linhas)".replace(",", ".")),
  ("App", code("mobile/"), ".NET MAUI (Android e iOS), CommunityToolkit.Mvvm", f"Aplicativo do aluno e do professor ({total_linhas['MAUI']:,} linhas C#)".replace(",", ".")),
  ("Protótipo", code("prototipo/ → public/"), "HTML + JavaScript, pdf.js, localStorage/IndexedDB", "Demonstração navegável, publicada na Vercel"),
])}
</section>

<section id="s2"><h2><span>2</span>Levantamento de requisitos</h2>
<p>Os requisitos foram levantados a partir dos pedidos feitos durante o projeto e conferidos contra o código entregue.
Cada requisito aponta onde está implementado.</p>
<h3>2.1 Atores</h3>
{tabela(["Ator", "Descrição"], [(f"<b>{a}</b>", d) for a, d in ATORES])}
<h3>2.2 Requisitos funcionais</h3>
{tabela(["ID", "Requisito", "Descrição", "Quem", "Onde"], [(f"<b>{i}</b>", n, d, q, f"<small>{e(o)}</small>") for i, n, d, q, o in RF], "rf")}
<h3>2.3 Requisitos não funcionais</h3>
{tabela(["ID", "Requisito", "Como é atendido"], [(f"<b>{i}</b>", n, e(d)) for i, n, d in RNF])}
<h3>2.4 Regras de negócio</h3>
<p>As regras ficam em funções puras, idênticas em <code>python/app/services/regras.py</code> e <code>dotnet/src/Trilha.Domain/Regras.cs</code>
(e reproduzidas no protótipo). Os parâmetros (25/5/15/4/20 minutos, 20 MB, 30 min) vêm da configuração.</p>
{tabela(["ID", "Regra", "Definição", "Função"], [(f"<b>{i}</b>", n, d, code(f)) for i, n, d, f in RN])}
<h3>2.5 Principais casos de uso</h3>
{tabela(["Caso de uso", "Ator", "Fluxo principal"], [(f"<b>{c}</b>", a, f) for c, a, f in CASOS])}
</section>

<section id="s3"><h2><span>3</span>Arquitetura</h2>
<p>As duas APIs têm as mesmas camadas, e cada uma só conversa com a de baixo. O app e o protótipo são clientes; o app funciona com qualquer uma das APIs.</p>
<div class="camadas">
  <div class="cl"><b>Clientes</b><span>App MAUI (Android/iOS) · Protótipo web · Swagger/OpenAPI</span></div>
  <div class="seta">HTTP + JSON (snake_case) · Authorization: Bearer &lt;JWT&gt;</div>
  <div class="cl"><b>Rotas / Controllers</b><span>Recebem, validam o formato (Pydantic / DataAnnotations) e chamam o serviço. Sem regra de negócio.</span></div>
  <div class="cl"><b>Serviços</b><span>Um por assunto: contas, senhas, acesso, aprendizagem, estudo (Pomodoro), avaliação, certificados, materiais, painel. Lançam exceções de domínio.</span></div>
  <div class="cl"><b>Regras puras</b><span>RN-01 a RN-08, sem banco nem HTTP, testadas isoladamente.</span></div>
  <div class="cl"><b>Dados</b><span>SQLAlchemy / EF Core → SQLite (ou PostgreSQL). PDFs no disco com nome aleatório.</span></div>
</div>
<h3>Decisões que valem para o projeto todo</h3>
<ul>
<li><b>Erros:</b> o serviço lança <code>RegraVioladaError</code> (422), <code>NaoEncontradoError</code> (404), <code>AcessoNegadoError</code> (403), <code>ConflitoError</code> (409) ou <code>NaoAutenticadoError</code> (401); um único tratador converte em <code>{{"detail": "mensagem"}}</code>.</li>
<li><b>Datas:</b> sempre UTC no banco; o SQLite devolve sem fuso, por isso existe <code>como_utc</code> / conversor UTC no EF Core.</li>
<li><b>Enums:</b> gravados e trafegados como texto ("Aluno", "Publicado"), nunca como número.</li>
<li><b>Paridade:</b> mudou algo numa API, mude na outra; os nomes são os mesmos (snake_case no Python, PascalCase no C#).</li>
<li><b>Segredos:</b> chave do JWT e senha do SMTP só por variável de ambiente em produção.</li>
</ul>
</section>

<section id="s4"><h2><span>4</span>Modelo de dados</h2>
<p>{len(inv['tabelas'])} tabelas, extraídas do mapeamento ORM. Em negrito, as chaves e vínculos principais.</p>
{tabela(["Tabela", "Colunas"], [(f"<b>{t['nome']}</b>", ", ".join(f"<b>{c}</b>" if c == 'id' or c.endswith('_id') else c for c in t['colunas'])) for t in inv['tabelas']], "dados")}
</section>

<section id="s5"><h2><span>5</span>API: todas as rotas</h2>
<p>{len(inv['rotas'])} rotas, todas sob <code>/api/v1</code>, idênticas nas duas APIs. "Login" = exige token; nas rotas de conteúdo,
o serviço ainda confere se o usuário é gestor do curso ou aluno matriculado. Swagger: <code>http://localhost:8000/docs</code> (Python)
e OpenAPI em <code>http://localhost:5080/openapi/v1.json</code> (C#).</p>
{tab_rotas}
</section>

<section id="s6"><h2><span>6</span>O que cada parte faz</h2>
<p>Resumo de cada arquivo, retirado do próprio cabeçalho do código (o bloco <b>O QUE FAZ / QUANDO MEXER AQUI</b> no topo de cada arquivo).
Abra o arquivo para ver os detalhes e os comentários linha a linha.</p>
<h3>6.1 API Python (<code>python/</code>)</h3>
<p>Ordem de leitura sugerida: <code>main.py</code> → <code>routers/</code> → <code>services/</code> → <code>services/regras.py</code> → <code>models.py</code>.</p>
{tab_arquivos("Python")}
<h3>6.2 API C# (<code>dotnet/</code>)</h3>
<p><code>Trilha.Domain</code> não depende de nada (entidades, enums, exceções e regras) e é reaproveitado pelo app. <code>Trilha.Infrastructure</code>
cuida do banco. <code>Trilha.Api</code> tem controllers, serviços e configuração.</p>
{tab_arquivos("C#")}
<h3>6.3 App Android e iOS (<code>mobile/</code>)</h3>
<p>Padrão MVVM: a tela (XAML) só desenha; o ViewModel tem o estado e os comandos; o <code>ApiClient</code> fala com a API.</p>
{tab_arquivos("MAUI")}
<h4>Telas</h4>
{tabela(["Tela", "Título", "ViewModel"], [(code(t["tela"]), e(t["titulo"]), code(t["viewmodel"])) for t in inv["telas"]])}
<h3>6.4 Protótipo (<code>prototipo/</code>)</h3>
{tabela(["Parte", "O que faz"], [
  (code("template.html"), "Layout, estilos e toda a lógica em JavaScript. Abre com um mapa do código; cada seção tem comentário."),
  (code("conteudo/*.js"), f"Resumos próprios das {n_aulas} aulas ([código, título, resumo, pontos-chave, dica]): gerais_*, ti_* e analista_*; e as avaliações (avaliacoes.js)."),
  (code("conteudo/paginas.json"), "Página de cada tópico na apostila, usada pelo leitor de PDF. A trilha de Analista não tem apostila: as aulas citam o bloco do Anexo V e o leitor fica oculto."),
  (code("build.py"), "Junta template + conteúdo e gera trilha-prototipo.html e public/index.html."),
  (code("../vercel.json"), "Publica a pasta public/ como site estático, sem build."),
])}
<h4>Seções do script</h4>
{tabela(["Seção", "Responsabilidade"], [
  ("Regras", "RN-01 a RN-08 em JavaScript, com as mesmas mensagens das APIs."),
  ("Cursos", "Monta CURSOS (gerais, ti, analista) a partir do conteúdo; CONCURSOS define o campo \"Curso\" (Concurso UFMS 2026). apostila: null = curso sem PDF."),
  ("Armazenamento local", "localStorage: contas (senha com PBKDF2 via Web Crypto), dados de estudo por usuário, fórum, e-mails de teste."),
  ("Utilidades", "Seletores, esc() para escapar HTML, barras de progresso, avisos (toast)."),
  ("Pomodoro", "Fases foco/pausa, crédito de minutos por aula e modo acelerado de demonstração (1 min = 1 s)."),
  ("Navegação / Telas", "Estado st + render(); V.* desenha cada tela e ABAS.* cada aba do curso. Barra fixa com Voltar (histórico interno + botão voltar do navegador/celular + Alt+←), Início e o caminho atual."),
  ("Movimento", "Tokens --dur/--ease-*; telas entram para a frente ou para trás, acordeão, indicador de aba deslizante, barras e números que crescem, toast com desfoque. Tudo desligado com \"reduzir movimento\"."),
  ("Estudo do tópico", "abasDaAula(): Resumo, Flashcards (pontos-chave + questões diretas), Questões (alternativas embaralhadas com semente fixa) e Resolvidas; documentoBloco() + gerar_pdfs.py geram o PDF de cada bloco. Avaliações, Fórum e Certificado saíram do menu nesta versão."),
  ("Aula concluída", "botaoConcluir(): sempre visível; antes dos 20 min treme e explica o que falta; depois vira o selo com check desenhado e destaca \"Próxima aula\"."),
  ("Entrada", "Login, cadastro, esqueci a senha e a caixa de e-mail de teste."),
  ("Leitor da apostila", "pdf.js + IndexedDB: o PDF do próprio aluno fica só no navegador dele."),
  ("Avaliações / Eventos", "Prova com cronômetro; um listener por tipo de evento usando data-act e data-v."),
])}
</section>

<section id="s7"><h2><span>7</span>Refatoração ponto a ponto</h2>
<p>Objetivo: remover duplicação, deixar cada camada com uma responsabilidade e tornar o código fácil de corrigir,
<b>sem mudar o comportamento</b>: mesmas rotas, mesmas respostas e mesmas mensagens (exceto o assunto dos e-mails, que passou a usar o nome
da plataforma). Os 63 testes da API Python passaram antes e depois.</p>
{tabela(["#", "Camada", "Onde", "Antes", "Depois"], [(str(i), c, f"<small>{e(o)}</small>", e(a), e(d)) for i, (c, o, a, d) in enumerate(REFAT, 1)], "refat")}
<h3>Padrão de comentários adotado</h3>
<pre>// ===============================================================
// NomeDoArquivo.cs — o que é, em uma linha
// ---------------------------------------------------------------
// O QUE FAZ         → responsabilidades e fluxo
// QUANDO MEXER AQUI → o que alterar para cada tipo de mudança
// ===============================================================</pre>
<p>Em Python o mesmo conteúdo fica na docstring do módulo. Funções públicas têm docstring (Python) ou <code>/// &lt;summary&gt;</code> (C#)
dizendo o que devolvem e quando lançam erro. Comentários de linha explicam o <i>porquê</i> de decisões não óbvias
(segurança, fuso horário, ordem do pipeline), não o que a linha já diz.</p>
</section>

<section id="s8"><h2><span>8</span>Guia de manutenção</h2>
<h3>8.1 Onde mexer para...</h3>
{tabela(["Quero...", "Arquivo(s)"], [(q, e(o)) for q, o in ONDE])}
<h3>8.2 Como rodar</h3>
<pre># API Python
cd python &amp;&amp; python -m venv .venv &amp;&amp; source .venv/bin/activate
pip install -r requirements.txt &amp;&amp; uvicorn app.main:app --reload      # http://localhost:8000/docs
pytest -q                                                              # 63 testes

# API C#
cd dotnet &amp;&amp; dotnet run --project src/Trilha.Api                      # http://localhost:5080
dotnet test

# App (com uma das APIs rodando)
cd mobile &amp;&amp; dotnet build Trilha.Mobile/Trilha.Mobile.csproj -t:Run -f net10.0-android

# Protótipo
python prototipo/build.py        # depois abra prototipo/trilha-prototipo.html</pre>
<h3>8.3 Configuração principal</h3>
{tabela(["Python (variável)", "C# (Trilha:...)", "Padrão", "Para quê"], [
  (code("TRILHA_DATABASE_URL"), code("ConnectionStrings:Trilha"), "SQLite local", "Banco de dados"),
  (code("TRILHA_JWT_SECRET"), code("JwtSecret"), "—", "Chave do token (≥ 32 caracteres; obrigatório trocar)"),
  (code("TRILHA_CORS_ORIGENS"), code("CorsOrigens"), "localhost:5173/3000", "Sites que chamam a API pelo navegador"),
  (code("TRILHA_POMODORO_FOCO_MINUTOS"), code("PomodoroFocoMinutos"), "25", "Duração do foco"),
  (code("TRILHA_MINUTOS_MINIMOS_POR_AULA"), code("MinutosMinimosPorAula"), "20", "Mínimo para concluir a aula"),
  (code("TRILHA_SMTP_HOST"), code("SmtpHost"), "vazio", "Sem SMTP, e-mails vão para o log"),
  (code("TRILHA_CRIAR_DADOS_EXEMPLO"), code("CriarDadosExemplo"), "true", "Desligue em produção"),
])}
<h3>8.4 Publicação</h3>
<ul>
<li><b>Protótipo:</b> importe o repositório na Vercel; o <code>vercel.json</code> serve <code>public/</code> sem build. Rode <code>python prototipo/build.py</code> antes de cada commit que mude o protótipo.</li>
<li><b>APIs:</b> Docker (<code>python/Dockerfile</code>) ou qualquer host .NET; use HTTPS, troque a chave do JWT, desligue os dados de exemplo e configure o SMTP.</li>
<li><b>App:</b> <code>dotnet publish -f net10.0-android -c Release</code> (Play Store) e no Mac <code>-f net10.0-ios</code> (App Store).</li>
</ul>
</section>

<section id="s9"><h2><span>9</span>Verificação, limitações e próximos passos</h2>
<h3>Como esta versão foi verificada</h3>
{tabela(["Parte", "Verificação", "Resultado"], [
  ("API Python", "pytest (regras unitárias + jornadas completas pela API) e ruff", "63 de 63 testes passando; lint sem erros"),
  ("API C#", "Parser de C# em todos os arquivos (tree-sitter)", "Sintaxe sem erros. <b>Não compilado</b>: sem SDK .NET no ambiente"),
  ("App MAUI", "Parser de C# e validação de todos os XAML", "Sintaxe sem erros. <b>Não compilado</b>: sem SDK .NET/MAUI no ambiente"),
  ("Protótipo", "Navegador real (Chromium): cadastro, login, senha, leitor de PDF, Pomodoro, conclusão, quiz", "Fluxos completos sem erros de JavaScript; build idêntico ao anterior antes da correção de UTF-8"),
])}
<h3>Limitações conhecidas</h3>
<ul>
<li>As versões C# e MAUI precisam de um <code>dotnet build</code> na sua máquina; erros de compilação, se houver, devem ser pequenos e localizados.</li>
<li>O protótipo guarda tudo no navegador: contas e progresso não passam de um aparelho para outro. Para isso, ligue o front-end a uma das APIs.</li>
<li>O nome e o campo "Curso / Concurso UFMS 2026" estão no protótipo; nas APIs o concurso ainda é representado pela categoria do curso.</li>
<li>Bancos criados antes desta versão continuam válidos (não houve mudança de esquema).</li>
</ul>
<h3>Próximos passos sugeridos</h3>
<ol>
<li>Rodar <code>dotnet build</code> e <code>dotnet test</code> e versionar o resultado.</li>
<li>Adicionar a entidade <code>Concurso</code> às APIs (curso pertence a um concurso), espelhando o campo do protótipo.</li>
<li>Migrações versionadas (Alembic e EF Core Migrations) no lugar de <code>create_all</code>/<code>EnsureCreated</code>.</li>
<li>Testes de integração da API C# com <code>WebApplicationFactory</code>, reaproveitando os cenários de <code>test_api.py</code>.</li>
<li>Notificação local no app ao fim do ciclo do Pomodoro com o app fechado.</li>
</ol>
</section>
"""

css = """
@page { size: A4; margin: 18mm 16mm 18mm 16mm; }
:root { --tinta:#14213d; --suave:#5b6474; --linha:#e3e7ee; --fundo:#f5f7fb; --acento:#3557e6; --acento2:#11a37f; }
* { box-sizing: border-box; }
html { font-family: Inter, 'DejaVu Sans', sans-serif; color: var(--tinta); font-size: 9.6pt; line-height: 1.5; }
body { margin: 0; }
h1, h2, h3, h4 { font-family: 'Inter Display', Inter, sans-serif; line-height: 1.2; }
h2 { font-size: 18pt; margin: 0 0 10pt; padding-bottom: 6pt; border-bottom: 2px solid var(--tinta); display: flex; gap: 10pt; align-items: baseline; }
h2 span { color: var(--acento); font-variant-numeric: tabular-nums; }
h3 { font-size: 12pt; margin: 16pt 0 6pt; break-after: avoid; }
h3 + p, h4 + table, h3 + table { break-before: avoid; }
h4 { font-size: 10.5pt; margin: 12pt 0 5pt; color: var(--suave); break-after: avoid; }
td > b:only-child { white-space: nowrap; }
section { break-before: page; }
section.capa, section.sumario { break-before: auto; }
p { margin: 0 0 7pt; }
code, pre { font-family: 'DejaVu Sans Mono', monospace; font-size: 8pt; }
code { background: var(--fundo); padding: 0 3px; border-radius: 3px; overflow-wrap: anywhere; }
pre { background: var(--fundo); border: 1px solid var(--linha); border-radius: 6px; padding: 8pt 10pt; white-space: pre-wrap; break-inside: avoid; }
table { width: 100%; border-collapse: collapse; margin: 4pt 0 10pt; font-size: 8.4pt; }
th { text-align: left; font-weight: 600; color: var(--suave); text-transform: uppercase; font-size: 7pt; letter-spacing: .04em; border-bottom: 1.5px solid var(--tinta); padding: 4pt 5pt; }
td { border-bottom: 1px solid var(--linha); padding: 4pt 5pt; vertical-align: top; }
tr { break-inside: avoid; }
thead { display: table-header-group; }
table.arq td:nth-child(2) { text-align: right; color: var(--suave); font-variant-numeric: tabular-nums; white-space: nowrap; }
table.arq td:first-child { width: 38%; }
table.rf td:first-child, table.refat td:first-child { white-space: nowrap; }
table.refat td:nth-child(4) { color: var(--suave); }
table.dados td:first-child { white-space: nowrap; width: 22%; }
.m { font-family: 'DejaVu Sans Mono', monospace; font-size: 7pt; font-weight: 700; padding: 1px 5px; border-radius: 3px; color: #fff; }
.m.get { background: var(--acento2); } .m.post { background: var(--acento); } .m.put { background: #c27803; }
table.rotas td:first-child { width: 52pt; } table.rotas td:last-child { width: 95pt; color: var(--suave); }
ul, ol { margin: 0 0 8pt; padding-left: 16pt; } li { margin-bottom: 3pt; }
.capa { height: 255mm; display: flex; flex-direction: column; justify-content: center; padding: 0 6mm; }
.capa .selo { display: flex; gap: 5px; align-items: end; margin-bottom: 26pt; }
.capa .selo span { width: 14px; border-radius: 3px; background: var(--acento); height: 34px; } .capa .selo span + span { height: 22px; background: var(--acento2); }
.capa .sobre { text-transform: uppercase; letter-spacing: .14em; font-size: 9pt; color: var(--acento); font-weight: 600; }
.capa h1 { font-size: 38pt; margin: 6pt 0 14pt; letter-spacing: -.02em; }
.capa .sub { font-size: 12pt; color: var(--suave); margin-bottom: 40pt; }
.capa .meta { display: grid; gap: 10pt; margin: 0; border-top: 1px solid var(--linha); padding-top: 16pt; }
.capa .meta div { display: grid; grid-template-columns: 130pt 1fr; }
.capa dt { color: var(--suave); } .capa dd { margin: 0; font-weight: 600; }
.sumario { break-before: page; }
.sumario ol { list-style: none; padding: 0; margin-top: 14pt; }
.sumario li { border-bottom: 1px solid var(--linha); }
.sumario a { display: flex; gap: 14pt; padding: 9pt 0; font-size: 12pt; color: var(--tinta); text-decoration: none; }
.sumario a span { color: var(--acento); font-weight: 700; width: 18pt; }
.camadas { display: grid; gap: 5pt; margin: 8pt 0 12pt; }
.camadas .cl { border: 1px solid var(--linha); border-left: 4px solid var(--acento); border-radius: 6px; padding: 7pt 10pt; display: grid; grid-template-columns: 110pt 1fr; gap: 8pt; background: #fff; }
.camadas .cl:first-child { border-left-color: var(--acento2); }
.camadas .seta { text-align: center; font-size: 8pt; color: var(--suave); font-family: 'DejaVu Sans Mono', monospace; }
small { color: var(--suave); }
"""

saida.write_text(f"""<!doctype html><html lang="pt-BR"><head><meta charset="utf-8">
<title>Plataforma de Estudos para Concurso — Documentação técnica</title><style>{css}</style></head>
<body>{corpo}</body></html>""", encoding="utf-8")
print("ok", saida)
