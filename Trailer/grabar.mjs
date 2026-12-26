// Graba las tomas del video sobre la build web. Uso: node Trailer/grabar.mjs <toma> [url]
// Guarda también el sonido real del juego en Trailer/tomas/<toma>/juego.wav, alineado con la imagen.
import { pathToFileURL } from 'node:url'; import fs from 'node:fs'; import os from 'node:os'; import path from 'node:path'; import { execFileSync } from 'node:child_process';
const kit = process.env.TRAILERS ?? path.join(os.homedir(), '.claude/skills/trailers');
const { abrirToma } = await import(pathToFileURL(path.join(kit, 'captura/web.mjs')));
const [nombre, url = 'http://localhost:8123/'] = process.argv.slice(2), dir = `Trailer/tomas/${nombre}`;

const oir = () => { // copia todo lo que el juego manda a los parlantes
  const conectar = AudioNode.prototype.connect;
  AudioNode.prototype.connect = function (destino, ...resto) {
    if (destino instanceof AudioDestinationNode) {
      const c = this.context;
      if (!c.__copia) { c.__copia = c.createMediaStreamDestination(); const vivo = c.createConstantSource(); vivo.offset.value = 1e-5; conectar.call(vivo, c.__copia); vivo.start(); /* sin esto, los silencios no se graban */ const g = new MediaRecorder(c.__copia.stream), partes = []; g.ondataavailable = e => partes.push(e.data); g.onstart = () => { window.__audio = { parar: () => new Promise(r => { g.onstop = async () => { const f = new FileReader(); f.onload = () => r(f.result.split(',')[1]); f.readAsDataURL(new Blob(partes)); }; g.stop(); }) }; }; g.start(); }
      conectar.call(this, c.__copia);
    }
    return conectar.call(this, destino, ...resto);
  };
};
const t = await abrirToma({ url, salida: dir, perfil: 'natural', semilla: 11, inicio: [900, 640], preparar: p => p.addInitScript(oir) });
const { page, mano, marca } = t, k = page.keyboard, dormir = mano.dormir;
await dormir(11000);

const X = { angulo: a => [28.5 + 4.883 * a, 166], velocidad: v => [28.5 + 439.5 * Math.log(v / 10) / Math.log(50), 321] };
const disparar = [262, 447], seccion = { proyectil: 594, blanco: 645, entorno: 698, lote: 750 };
async function poner(x, y, valor) { await page.mouse.click(x, y); await dormir(150); await k.press('Control+A'); for (const c of String(valor)) await k.press(c); await k.press('Enter'); await dormir(250); }
async function campo(x, y, valor) { await mano.clic([x, y]); await k.press('Control+A'); await dormir(180); for (const c of String(valor)) { await mano.tecla(c, 50); await dormir(110); } await dormir(150); await mano.tecla('Enter', 50); await dormir(250); }
const abrir = async n => { await page.mouse.click(100, seccion.proyectil); await dormir(500); if (n) { await page.mouse.click(100, seccion[n]); await dormir(600); } };

const tomas = {
  async tiro() { // un tiro que pasa de largo, sin grabar; después se corrige y se acierta
    await abrir(); await poner(360, 114, 37); await poner(330, 267, 18); await page.mouse.click(...disparar); await dormir(9000);
    await t.grabar(); marca('apuntar'); await mano.leer(500);
    await mano.arrastrar(X.angulo(37), X.angulo(15)); marca('velocidad'); await mano.leer(250);
    await mano.arrastrar(X.velocidad(18), X.velocidad(25)); await mano.leer(700);
    marca('disparo'); await mano.clic([285, 441]); await mano.leer(8000); marca('fin');
  },
  async pared() {
    await abrir('blanco'); await poner(360, 114, 9); await poner(330, 267, 60);
    await t.grabar(); marca('cambiar'); await mano.leer(500);
    await campo(118, 723, 8); marca('columnas'); await campo(268, 721, 10); await mano.leer(900);
    marca('disparo'); await mano.clic([270, 452]); await mano.leer(9000); marca('fin');
  },
  async luna() { // con la gravedad de la Tierra queda corto; con la de la Luna llega
    await abrir('blanco'); await poner(400, 874, 80); await page.mouse.click(100, seccion.blanco); await dormir(500); await page.mouse.click(100, seccion.entorno); await dormir(600);
    await poner(360, 114, 34); await poner(330, 267, 12);
    await t.grabar(); marca('gravedad'); await mano.leer(400);
    await campo(388, 751, '1,62'); marca('luna'); await mano.leer(900);
    marca('disparo'); await mano.clic([250, 445]); await mano.leer(14500); marca('fin');
  },
  async lote() {
    await abrir('lote'); await poner(212, 828, 10); await poner(320, 828, 40); await poner(424, 828, 5); await poner(212, 906, 20); await poner(320, 906, 40); await poner(424, 906, 10);
    await t.grabar(); marca('ejecutar'); await mano.leer(400); await mano.clic([414, 968]); await mano.leer(14000); marca('fin');
  },
};
await tomas[nombre]();
marca('sinc');
const audio = await page.evaluate(async () => window.__audio ? { datos: await window.__audio.parar() } : null);
await t.cerrar();
if (!audio) console.log('SIN AUDIO'); else {
  // El navegador no graba nada hasta el primer clic, así que se alinea por el final, que es la marca 'sinc'.
  const toma = JSON.parse(fs.readFileSync(`${dir}/toma.json`)), entero = `${dir}/_entero.wav`;
  fs.writeFileSync(`${dir}/juego.webm`, Buffer.from(audio.datos, 'base64'));
  execFileSync('ffmpeg', ['-v', 'error', '-y', '-i', `${dir}/juego.webm`, '-ar', '48000', '-ac', '2', '-c:a', 'pcm_s16le', entero]);
  const largo = (fs.statSync(entero).size - 78) / (48000 * 4), salto = largo - toma.marcas.sinc;
  execFileSync('ffmpeg', ['-v', 'error', '-y', '-ss', String(Math.max(0, salto)), '-i', entero, `${dir}/juego.wav`]); fs.unlinkSync(entero);
  console.log('audio desde', salto.toFixed(2));
}
