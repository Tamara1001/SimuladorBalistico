#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Sintetizador de audio para un juego ilustrado y soleado
de un cañón en un salar andino.

Uso:
    python Audio/sintetizar.py <carpeta_salida>

Genera WAV PCM 16 bits mono (efectos) y estéreo (música), 44100 Hz.
Determinista (semilla fija). Vectorizado con numpy.
"""

import sys
import os
import math
import numpy as np
from scipy import signal as sps
from scipy.io import wavfile

SR = 44100
SEED = 20240517
rng = np.random.default_rng(SEED)

# ---------------------------------------------------------------- utilidades

def t_axis(dur):
    """Vector de tiempos."""
    n = int(round(dur * SR))
    return np.arange(n, dtype=np.float64) / SR, n

def fade_in_out(x, fin_s=0.002, fout_s=0.008):
    """Fundido suave de entrada y salida para evitar clics."""
    x = np.asarray(x, dtype=np.float64).copy()
    n = len(x)
    ni = min(int(fin_s * SR), n // 2)
    no = min(int(fout_s * SR), n // 2)
    if ni > 0:
        x[:ni] *= np.linspace(0.0, 1.0, ni) ** 1.5
    if no > 0:
        x[-no:] *= np.linspace(1.0, 0.0, no) ** 1.5
    return x

def normaliza(x, pico=0.89):
    """Normaliza al pico indicado. Si x es silencio, devuelve tal cual."""
    m = np.max(np.abs(x)) if len(x) else 0.0
    if m < 1e-12:
        return x
    return x * (pico / m)

def guarda_wav(path, data, sr=SR):
    """Escribe WAV PCM 16 bits. data puede ser 1D o 2D (frames, canales)."""
    if data.ndim == 1:
        x = np.clip(data, -1.0, 1.0)
        pcm = (x * 32767.0).astype(np.int16)
        wavfile.write(path, sr, pcm)
    else:
        x = np.clip(data, -1.0, 1.0)
        pcm = (x * 32767.0).astype(np.int16)
        wavfile.write(path, sr, pcm)

def un_polo_aa(x, cutoff):
    """Filtro de un polo simple (vectorizado, sin loops)."""
    if cutoff >= SR / 2 - 1:
        return x
    a = math.exp(-2.0 * math.pi * cutoff / SR)
    b = 1.0 - a
    # y[n] = b*x[n] + a*y[n-1]  -> se puede hacer con lfilter
    return sps.lfilter([b], [1.0, -a], x)

def lowpass(x, cutoff, order=2):
    """Filtro Butterworth pasa-bajos con sosfiltfilt (sin desfase)."""
    if cutoff >= SR / 2 - 1:
        return x
    sos = sps.butter(order, cutoff / (SR / 2), btype='low', output='sos')
    return sps.sosfiltfilt(sos, x)

def highpass(x, cutoff, order=2):
    sos = sps.butter(order, cutoff / (SR / 2), btype='high', output='sos')
    return sps.sosfiltfilt(sos, x)

def bandpass(x, f1, f2, order=2):
    sos = sps.butter(order, [f1 / (SR / 2), f2 / (SR / 2)], btype='band', output='sos')
    return sps.sosfiltfilt(sos, x)

def env_ad(n, attack, decay, curve=2.0):
    """Envolvente ataque/decaimiento exponencial."""
    t = np.arange(n, dtype=np.float64) / SR
    a = np.clip(t / max(attack, 1e-6), 0.0, 1.0)
    d = np.exp(-np.clip(t - attack, 0.0, None) / max(decay, 1e-6)) ** curve
    return a * d

def nota_a_freq(nombre):
    """Nota tipo 'A4', 'C#5', 'Bb3' -> frecuencia en Hz."""
    if isinstance(nombre, (int, float)):
        return float(nombre)
    base = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}
    n = nombre.strip()
    letra = n[0].upper()
    i = 1
    semis = base[letra]
    while i < len(n) and n[i] in '#b':
        semis += 1 if n[i] == '#' else -1
        i += 1
    octava = int(n[i:])
    midi = (octava + 1) * 12 + semis
    return 440.0 * (2.0 ** ((midi - 69) / 12.0))

def semitonos(freq, semis):
    return freq * (2.0 ** (semis / 12.0))

# ------------------------------------------------------------ instrumentos

def karplus_strong(f0, dur, amp=1.0, bright=0.5, rng_local=None):
    """
    Cuerda pulsada estilo charango, vectorizada.
    Genera una señal mediante suma de armónicos con decaimientos por armónico
    (aproximación controlada que suena a cuerda pulsada).
    """
    if rng_local is None:
        rng_local = rng
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # Armónicos con decaimiento creciente
    nh = max(4, int(24 - f0 / 80))
    nh = min(nh, 28)
    out = np.zeros(n, dtype=np.float64)
    for k in range(1, nh + 1):
        fk = f0 * k
        if fk > SR * 0.45:
            break
        dec = (0.9 + 1.6 * k / nh) * (0.5 + 0.7 * (1.0 - bright))
        amp_k = (1.0 / (k ** (1.3 + 0.4 * (1.0 - bright)))) * (1.0 + 0.15 * rng_local.standard_normal())
        fade_k = np.exp(-t / max(dec * dur, 1e-3))
        out += amp_k * fade_k * np.sin(2.0 * np.pi * fk * t + rng_local.uniform(0, 2 * np.pi))
    # Ataque rápido con ruido muy breve (uña)
    n_att = max(1, int(0.002 * SR))
    at = np.zeros(n, dtype=np.float64)
    at[:n_att] = rng_local.standard_normal(n_att) * np.linspace(1.0, 0.0, n_att) * 0.35
    at = lowpass(at, 5000)
    out = out + at
    # Envolvente general
    out *= env_ad(n, 0.002, dur * 0.9, 1.2)
    return normaliza(out, 1.0) * amp

def marimba(f0, dur, amp=1.0, rng_local=None):
    """Marimba/kalimba: suma de pocos parciales con decaimientos distintos."""
    if rng_local is None:
        rng_local = rng
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # Parciales típicos de marimba (relativamente inarmónicos suaves)
    ratios = [1.0, 3.97, 9.2, 16.0]
    amps   = [1.0, 0.24, 0.05, 0.02]
    decs   = [0.42, 0.10, 0.04, 0.02]
    out = np.zeros(n, dtype=np.float64)
    for r, a, d in zip(ratios, amps, decs):
        fk = f0 * r
        if fk > SR * 0.45:
            continue
        env = np.exp(-t / max(d * dur, 1e-3))
        out += a * env * np.sin(2.0 * np.pi * fk * t + rng_local.uniform(0, 2 * np.pi))
    # Golpe inicial
    n_att = max(1, int(0.004 * SR))
    at = rng_local.standard_normal(n_att) * np.linspace(1.0, 0.0, n_att) * 0.2
    at = bandpass(at, 800, 6000)
    out[:n_att] += at
    out *= env_ad(n, 0.001, dur * 0.8, 1.0)
    return normaliza(out, 1.0) * amp

def flauta(f0, dur, amp=1.0, rng_local=None):
    """Quena/flauta: seno con armónicos suaves, vibrato de 5 Hz tardío y aire."""
    if rng_local is None:
        rng_local = rng
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # Vibrato que entra tarde
    vib_depth = 0.010 * np.clip((t - 0.15) / 0.3, 0.0, 1.0)
    vib = vib_depth * np.sin(2.0 * np.pi * 5.0 * t)
    # Armónicos suaves
    out = np.zeros(n, dtype=np.float64)
    for k, a in [(1, 1.0), (2, 0.28), (3, 0.10), (4, 0.04)]:
        fk = f0 * k
        if fk > SR * 0.45:
            continue
        fase = 2.0 * np.pi * fk * t + k * vib * 2.0 * np.pi
        out += a * np.sin(fase + rng_local.uniform(0, 2 * np.pi))
    # Aire
    aire = rng_local.standard_normal(n)
    aire = bandpass(aire, 3000, 9000) * 0.03
    out = out + aire
    out *= env_ad(n, 0.04, dur * 0.9, 1.0)
    return normaliza(out, 1.0) * amp

def bajo_redondo(f0, dur, amp=1.0, rng_local=None):
    """Bajo redondo: seno + 2do armónico suave, con envolvente simple."""
    if rng_local is None:
        rng_local = rng
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    out = np.sin(2.0 * np.pi * f0 * t) + 0.25 * np.sin(2.0 * np.pi * 2.0 * f0 * t)
    out *= env_ad(n, 0.005, dur * 0.7, 1.0)
    return normaliza(out, 1.0) * amp

def bombo_leguero(dur=0.35, amp=1.0, rng_local=None):
    """Bombo: seno 70 -> 50 Hz con decaimiento."""
    if rng_local is None:
        rng_local = rng
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    f = 70.0 + (50.0 - 70.0) * np.clip(t / 0.08, 0.0, 1.0)
    fase = 2.0 * np.pi * np.cumsum(f) / SR
    out = np.sin(fase) * env_ad(n, 0.002, 0.12, 1.5)
    # golpe
    n_att = int(0.005 * SR)
    at = rng_local.standard_normal(n_att) * np.linspace(1.0, 0.0, n_att) * 0.3
    out[:n_att] += lowpass(at, 2000)
    return normaliza(out, 1.0) * amp

def semillas(dur=0.05, amp=1.0, rng_local=None):
    """Semillas: ruido pasa-altos muy corto."""
    if rng_local is None:
        rng_local = rng
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    x = rng_local.standard_normal(n)
    x = highpass(x, 4000, order=2)
    x *= env_ad(n, 0.001, 0.012, 1.5)
    return normaliza(x, 1.0) * amp

def palma_aro(dur=0.09, amp=1.0, rng_local=None):
    """Palma/aro suave: ruido pasa-banda corto."""
    if rng_local is None:
        rng_local = rng
    n = int(dur * SR)
    x = rng_local.standard_normal(n)
    x = bandpass(x, 1200, 4000, order=2)
    x *= env_ad(n, 0.001, 0.025, 1.5)
    return normaliza(x, 1.0) * amp

def colchon(f0, dur, amp=1.0, rng_local=None):
    """Dos sierras desafinadas filtradas, colchón cálido."""
    if rng_local is None:
        rng_local = rng
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float64) / SR
    det = 1.0 + rng_local.uniform(0.002, 0.006)
    s1 = sps.sawtooth(2.0 * np.pi * f0 * t)
    s2 = sps.sawtooth(2.0 * np.pi * f0 * det * t + 0.7)
    x = 0.5 * (s1 + s2)
    x = lowpass(x, 800, order=2)
    x = highpass(x, 60, order=2)
    x *= env_ad(n, 0.12, dur * 0.9, 1.0)
    return normaliza(x, 1.0) * amp

# ------------------------------------------------------------ efectos

def ef_canon():
    dur, n = 1.9, int(1.9 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # Cuerpo: barrido 150 -> 38 Hz con saturación
    f = 150.0 + (38.0 - 150.0) * np.clip(t / 0.35, 0.0, 1.0)
    fase = 2.0 * np.pi * np.cumsum(f) / SR
    cuerpo = np.tanh(1.8 * np.sin(fase)) * 0.9
    cuerpo *= env_ad(n, 0.004, 0.35, 1.6)
    # Transitorio seco de 6 ms de ruido
    n_tr = int(0.006 * SR)
    tr = rng.standard_normal(n_tr) * np.linspace(1.0, 0.0, n_tr) ** 2
    tr = lowpass(tr, 6000)
    trans = np.zeros(n); trans[:n_tr] = tr
    # Capa de ruido pasabajos que se cierra de 4000 a 200
    ruido = rng.standard_normal(n)
    # filtro variable por bloques (evitamos loop por muestra)
    bloques = 64
    tam = n // bloques
    ruido_f = np.zeros(n)
    for i in range(bloques):
        f0 = 4000.0 + (200.0 - 4000.0) * (i / max(bloques - 1, 1))
        a, b = i * tam, (i + 1) * tam if i < bloques - 1 else n
        seg = ruido[a:b]
        f0 = max(f0, 100.0)
        ruido_f[a:b] = lowpass(seg, f0, order=2)
    ruido_f *= env_ad(n, 0.002, 0.30, 1.4) * 0.55
    # Golpe metálico corto
    met = np.zeros(n)
    for fk in (420.0, 987.0, 1630.0):
        env = np.exp(-t / 0.12)
        met += np.sin(2.0 * np.pi * fk * t + rng.uniform(0, 2 * np.pi)) * env
    met *= 0.08
    # Cola de eco abierto (3 repeticiones)
    base = cuerpo + ruido_f + trans + met
    out = base.copy()
    for delay, g, cut in [(0.23, 0.45, 3500), (0.47, 0.26, 2200), (0.80, 0.14, 1400)]:
        d = int(delay * SR)
        if d < n:
            eco = np.zeros(n)
            eco[d:] = base[:n - d]
            eco = lowpass(eco, cut, order=2)
            out += g * eco
    out = fade_in_out(out, 0.001, 0.008)
    return normaliza(out, 0.89)

def ef_madera(idx):
    """Golpe de cajón de madera, variante idx 0..5 (grave a aguda)."""
    dur, n = 0.35, int(0.35 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # Afinación base: de grave a aguda
    base_f = 170.0 * (2.0 ** (idx * 0.30))
    # 5 modos inarmónicos entre 170 y 1900
    ratios = [1.0, 2.31, 3.77, 5.42, 7.91]
    # Ajustar para que siempre estén en rango razonable
    scale = base_f / ratios[0] if ratios[0] != 1.0 else base_f
    out = np.zeros(n)
    for i, r in enumerate(ratios):
        fk = base_f * r
        if fk > 5000:
            continue
        dec = 0.18 - 0.02 * i + 0.03 * rng.uniform(-0.5, 0.5)
        dec = max(dec, 0.04)
        amp = 1.0 / (1.0 + 1.2 * i)
        fase = 2.0 * np.pi * fk * t + rng.uniform(0, 2 * np.pi)
        out += amp * np.exp(-t / dec) * np.sin(fase)
    # Clic de ruido pasabanda de 5 ms
    n_cl = max(1, int(0.005 * SR))
    cl = rng.standard_normal(n_cl) * np.linspace(1.0, 0.0, n_cl) ** 2
    cl = bandpass(cl, 1500, 6000, order=2)
    out[:n_cl] += cl * 0.6
    # Cuerpo hueco (resonancia baja)
    fc = base_f * 0.7
    hueco = np.sin(2.0 * np.pi * fc * t) * np.exp(-t / 0.15) * 0.25
    out += hueco
    out *= env_ad(n, 0.001, dur * 0.85, 1.2)
    out *= np.exp(-np.arange(n) / (0.045 * SR)) * 0.85 + 0.15 * np.exp(-np.arange(n) / (0.09 * SR))  # seco, sin campaneo
    return normaliza(fade_in_out(out, 0.001, 0.008), 0.89)

def ef_derrumbe():
    dur, n = 1.6, int(1.6 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    out = np.zeros(n)
    # Muchas maderas chicas superpuestas con densidad que decae
    for i in range(28):
        # tiempos distribuidos más densos al principio
        tt = (i / 28.0) ** 1.6 * 1.1
        start = int(tt * SR)
        if start >= n:
            continue
        dur_m = 0.12 + 0.10 * rng.uniform()
        nn = min(int(dur_m * SR), n - start)
        if nn <= 0:
            continue
        tm = np.arange(nn) / SR
        f0 = rng.uniform(200, 1600)
        mod = np.zeros(nn)
        for r in (1.0, 2.11, 3.63, 5.4):
            fk = f0 * r
            if fk > 8000:
                continue
            mod += np.sin(2.0 * np.pi * fk * tm + rng.uniform(0, 2 * np.pi)) * np.exp(-tm / (0.03 + 0.02 * r))
        n_cl = max(1, int(0.004 * SR))
        mod[:n_cl] += rng.standard_normal(n_cl) * 0.5
        amp = 0.5 * (1.0 - 0.6 * (tt / 1.1)) * rng.uniform(0.6, 1.0)
        out[start:start + nn] += mod * amp * 0.35
    # Fondo grave de ruido
    fondo = rng.standard_normal(n)
    fondo = lowpass(fondo, 200, order=2)
    fondo *= np.exp(-t / 0.6) * 0.5
    out = out + fondo
    out *= env_ad(n, 0.002, dur * 0.9, 1.1)
    return normaliza(fade_in_out(out, 0.001, 0.008), 0.89)

def ef_suelo():
    dur, n = 0.7, int(0.7 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # Golpe sordo: seno 80 -> 42 Hz
    f = 80.0 + (42.0 - 80.0) * np.clip(t / 0.08, 0.0, 1.0)
    fase = 2.0 * np.pi * np.cumsum(f) / SR
    golpe = np.sin(fase) * env_ad(n, 0.003, 0.12, 1.4)
    # Crujido de arena granular
    cruj = rng.standard_normal(n)
    cruj = bandpass(cruj, 1500, 5000, order=2)
    cruj *= np.exp(-t / 0.25) ** 1.3
    # Modular con un tren de pulsos aleatorios para efecto granular
    gr = (rng.random(n) < 0.003).astype(np.float64)
    gr = lowpass(gr, 3000, order=1)
    cruj = cruj * (0.6 + 0.4 * gr / (np.max(np.abs(gr)) + 1e-9))
    out = golpe + 0.6 * cruj
    out *= env_ad(n, 0.002, dur * 0.9, 1.1)
    return normaliza(fade_in_out(out, 0.001, 0.008), 0.89)

def ef_clic():
    dur, n = 0.06, int(0.06 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    # Marimba apagada a 900 Hz
    f0 = 900.0
    x = np.sin(2.0 * np.pi * f0 * t) * np.exp(-t / 0.018)
    x += 0.3 * np.sin(2.0 * np.pi * f0 * 2.0 * t) * np.exp(-t / 0.010)
    # Pequeño toque de ruido
    n_cl = max(1, int(0.002 * SR))
    x[:n_cl] += rng.standard_normal(n_cl) * np.linspace(1.0, 0.0, n_cl) * 0.15
    x *= env_ad(n, 0.0008, 0.02, 1.3)
    return normaliza(fade_in_out(x, 0.001, 0.008), 0.89)

def ef_paso():
    dur, n = 0.03, int(0.03 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    x = np.sin(2.0 * np.pi * 1500.0 * t) * np.exp(-t / 0.005)
    x += 0.2 * np.sin(2.0 * np.pi * 3600.0 * t) * np.exp(-t / 0.003)
    return normaliza(fade_in_out(x, 0.0005, 0.008), 0.89)

def ef_aparecer():
    dur, n = 0.28, int(0.28 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    f = 260.0 + 380.0 * (1.0 - np.exp(-t / 0.05))
    x = np.sin(2.0 * np.pi * np.cumsum(f) / SR) * env_ad(n, 0.006, 0.06, 1.0)
    x += 0.12 * bandpass(rng.standard_normal(n), 900, 3500) * np.exp(-t / 0.05)
    return normaliza(fade_in_out(x, 0.001, 0.008), 0.89)

def con_eco(x, demoras=(0.09, 0.17, 0.26), cae=0.35):
    """Reverberación corta para los avisos."""
    y = x.copy()
    for i, d in enumerate(demoras):
        k = int(d * SR)
        y[k:] += lowpass(x, 3000)[:-k] * cae ** (i + 1)
    return y

def frase(notas, dur, largo):
    """Notas de marimba: (segundo, nota, volumen)."""
    n = int(dur * SR)
    x = np.zeros(n)
    for s, nota, vol in notas:
        m = marimba(nota_a_freq(nota), largo, vol)
        i = int(s * SR); k = min(len(m), n - i)
        x[i:i + k] += m[:k]
    return normaliza(fade_in_out(con_eco(x), 0.001, 0.05), 0.89)

def ef_logro():
    return frase([(0, 'G4', .7), (.11, 'B4', .75), (.22, 'D5', .8), (.33, 'G5', 1), (.55, 'D5', .35), (.66, 'G5', .5)], 1.6, 0.8)

def ef_fallo():
    return frase([(0, 'A4', .8), (.16, 'F4', .7)], 0.6, 0.35)

# ------------------------------------------------------------ música

BPM, COMPASES = 104, 32
NEGRA = 60.0 / BPM
LARGO = int(round(COMPASES * 4 * NEGRA * SR))

ACORDES = {'Am': ('A', 'C', 'E'), 'F': ('F', 'A', 'C'), 'C': ('C', 'E', 'G'), 'G': ('G', 'B', 'D')}
A = ['Am', 'F', 'C', 'G', 'Am', 'F', 'G', 'C']
B = ['F', 'G', 'Am', 'C', 'F', 'G', 'Am', 'Am']
FORMA = A + A + B + A

# Melodía por compás: (tiempo en negras, nota, largo en negras)
TEMA = [
    [(0, 'E5', 1), (1.5, 'D5', .5), (2, 'C5', 1), (3, 'A4', 1)],
    [(0.5, 'C5', .5), (1, 'D5', 1), (2, 'C5', 1.5)],
    [(0, 'E5', 1), (1.5, 'G5', .5), (2, 'E5', 1), (3, 'D5', .5), (3.5, 'C5', .5)],
    [(0, 'D5', 2.5)],
    [(0, 'E5', 1), (1.5, 'D5', .5), (2, 'C5', 1), (3, 'A4', 1)],
    [(0.5, 'C5', .5), (1, 'A4', 1), (2, 'C5', 1), (3, 'D5', 1)],
    [(0, 'E5', .75), (.75, 'D5', .75), (1.5, 'B4', .5), (2, 'D5', 1.5)],
    [(0, 'C5', 2.5)],
]
PUENTE = [
    [(0, 'A5', 2), (2, 'G5', 1), (3, 'F5', 1)],
    [(0, 'G5', 2.5), (3, 'D5', 1)],
    [(0, 'E5', 2), (2, 'G5', 1), (3, 'A5', 1)],
    [(0, 'G5', 3)],
    [(0, 'A5', 1.5), (1.5, 'C6', 1.5), (3, 'A5', 1)],
    [(0, 'G5', 1.5), (1.5, 'E5', .5), (2, 'D5', 1.5)],
    [(0, 'E5', 3.5)],
    [(1, 'A4', .5), (1.5, 'C5', .5), (2, 'D5', .5), (2.5, 'E5', 1)],
]

def musica():
    azar = np.random.default_rng(SEED + 1)
    pistas = {k: np.zeros((LARGO, 2)) for k in ('cuerda', 'marimba', 'flauta', 'bajo', 'golpes', 'colchon')}
    cache = {}

    def sonido(tipo, funcion, freq, dur):
        """Cada nota se sintetiza una vez y se reutiliza."""
        clave = (tipo, round(freq, 1), round(dur, 3))
        if clave not in cache:
            cache[clave] = funcion(freq, dur, 1.0, np.random.default_rng(len(cache)))
        return cache[clave]

    def poner(pista, x, negras, vol, paneo=0.0, humano=0.006):
        """Suma en círculo: lo que pasa del final cae al principio y el bucle no tiene costura."""
        inicio = int((negras * NEGRA + azar.uniform(-humano, humano)) * SR)
        idx = (inicio + np.arange(len(x))) % LARGO
        ang = (paneo + 1) * np.pi / 4
        x = x * vol * azar.uniform(0.88, 1.08)
        pistas[pista][idx, 0] += x * np.cos(ang)
        pistas[pista][idx, 1] += x * np.sin(ang)

    def melodia(pista, tipo, funcion, compas, notas, vol, paneo, sostenido):
        for (b, nota, largo) in notas:
            dur = largo * NEGRA * (1.05 if sostenido else 1) + (0.08 if sostenido else 0.75)
            poner(pista, sonido(tipo, funcion, nota_a_freq(nota), dur), compas * 4 + b, vol, paneo)

    bombo, aro = bombo_leguero(0.4, 1, azar), palma_aro(0.09, 1, azar)
    chala = [semillas(0.05, 1, azar) for _ in range(4)]

    for c, nombre in enumerate(FORMA):
        bloque, enBloque = c // 8, c % 8
        fund, tercera, quinta = ACORDES[nombre]
        entrada = bloque == 0 and enBloque < 4

        # Cuerda: arpegio en corcheas con acentos 3+3+2
        oct4 = [nota_a_freq(x + '4') for x in (fund, tercera, quinta)]
        arpegio = sorted(f if f < 420 else f / 2 for f in oct4)
        arpegio = [arpegio[0], arpegio[1], arpegio[2], arpegio[0] * 2]
        for i, k in enumerate([0, 2, 3, 1, 2, 3, 2, 1]):
            acento = 1.0 if i in (0, 3, 6) else 0.55
            poner('cuerda', sonido('c', lambda f, d, a, r: karplus_strong(f, d, a, 0.45, r), arpegio[k], 0.7), c * 4 + i * .5, acento, -0.35)

        # Bajo
        grave = nota_a_freq(fund + '2'); grave = grave if grave < 105 else grave / 2
        for b, f, d in ((0, grave, .9), (1.5, grave, .45), (2, grave * 1.5, .7), (3, grave, .5)):
            if entrada and b in (1.5, 3):
                continue
            poner('bajo', sonido('b', bajo_redondo, f, d), c * 4 + b, 1.0)

        # Colchón
        for f in oct4:
            poner('colchon', sonido('p', colchon, f / 2 if f > 400 else f, 4 * NEGRA + .4), c * 4, 1.0, azar.uniform(-.5, .5))

        # Percusión
        poner('golpes', bombo, c * 4, 1.0)
        if not entrada:
            poner('golpes', bombo, c * 4 + 2.5, .7)
            for b in (1, 3):
                poner('golpes', aro, c * 4 + b, .22, .15)
        for i in range(8):
            poner('golpes', chala[i % 4], c * 4 + i * .5, (.1 if i % 2 == 0 else .16) * (.6 if entrada else 1), .3)
        if enBloque == 7:
            for i in range(4):
                poner('golpes', aro, c * 4 + 3 + i * .25, .1 + .05 * i, .1)

        # Melodía
        if bloque == 0 and enBloque >= 4:
            melodia('marimba', 'm', marimba, c, TEMA[enBloque], .8, .3, False)
        elif bloque == 1:
            melodia('marimba', 'm', marimba, c, TEMA[enBloque], 1, .3, False)
            if enBloque in (3, 7):  # respuesta en el hueco
                melodia('marimba', 'm', marimba, c, [(2.5, 'G4', .5), (3, 'A4', .5), (3.5, 'C5', .5)], .55, .3, False)
        elif bloque == 2:
            melodia('flauta', 'f', flauta, c, PUENTE[enBloque], 1, .12, True)
        elif bloque == 3:
            if enBloque % 4 < 2:
                melodia('marimba', 'm', marimba, c, TEMA[enBloque], 1, .3, False)
            else:
                melodia('flauta', 'f', flauta, c, TEMA[enBloque], .85, .12, True)
                melodia('marimba', 'm', marimba, c, TEMA[enBloque], .45, .3, False)

    niveles = {'cuerda': .16, 'marimba': .34, 'flauta': .2, 'bajo': .3, 'golpes': .5, 'colchon': .035}
    seco = sum(pistas[k] * v for k, v in niveles.items())

    # Reverberación circular
    n = int(1.4 * SR)
    ir = np.random.default_rng(5).standard_normal((n, 2)) * np.exp(-np.arange(n) / (0.32 * SR))[:, None]
    ir = np.stack([bandpass(ir[:, i], 250, 5000) for i in (0, 1)], 1); ir /= np.sqrt((ir ** 2).sum(0))
    envio = sum(pistas[k] * niveles[k] * e for k, e in (('cuerda', .8), ('marimba', 1), ('flauta', 1.2), ('golpes', .15)))
    F = np.fft.rfft
    mojado = np.fft.irfft(F(envio, axis=0) * F(np.vstack([ir, np.zeros((LARGO - n, 2))]), axis=0), LARGO, axis=0)
    x = seco + 0.35 * mojado

    # Pasaaltos circular, para no romper el bucle
    fr = np.fft.rfftfreq(LARGO, 1 / SR)
    x = np.fft.irfft(F(x, axis=0) * (1 / (1 + (35 / np.maximum(fr, .1)) ** 4))[:, None], LARGO, axis=0)
    x = np.tanh(x / np.sqrt((x ** 2).mean()) * 0.17 * 1.15)
    return x * (0.8 / np.abs(x).max()) if np.abs(x).max() > 0.8 else x

# ------------------------------------------------------------ principal

if __name__ == '__main__':
    salida = sys.argv[1] if len(sys.argv) > 1 else 'Audio/salida'
    os.makedirs(salida, exist_ok=True)
    todo = {'canon': ef_canon, 'derrumbe': ef_derrumbe, 'suelo': ef_suelo, 'clic': ef_clic, 'paso': ef_paso,
            'aparecer': ef_aparecer, 'logro': ef_logro, 'fallo': ef_fallo, 'musica': musica}
    todo.update({f'madera{i}': (lambda i=i: ef_madera(i)) for i in range(6)})
    for nombre, hacer in todo.items():
        x = hacer()
        guarda_wav(os.path.join(salida, nombre + '.wav'), x)
        rms = 20 * math.log10(np.sqrt((x ** 2).mean()) + 1e-9)
        extra = f'  costura {np.abs(x[0] - x[-1]).max():.4f}' if nombre == 'musica' else ''
        print(f'{nombre:10s} {len(x) / SR:6.2f} s  pico {np.abs(x).max():.2f}  RMS {rms:6.1f} dBFS{extra}')
