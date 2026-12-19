# Concurso de Perito Criminal — plataforma de estudos (PC-TO 2027)

Plataforma de estudos só para o cargo de **Perito Oficial de Polícia Civil do Tocantins — Área 3 (Ciência da Computação,
Engenharia da Computação, Sistemas de Informação)**. Edital nº 1 – PCTO – Perito Oficial, de 17/12/2026, banca Cebraspe;
prova em 18/04/2027.

É uma cópia separada do `ivanostorari/projeto_app` (build 06fe3a3), só com o concurso da PC-TO e cores próprias
(azul-marinho pericial e âmbar). Os dados do aluno ficam no navegador com o prefixo `perito-`, separados da outra plataforma.

## O que já existe
- Telas: Visão geral, Conteúdo programático, Prioridades 80/20, Plano de estudos, Matérias, Revisões, Caderno de erros e Simulados.
- Conteúdo programático do item 19 do edital: 45 tópicos gerais (P1, 30 questões) e 88 específicos da Área 3 (P2, 50 questões);
  mínimo de 40 dos 80 pontos objetivos.
- **Só a estrutura**: uma aula por tópico, ainda sem resumo, questões, material ou apostila (aviso "Conteúdo em preparação").

## Onde colocar o conteúdo
- `prototipo/conteudo/grade_pcto.js`: tópicos do edital (não mude a ordem: a marcação do aluno usa a posição).
- `prototipo/conteudo/pcto.js`: uma linha por aula. Para preencher, troque o `""` e o `[]` por
  `[código, título, resumo, ["ponto-chave", ...], "dica de prova"]`.
- Questões: crie `prototipo/conteudo/questoes_pcto_<bloco>.js` com `QUESTOES["pcto_ti:1.1"] = [[enunciado, [alternativas], índice da correta, resolução], ...]`.
- Material completo: `prototipo/conteudo/material_pcto_<bloco>.js` com `MATERIAL["pcto_ti:1.1"] = [...]`.

## Gerar e testar
```
cd prototipo
python build.py            # gera public/index.html e atualiza a CSP em vercel.json
cd testes && npm install && python servidor.py   # em outro terminal: node e2e.js
```

## Branches
- `main`: versão de produção (é a que vai para o ar).
- `alteracao`: onde entram as mudanças; depois de testar, junte na `main`.
