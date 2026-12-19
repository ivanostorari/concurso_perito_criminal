# Como regerar a documentação

Os quadros de rotas, tabelas e arquivos são extraídos do próprio código, então a documentação acompanha as mudanças.

```bash
cd python && pip install -r requirements.txt && cd ..
python docs/gerar/inventario.py . docs/gerar/inventario.json      # lê rotas, tabelas e cabeçalhos dos arquivos
python docs/gerar/gerar_doc.py docs/gerar/inventario.json docs/documentacao.html
node docs/gerar/pdf.js "$PWD/docs/documentacao.html" docs/Documentacao_Plataforma_Estudos_Concurso.pdf   # requer: npm i playwright
```

Textos fixos (requisitos, refatoração, guia de manutenção) ficam no início de `gerar_doc.py`.
