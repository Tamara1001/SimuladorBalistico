// Corta el sonido real de cada toma según el plan. Uso: node Trailer/sonido.mjs
import fs from 'node:fs'; import { execFileSync } from 'node:child_process';
const plan = JSON.parse(fs.readFileSync('Trailer/plan.json')); fs.mkdirSync('Trailer/sonido', { recursive: true });
for (const e of plan.escenas) for (const s of e.sonidos ?? []) {
  const f = e.fuente, marcas = JSON.parse(fs.readFileSync(`Trailer/${f.archivo}/toma.json`)).marcas, [m, mas = 0] = String(f.desde).split('+');
  const desde = (marcas[m] ?? Number(m)) + Number(mas) - .07; // el sonido grabado se adelanta unos 70 ms a la imagen
  execFileSync('ffmpeg', ['-v', 'error', '-y', '-ss', String(desde), '-t', String(e.dur), '-i', `Trailer/${f.archivo}/juego.wav`, '-af', `afade=t=in:d=0.02,afade=t=out:st=${e.dur - .25}:d=0.25`, `Trailer/${s.archivo}`]);
}
