// Arma portada fija, banner y social sobre las tomas de la escena. Desde la raíz: node Itch/fuente/piezas.mjs
import fs from 'node:fs'; import path from 'node:path'; import { pathToFileURL } from 'node:url';
import { abrir } from './navegador.mjs'; import { color, isotipo } from './marca.mjs';
const url = f => pathToFileURL(path.resolve(f)).href;
const css = `@font-face{font-family:B;src:url(${url('Assets/_Project/UI/Fonts/B612/B612-Regular.ttf')})}@font-face{font-family:B;font-weight:700;src:url(${url('Assets/_Project/UI/Fonts/B612/B612-Bold.ttf')})}
*{box-sizing:border-box;margin:0}body{font-family:B;color:${color.tinta};overflow:hidden}.toma{position:absolute;inset:0;background-size:cover}.portada{top:-48px;bottom:48px}.hero{left:480px;background-size:1728px;background-position:-186px -172px}
.panel{position:absolute;left:0;top:0;bottom:0;width:484px;background:${color.papel};border-right:4px solid ${color.tinta}}
.nombre{position:absolute;display:flex;align-items:center;font-weight:700;line-height:.98}.nombre svg{flex:none}.franja{position:absolute;left:0;right:0;bottom:0;height:90px;display:flex;align-items:center;justify-content:center;gap:16px;background:${color.papel};border-top:4px solid ${color.tinta};font-weight:700;font-size:47px}p{position:absolute;background:${color.papel};border:solid ${color.tinta}}`;
const marca = (px, estilo) => `<div class="nombre" style="font-size:${px}px;gap:${px * .3}px;${estilo}"><svg viewBox="0 0 64 64" width="${px * 1.9}" height="${px * 1.9}">${isotipo()}</svg><div>Simulador<br>balístico</div></div>`;
// Portada: el nombre va en una franja, como en la interfaz, y la toma sube para que no la tape.
const franja = `<div class="franja"><svg viewBox="0 0 64 64" width="62" height="62">${isotipo()}</svg>Simulador balístico</div>`;
// Hero: es bajo y no deja cielo para el nombre, que va en un panel como el de la interfaz.
const piezas = {
  'hero.png': [1920, 400, 'hero', `<div class="panel"></div>` + marca(55, 'left:46px;top:148px'), 'banner'],
  'portada-fija.png': [630, 500, 'portada', franja],
  'banner.png': [1920, 640, 'banner', marca(96, 'left:90px;top:40px')],
  'social.png': [1200, 630, 'social', marca(88, 'left:60px;top:52px') + `<p style="right:46px;bottom:42px;font-size:27px;padding:13px 20px;border-width:3px">Jugalo en el navegador: tamara1001.itch.io</p>`],
};
const b = await abrir(), p = await b.newPage(), tmp = 'Itch/fuente/_pagina.html';
for (const [n, [w, h, toma, dentro, imagen = toma]] of Object.entries(piezas)) {
  fs.writeFileSync(tmp, `<meta charset="utf-8"><style>${css}</style><div class="toma ${toma}" style="background-image:url(${url(`Itch/fuente/tomas/${imagen}.png`)})"></div>${dentro}`);
  await p.setViewportSize({ width: w, height: h }); await p.goto(url(tmp)); await p.evaluate(() => document.fonts.ready);
  await p.screenshot({ path: `Itch/${n}` });
}
// El nombre suelto, para superponerlo a los cuadros de la portada animada.
fs.writeFileSync(tmp, `<meta charset="utf-8"><style>${css}</style>${piezas['portada-fija.png'][3]}`);
await p.setViewportSize({ width: 630, height: 500 }); await p.goto(url(tmp)); await p.evaluate(() => document.fonts.ready);
await p.screenshot({ path: 'Itch/fuente/tomas/nombre.png', omitBackground: true });
await b.close(); fs.unlinkSync(tmp);
