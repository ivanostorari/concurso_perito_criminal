// Teste de fumaça da plataforma Concurso de Perito Criminal: abre todas as telas do menu e uma aula,
// no modo claro e no escuro, e falha se aparecer qualquer erro de JavaScript.
// Uso: python servidor.py (em outro terminal) e depois: node e2e.js
const { chromium } = require("playwright-core");
(async () => {
  const b = await chromium.launch({ channel: "chrome" }); let falhas = 0;
  for (const tema of ["light", "dark"]) {
    const p = await b.newPage({ colorScheme: tema }), erros = [];
    p.on("pageerror", e => erros.push(String(e)));
    await p.goto("http://127.0.0.1:5599/"); await p.waitForSelector("#nav button");
    await p.locator("text=Entendi").click({ timeout: 2000 }).catch(() => {});
    const itens = await p.locator("#nav .nav-grupo.ativo .nav-itens > button").allInnerTexts();
    for (const n of itens) { await p.locator("#nav .nav-grupo.ativo .nav-itens > button", { hasText: n }).first().click(); await p.waitForTimeout(300); }
    await p.evaluate(() => { abrirAula("pcto_ti:1.1"); render(); }); await p.waitForTimeout(300);
    const ok = itens.length >= 8 && !erros.length; if (!ok) falhas++;
    console.log(`${ok ? "ok   " : "FALHA"} ${tema}: ${itens.length} telas${erros.length ? " · erros: " + erros.join(" | ") : ""}`);
  }
  await b.close(); process.exit(falhas ? 1 : 0);
})();
