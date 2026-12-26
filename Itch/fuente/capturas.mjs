// Saca las capturas de la página de itch jugando la build web en Chrome.
// Uso: node capturas.mjs <url de la build> <carpeta de salida>
import { createRequire } from 'module';
import { readFileSync } from 'fs';
const require = createRequire('D:/Archivos/Unity/ModelosEmpresas/Herramientas/trailers/motor/package.json');
const { chromium } = require('playwright-core');
const [url, out] = process.argv.slice(2);

const browser = await chromium.launch({ channel: 'chrome', headless: true, args: ['--use-angle=d3d11', '--enable-gpu', '--ignore-gpu-blocklist'] });
const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: 1.5, acceptDownloads: true });
const errors = [];
page.on('console', m => { if (m.type() === 'error' || /exception/i.test(m.text())) errors.push(m.text().slice(0, 200)); });
page.on('pageerror', e => errors.push(String(e).slice(0, 200)));

const wait = ms => page.waitForTimeout(ms);
const shot = name => page.screenshot({ path: `${out}/${name}.png` });
async function set(x, y, value) {
  await page.mouse.click(x, y); await wait(150);
  await page.keyboard.press('Control+A'); await wait(100);
  for (const c of String(value)) await page.keyboard.press(c);
  await page.keyboard.press('Enter'); await wait(250);
}
const fire = () => page.mouse.click(165, 293);

await page.goto(url);
await wait(11000);
await page.mouse.move(700, 700);
await shot('1-preparar-el-tiro');

await page.mouse.click(205, 429); await wait(700);
await shot('prueba-menu');
await page.keyboard.press('Escape'); await wait(400);

await set(240, 76, 30); await set(212, 178, 18);
await fire(); await wait(800);
await shot('2-en-vuelo');
await wait(8500);
await set(240, 76, 25); await set(212, 178, 40); await set(240, 76, 8);
await fire(); await wait(1150);
await shot('prueba-impacto');
await wait(8500);
await shot('3-comparar-tiros');

const download = page.waitForEvent('download', { timeout: 5000 });
await page.mouse.click(241, 348);
try { console.log(readFileSync(await (await download).path(), 'utf8').slice(0, 600)); } catch (e) { console.log('CSV:', e.message); }
await wait(4500);

await page.mouse.click(260, 22); await wait(700);
await shot('4-desafios');
await page.keyboard.press('Escape'); await wait(500);
await shot('prueba-escape');

await set(240, 76, 85); await set(212, 178, 500);
await shot('prueba-tiro-alto');
console.log('errores:', errors);
await browser.close();
