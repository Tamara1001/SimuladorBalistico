// Graba las tomas del video sobre la build web. Uso: node Trailer/grabar.mjs <toma> [url]
// Guarda también el sonido real del juego en Trailer/tomas/<toma>/juego.wav, alineado con la imagen.
import { pathToFileURL } from 'node:url'; import fs from 'node:fs'; import os from 'node:os'; import path from 'node:path'; import { execFileSync } from 'node:child_process';
const kit = process.env.TRAILERS ?? path.join(os.homedir(), '.claude/skills/trailers');
const { abrirToma } = await import(pathToFileURL(path.join(kit, 'captura/web.mjs')));
const [nombre, url = 'http://localhost:8123/'] = process.argv.slice(2), dir = `Trailer/tomas/${nombre}`;

const oir = () => { // copia todo lo que el juego manda a los parlantes
  // La música no se graba: la pone el montaje, entera y sin saltos entre tomas.
  const largo = n => n instanceof AudioBufferSourceNode && n.buffer?.duration > 30, arrancar = AudioBufferSourceNode.prototype.start;
  AudioBufferSourceNode.prototype.start = function (...a) { if (largo(this)) this.disconnect(); return arrancar.apply(this, a); };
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

// Posiciones en una ventana de 1920 × 1080, con la sección Proyectil cerrada.
const X = { angulo: a => [20 + 377 * a / 90, 131], velocidad: v => [20 + 377 * Math.log(v / 10) / Math.log(50), 245] };
const campoAngulo = [290, 91], campoVelocidad = [270, 205], disparar = [208, 331], proyectil = 453, plegar = [1888, 806];
const seccion = { cajas: 499, entorno: 545, lote: 591 }, fila = (n, i) => seccion[n] + 43 + 42 * i;
async function poner(punto, valor) { await page.mouse.click(...punto); await dormir(150); await k.press('Control+A'); for (const c of String(valor)) await k.press(c); await k.press('Enter'); await dormir(250); }
async function campo(punto, valor) { await mano.clic(punto); await k.press('Control+A'); await dormir(180); for (const c of String(valor)) { await mano.tecla(c, 50); await dormir(110); } await dormir(150); await mano.tecla('Enter', 50); await dormir(250); }
let abierta = 'proyectil';
const alternar = async n => { await page.mouse.click(100, n === 'proyectil' ? proyectil : seccion[n]); await dormir(500); };
const abrir = async n => { if (abierta) await alternar(abierta); abierta = n; if (n) await alternar(n); };
async function volar(desvio, segundos, tecla = 'w') { // arrastra la escena para girar y avanza al mismo tiempo
  const [x, y] = [1150 - desvio / 2, 420]; await page.mouse.move(x, y); await page.mouse.down(); await k.down(tecla);
  const pasos = Math.round(segundos * 60); for (let i = 1; i <= pasos; i++) { const u = i / pasos, s = u * u * (3 - 2 * u); await page.mouse.move(x + desvio * s, y + 12 * s); await dormir(1000 / 60 - 2); }
  await k.up(tecla); await page.mouse.up();
}

const tomas = {
  async tiro() { // un tiro que pasa de largo, sin grabar; después se corrige y se acierta
    await abrir(null); await poner(campoAngulo, 37); await poner(campoVelocidad, 18); await page.mouse.click(...disparar); await dormir(9000);
    await t.grabar(); marca('apuntar'); await mano.leer(500);
    await mano.arrastrar(X.angulo(37), X.angulo(15)); marca('velocidad'); await mano.leer(250);
    await mano.arrastrar(X.velocidad(18), X.velocidad(25)); await mano.leer(700);
    marca('disparo'); await mano.clic([225, 326]); await mano.leer(8000); marca('fin');
  },
  async pared() {
    await abrir('cajas'); await poner(campoAngulo, 9); await poner(campoVelocidad, 60);
    await t.grabar(); marca('cambiar'); await mano.leer(500);
    await campo([78, 562], 8); marca('columnas'); await campo([206, 563], 10); await mano.leer(900);
    marca('disparo'); await mano.clic([214, 334]); await mano.leer(9000); marca('fin');
  },
  async luna() { // con la gravedad de la Tierra queda corto; con la de la Luna llega
    await abrir('cajas'); await poner([340, 688], 80); await abrir('entorno'); await poner(campoAngulo, 34); await poner(campoVelocidad, 12);
    await t.grabar(); marca('gravedad'); await mano.leer(400);
    await campo([335, 588], '1,62'); marca('luna'); await mano.leer(900);
    marca('disparo'); await mano.clic([200, 328]); await mano.leer(14500); marca('fin');
  },
  async bala() { // cambia el tamaño del proyectil y se lo ve a escala
    await t.grabar(); marca('radio'); await mano.leer(400);
    await mano.arrastrar([240, 580], [185, 580]); marca('chica'); await mano.leer(500); await mano.arrastrar([185, 580], [252, 580]); marca('grande'); await mano.leer(1500); marca('fin');
  },
  async lote() {
    await abrir('lote'); await page.mouse.click(332, 631); await dormir(400); // «Los dos»
    for (const [x, y, v] of [[178, 674, 5], [258, 674, 45], [366, 674, 5], [178, 716, 15], [258, 716, 35], [366, 716, 5]]) await poner([x, y], v);
    await t.grabar(); marca('ejecutar'); await mano.leer(400); await mano.clic([340, 763]); await mano.leer(15500);
    marca('mejor'); await mano.clic([305, 978]); await mano.leer(2500); marca('fin');
  },
  async laguna() { // cámara libre
    await page.mouse.click(...plegar); await dormir(500); await volar(420, 1.2, 's');
    await t.grabar(); marca('volar'); await volar(170, 3.4); await mano.leer(900); marca('fin');
  },
  async trenes() {
    await page.mouse.click(...plegar); await dormir(500); await volar(-640, 1.2, 'd');
    await t.grabar(); marca('volar'); await volar(-170, 2.6); await mano.leer(900); marca('fin');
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
