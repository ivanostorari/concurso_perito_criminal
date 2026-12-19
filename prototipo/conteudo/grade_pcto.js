// Conteúdo programático do Concurso PC-TO 2027 — Perito Oficial de Polícia Civil, Área 3 (Ciências da Computação,
// Engenharia da Computação, Sistemas de Informação). Edital nº 1 – PCTO – Perito Oficial, de 17/12/2026, banca Cebraspe,
// item 19 (objetos de avaliação). Prova objetiva P1 (conhecimentos gerais, 30 questões) e P2 (específicos, 50 questões),
// 1 ponto cada, mínimo de 40 de 80 pontos; P3 discursiva com 2 questões de 15 pontos.
// Não mude a ordem dos itens: a marcação do aluno é guardada pela posição (ex.: "t.3.2" = área 3, item 2).
const PCTO_GRADE_GERAIS = [
{
"id": "hg",
"t": "História e Geografia do Tocantins",
"sub": "3 questões · 1 ponto cada",
"items": [
"Movimento separatista",
"O processo de criação do Estado de Tocantins",
"Organização política e territorial (Divisão política e regiões administrativas)",
"Patrimônio histórico e cultural",
"Símbolos do Tocantins",
"Clima, vegetação, hidrografia e relevo",
"Dinâmica populacional (Migração e estrutura etária)",
"Povos indígenas e comunidades quilombolas",
"Matriz produtiva (Atividades extrativas; Agricultura empresarial; Atividades industriais)",
"Matriz energética",
"A questão ambiental",
"Unidades de conservação",
"Atualidades: economia, política e desenvolvimento"
]
},
{
"id": "leg",
"t": "Legislação Especial",
"sub": "4 questões · 1 ponto cada",
"items": [
"Lei nº 3.461/2019 (Dispõe sobre o Estatuto dos Servidores da Polícia Civil do Estado do Tocantins)",
"Lei nº 2.887/2014 (Dispõe sobre o Plano de Cargos, Carreira e Subsídios dos Peritos Oficiais da Polícia Civil do Estado do Tocantins)"
]
},
{
"id": "pt",
"t": "Língua Portuguesa",
"sub": "8 questões · 1 ponto cada",
"items": [
"Compreensão e interpretação de textos de gêneros variados",
"Reconhecimento de tipos e gêneros textuais",
"Domínio da ortografia oficial",
"Domínio dos mecanismos de coesão textual (Emprego de elementos de referenciação, substituição e repetição, de conectores e de outros elementos de sequenciação textual; Emprego de tempos e modos verbais)",
"Domínio da estrutura morfossintática do período (Emprego das classes de palavras; Relações de coordenação entre orações e entre termos da oração; Relações de subordinação entre orações e entre termos da oração; Emprego dos sinais de pontuação; Concordância verbal e nominal; Regência verbal e nominal; Emprego do sinal indicativo de crase; Colocação dos pronomes átonos)",
"Reescrita de frases e parágrafos do texto (Significação das palavras; Substituição de palavras ou de trechos de texto; Reorganização da estrutura de orações e de períodos do texto; Reescrita de textos de diferentes gêneros e níveis de formalidade)",
"Correspondência oficial (conforme Manual de Redação da Presidência da República) (Aspectos gerais da redação oficial; Finalidade dos expedientes oficiais; Adequação da linguagem ao tipo de documento; Adequação do formato do texto ao gênero)"
]
},
{
"id": "crim",
"t": "Noções de Criminalística e Medicina Legal",
"sub": "3 questões · 1 ponto cada",
"items": [
"Conceitos básicos em Criminalística (Inter-relação entre os Conceitos de Ciências Forenses, Criminalística e Perícia; Perícia criminal e civil; Vestígio, Evidência e Indício; Teoria dos vestígios (Princípio de Locard); Classificação dos vestígios quanto a sua natureza; Vestígios Biológicos 1.5.2 Vestígios Físicos 1.5.3 Vestígios Químicos 1.5.4 Vestígios Morfológicos 1.5.5 Microvestígios; Relação dos vestígios com os fatos e com o autor; Fotografia Pericial; Legislação aplicada às fotografias periciais oficiais; Princípios e técnicas de fotografia na Criminalística)",
"Noções sobre as principais áreas da Criminalística Moderna e exames realizados",
"Locais de crime (Definição de Local de crime; O local como fonte de informação; Isolamento e preservação de locais de crime; Processamento pericial de locais de crime 3.4.1 Busca de vestígios; Documentação do local (Fixação); Coleta de vestígios; Acondicionamento e transporte de vestígios; Liberação do local; Locais de crime contra a vida; O exame perinecriscópico; Tanatologia forense; Sinais de morte; Cronotanatognose e alterações cadavéricas; Traumatologia Forense aplicada à locais de crime; Lesões produzidas por agentes mecânicos, físicos e físico-químicos)",
"Balística Forense (Conceito de arma de fogo; Calibre real e nominal das armas de fogo; Identificação das armas de fogo; O cartucho de munição e seus elementos; Resíduos do tiro; Efeitos do tiro e distância do tiro)",
"Princípios e elementos de um Laudo Pericial (Objetivos principais a buscar)",
"Avanços e perspectivas de futuro em Ciências Forenses (Rastreabilidade de metais preciosos; Análise de isótopos como ferramenta para resposta a questões forenses; Banco de dados em Criminalística; Banco de Perfis Genéticos 6.3.2 Banco de Perfis Balísticos)"
]
},
{
"id": "dir",
"t": "Noções de Direito Penal e Processual Penal",
"sub": "8 questões · 1 ponto cada",
"items": [
"Princípios básicos",
"Aplicação da lei penal (A lei penal no tempo e no espaço; Tempo e lugar do crime; Territorialidade e extraterritorialidade da lei penal)",
"O fato típico e seus elementos (Crime consumado e tentado; Ilicitude e causas de exclusão; Excesso punível)",
"Crimes contra a pessoa",
"Crimes contra o patrimônio",
"Crimes contra a fé pública",
"Crimes contra a Administração Pública",
"Inquérito policial (Histórico, natureza, conceito, finalidade, características, fundamento, titularidade, grau de cognição, valor probatório, formas de instauração, notitia criminis, delatio criminis, procedimentos investigativos, indiciamento, garantias do investigado; conclusão)",
"Prova (Exame do corpo de delito e perícias em geral; Perícias regulamentadas no CPP; Requisição de perícia; Formalidades e obrigações impostas ao perito; Nova perícia e atuação do Assistente técnico; Cadeia de custódia da prova; Conceito de cadeia de custódia; Importância da cadeia de custódia; Etapas da cadeia de custódia; Atores envolvidos com a cadeia de custódia; Efeitos jurídicos da inobservância da cadeia de custódia da prova pericial; Requisitos e ônus da prova; Nulidade da prova; Documentos de prova; Reconhecimento de pessoas e coisas; Acareação; Indícios; Busca e apreensão)",
"Restrição de liberdade (Prisão em flagrante)",
"Função pericial do Estado e a perícia no contexto processual brasileiro (Polícias Científicas Estaduais)",
"Lei nº 12.030, de 17 de setembro de 2009 e suas alterações"
]
},
{
"id": "rl",
"t": "Raciocínio Lógico e Científico",
"sub": "4 questões · 1 ponto cada",
"items": [
"Estruturas lógicas; lógica de argumentação; lógica sentencial ou proposicional",
"Princípios de contagem e probabilidade; raciocínio dedutivo, indutivo e abdutivo",
"Método científico; conhecimento científico; pensamento crítico, lateral e vertical",
"Fatos, leis e teorias científicas; formulação, teste e validação de hipóteses; observação científica",
"Análise e interpretação de dados e evidências; análise de causalidade; correlação; falácias argumentativas; heurísticas; vieses cognitivos e de pesquisa; objetividade, verificabilidade, reprodutibilidade e falseabilidade científica"
]
}
];
const PCTO_GRADE_T = [
{
"t": "Fundamentos da computação",
"items": [
"Organização e arquitetura de computadores",
"Sistemas operacionais: arquiteturas e componentes (Kernel; Gerenciador de memória; Gerenciador de arquivos; Gerenciador de E/S; Middleware)",
"Processadores (Arquiteturas paralelas: Multiprocessamento e Multicore; Hyper-Threading; GPUs: arquitetura CUDA e aplicações em processamento vetorial)",
"Sistemas Distribuídos (Modelos de memória compartilhada)",
"Tecnologias de virtualização: emuladores, máquinas virtuais, contêineres",
"RAID: tipos, características e aplicações",
"Sistemas de arquivos NTFS, FAT32, exFAT, EXT3, EXT4, XFS: características, organização e metadados",
"Computação quântica: conceitos envolvidos"
]
},
{
"t": "Bancos de dados",
"items": [
"Arquitetura, modelos lógicos e representação física",
"Bancos de dados multidimensionais: conceitos envolvidos",
"SGBDs relacionais (SQLite)",
"Linguagem de consulta estruturada (SQL)",
"Transações: características e análise de logs",
"NOSQL"
]
},
{
"t": "Engenharia reversa de software",
"items": [
"Técnicas e ferramentas de descompilação de programas",
"Debuggers",
"Análise de código malicioso: vírus, backdoors, keyloggers, worms e outros",
"Ofuscação de código",
"Compactadores de código executável",
"Malware polimórfico",
"Técnicas de sandboxing",
"Linguagem Assembly"
]
},
{
"t": "Linguagens de programação",
"items": [
"Noções de linguagens de programação orientadas a objetos: objetos, classes, herança, polimorfismo, sobrecarga de métodos",
"Noções de linguagens procedurais: tipos de dados elementares e estruturados, funções e procedimentos",
"Estruturas de controle de fluxo de execução",
"Montadores, compiladores, ligadores e interpretadores",
"Linguagens C, Java, Javascript e Python",
"Desenvolvimento Web: HTML, XML, JSON, APIs REST/GraphQL",
"Análise estática de código fonte: SonarQube"
]
},
{
"t": "Estruturas de dados e algoritmos",
"items": [
"Estruturas de dados: listas, filas, pilhas e árvores",
"Métodos de acesso, busca, inserção e ordenação em estruturas de dados",
"Complexidade de algoritmos",
"Autômatos determinísticos e não-determinísticos"
]
},
{
"t": "Redes de computadores",
"items": [
"Tipos, tecnologias e topologias de redes de computadores",
"Técnicas básicas de comunicação",
"Técnicas de comutação de circuitos, pacotes e células",
"Elementos de interconexão: gateways, hubs, repetidores, bridges, switches, roteadores",
"Arquiteturas e protocolos de redes (Modelo OSI e arquitetura TCP/IP; Arquitetura cliente-servidor; Ethernet; Redes peer-to-peer (P2P); Comunicação sem fio: padrões 802.11, Bluetooth; Redes móveis de dados (celular); Protocolos IP, TCP, UDP, SCTP, ARP, TLS, SSL, OSPF, BGP, DNS, DHCP, ICMP, FTP, SFTP, SSH, HTTP, HTTPS, SMTP, IMAP, POP3)",
"Redes TOR",
"Computação em nuvem"
]
},
{
"t": "Segurança da informação",
"items": [
"Normas NBR ISO/IEC nº 27001:2022 e nº 27002:2022",
"Desenvolvimento seguro de aplicações: SDL, CLASP e OWASP Top 10",
"Segurança de contêineres: Docker, Kubernetes e runtime security",
"Autenticação e Autorização: características, fundamentos e conceitos envolvidos (Single Sign-On (SSO), SAML, OAuth 2.0, OpenId Connect (OIDC); Biometria comportamental, reconhecimento facial, análise de íris, voz, impressão digital; Protocolos de autenticação sem senha: FIDO2/WebAuthn; Múltiplos Fatores de Autenticação (MFA))",
"Malware: vírus, keylogger, trojan, spyware, backdoor, worms, rootkit, adware, fileless, ransomware",
"OSINT",
"Esteganografia",
"Recuperação de dados (Principais técnicas de recuperação de arquivos apagados em sistemas de arquivos; Ambientes de nuvem: AWS, Azure e Google Cloud)"
]
},
{
"t": "Segurança de redes de computadores",
"items": [
"Firewall, sistemas de prevenção e detecção de intrusão (IPS e IDS), antivírus, EDR, XDR, SOAR, SIEM, NAT, proxy, VPN",
"Protocolos IPSEC, DNSSEC, DMARC, DKIM, SPF",
"Monitoramento e análise de tráfego: sniffers, traffic shaping",
"Segurança de redes sem fio: EAP, WEP, WPA, WPA2, WPA3, autenticação baseada em contexto, protocolo 802.1X",
"Ataques a redes de computadores (DoS, DDoS, botnets, phishing, zero-day exploits, ping da morte, UDP Flood, MAC flooding, IP spoofing, ARP spoofing, buffer overflow, SQL injection, Cross-Site Scripting (XSS), DNS Poisoning; MITRE ATT&CK)",
"Frameworks de segurança da informação e segurança cibernética: CIS Controls e NIST CyberSecurity Framework (CSF)",
"Ameaças persistentes avançadas (APTs)"
]
},
{
"t": "Criptografia",
"items": [
"Sistemas criptográficos simétricos e assimétricos",
"Certificação digital",
"Modos de operação de cifras",
"Algoritmos RSA, AES, ECC, IDEA, Twofish, Blowfish, 3DES e RC4",
"Protocolo Diffie–Hellman",
"Hashes criptográficos: algoritmos MD5, SHA-1, SHA-2, SHA-3, colisões",
"Técnicas: força bruta, criptoanálise, canal lateral, ataques de texto conhecido/escolhido, Man-in-the-Middle (MITM)",
"Protocolo Signal",
"Blockchain",
"Criptomoedas"
]
},
{
"t": "Sistema Operacional Windows",
"items": [
"Sistemas Windows: 10/11, Server 2019/2022",
"Gerenciamento de usuários e permissões de acesso",
"Log de eventos do Windows",
"Registro do Windows"
]
},
{
"t": "Sistema Operacional Linux",
"items": [
"Características do sistema operacional Linux",
"Gerenciamento de usuários e permissões de acesso",
"Configuração, administração e logs de sistema e de serviços: proxy, correio eletrônico, servidor Web, servidor de arquivos",
"Shell e comandos"
]
},
{
"t": "Sistemas operacionais móveis: Android e iOS",
"items": [
"Arquitetura",
"Segurança: modelos de permissão, sandboxing, criptografia de dados",
"Gerenciamento de memória e processos",
"Sistemas de arquivos"
]
},
{
"t": "Governança de TI e Legislação aplicada",
"items": [
"ITIL 4: características gerais",
"Contratações de TI: Lei 14.133/2021, Instrução Normativa SGD/ME nº 94/2022",
"Marco Civil da Internet (Lei nº 12.965/2014): Responsabilidades de provedores e coleta de logs"
]
},
{
"t": "Inteligência Artificial",
"items": [
"Aprendizado de Máquina: supervisionado, não supervisionado, semi-supervisionado, aprendizado por reforço, análise preditiva",
"Redes Neurais e Deep Learning",
"LLMs e Processamento de linguagem natural",
"Inteligência Artificial Generativa",
"Deepfakes"
]
},
{
"t": "Princípios da computação forense",
"items": [
"Os crimes cibernéticos e seus vestígios",
"Identificação, isolamento, preservação e coleta de vestígio cibernético",
"Principais exames realizados em computação forense"
]
}
];
