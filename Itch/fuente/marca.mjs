// Marca del simulador: el tiro parabólico sobre una regla. Desde la raíz: node Itch/fuente/marca.mjs
import fs from 'node:fs'; import { abrir } from './navegador.mjs';
export const color = { papel: '#F9FBFC', suave: '#E8EEF3', linea: '#C3CFDA', tinta: '#12263F', gris: '#4F6376', azul: '#1849D6', rojo: '#D9301F' };
const { papel, tinta, azul, rojo } = color;

// Isotipo en una cuadrícula de 64. La versión chica saca las marcas de la regla y engrosa los trazos.
export const isotipo = ({ chico = false, fondo = papel } = {}) => `
  <rect width="64" height="64" rx="12" fill="${tinta}"/><rect x="4" y="4" width="56" height="56" rx="8.5" fill="${fondo}"/>
  ${chico ? '' : `<path d="M11.4 47v6.4M21.7 47v4.6M32 47v6.4M42.3 47v4.6M52.6 47v6.4" stroke="${tinta}" stroke-width="2.8"/>`}
  <path d="M10 ${chico ? 49 : 47}H54" stroke="${tinta}" stroke-width="${chico ? 6 : 4.4}"/>
  <path d="M13 ${chico ? 45 : 43}Q29 -7 45 ${chico ? 31 : 33}" fill="none" stroke="${azul}" stroke-width="${chico ? 7.5 : 5.6}"/>
  <circle cx="46.5" cy="${chico ? 32 : 35}" r="${chico ? 8.5 : 6.6}" fill="${rojo}"/>`;
const svg = (w, h, dentro, vb = `0 0 ${w} ${h}`) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${vb}" width="${w}" height="${h}">${dentro}</svg>`;

if (process.argv[1]?.endsWith('marca.mjs')) {
  const letra = fs.readFileSync('Assets/_Project/UI/Fonts/B612/B612-Bold.ttf').toString('base64');
  const fuente = `<style>@font-face{font-family:B612;font-weight:700;src:url(data:font/ttf;base64,${letra})}text{font:700 60px B612}</style>`;
  const nombre = c => `<text x="164" y="58" fill="${c}">Simulador</text><text x="164" y="122" fill="${c}">balístico</text>`;
  const logo = c => svg(500, 140, `${fuente}<g transform="translate(6 6) scale(2)">${isotipo()}</g>${nombre(c)}`);
  const html = [
    ['logo', 1500, 420, logo(tinta)], ['logo-claro', 1500, 420, logo(papel)], ['isotipo', 1024, 1024, svg(64, 64, isotipo())],
    ['favicon-180', 180, 180, svg(64, 64, isotipo())], ['favicon-32', 32, 32, svg(64, 64, isotipo({ chico: true }))],
  ];
  fs.writeFileSync('Itch/logo.svg', svg(64, 64, isotipo()));
  const b = await abrir(), p = await b.newPage();
  for (const [n, w, h, s] of html) {
    await p.setViewportSize({ width: w, height: h });
    await p.setContent(`<style>*{margin:0}svg{display:block;width:${w}px;height:${h}px}</style>${s}`); await p.evaluate(() => document.fonts.ready.then(() => document.fonts.load('700 60px B612')));
    await p.screenshot({ path: `Itch/${n}.png`, omitBackground: true });
  }
  await b.close();
}
