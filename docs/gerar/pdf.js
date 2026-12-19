const { chromium } = require('playwright');
(async () => {
  const [entrada, saida] = process.argv.slice(2);
  const b = await chromium.launch(); const p = await b.newPage();
  await p.goto('file://' + entrada); await p.waitForTimeout(500);
  await p.pdf({ path: saida, format: 'A4', printBackground: true, displayHeaderFooter: true,
    margin: { top: '18mm', bottom: '18mm', left: '16mm', right: '16mm' },
    headerTemplate: '<div style="font:7pt Inter,sans-serif;color:#8a93a3;width:100%;padding:0 16mm;display:flex;justify-content:space-between"><span>Plataforma de Estudos para Concurso</span><span>Documentação técnica</span></div>',
    footerTemplate: '<div style="font:7pt Inter,sans-serif;color:#8a93a3;width:100%;padding:0 16mm;text-align:right"><span class="pageNumber"></span> / <span class="totalPages"></span></div>' });
  await b.close();
})();
