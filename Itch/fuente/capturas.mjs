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
const angulo = v => set(195, 61, v), velocidad = v => set(180, 137, v);
const fire = () => page.mouse.click(138, 221);

await page.goto(url);
await wait(11000);
await page.mouse.move(700, 330);
await shot('1-preparar-el-tiro');

await angulo(30); await velocidad(18);
await fire(); await wait(800);
await shot('2-en-vuelo');
await wait(8500);
await angulo(8); await velocidad(40);
await fire(); await wait(8500);
await shot('3-comparar-tiros');

const download = page.waitForEvent('download', { timeout: 5000 });
await page.mouse.click(203, 263);
try { console.log(readFileSync(await (await download).path(), 'utf8').slice(0, 600)); } catch (e) { console.log('CSV:', e.message); }
await page.mouse.click(74, 263); await wait(4500);

// Lote: varían el ángulo y la velocidad
await page.mouse.click(100, 302); await wait(400); await page.mouse.click(100, 394); await wait(500);
await page.mouse.click(221, 421); await wait(300);
await page.mouse.click(226, 509); await wait(+(process.env.LOTE ?? 40000));
await page.mouse.move(110, 575); await wait(300);
await shot('4-lote');

// Cámara libre, hasta la laguna
await page.mouse.click(1259, 537); await wait(500);
await page.mouse.move(600, 300); await page.mouse.down(); await page.keyboard.down('s'); // retrocede mientras gira
for (let i = 1; i <= 60; i++) { await page.mouse.move(600 + 285 * i / 60, 300 + 6 * i / 60); await wait(18); }
await page.keyboard.up('s'); await page.mouse.up(); await wait(400);
await page.keyboard.down('w'); await wait(1500); await page.keyboard.up('w'); await wait(700);
await shot('5-camara-libre');
console.log('errores:', errors);
await browser.close();
