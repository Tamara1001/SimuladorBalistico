"""Placas de sal que se repiten sin costura. Desde la raíz: python Itch/fuente/fondo_repetible.py"""
import subprocess, random
W, H, C = 480, 416, 120            # 4 columnas y 4 filas de placas en panal
SAL, CLARA, GRIETA = (228, 236, 243), (234, 241, 246), (205, 217, 228)
random.seed(1001)
puntos = []
for f in range(4):
    for c in range(4):
        x = (c + .5 * (f % 2)) * C + random.uniform(-.2, .2) * C
        y = f * H / 4 + random.uniform(-.2, .2) * C
        tono = tuple(a + (b - a) * random.random() for a, b in zip(SAL, CLARA))
        puntos += [(x + i * W, y + j * H, tono) for i in (-1, 0, 1) for j in (-1, 0, 1)]
puntos = [p for p in puntos if -160 < p[0] < W + 160 and -160 < p[1] < H + 160]
datos = bytearray()
for y in range(H):
    for x in range(W):
        cerca = sorted(((p[0] - x - .5) ** 2 + (p[1] - y - .5) ** 2, p) for p in puntos)[:3]
        a = cerca[0][1]; borde = 9e9
        for d, p in cerca[1:]:
            largo = ((p[0] - a[0]) ** 2 + (p[1] - a[1]) ** 2) ** .5
            borde = min(borde, (d - cerca[0][0]) / (2 * largo))
        t = max(0, min(1, borde - 1.1))
        datos += bytes(round(g + (s - g) * t) for g, s in zip(GRIETA, a[2]))
subprocess.run(['magick', '-size', f'{W}x{H}', '-depth', '8', 'rgb:-', 'Itch/fondo-repetible.png'], input=bytes(datos), check=True)
