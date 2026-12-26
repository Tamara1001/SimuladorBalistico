# Ficha para itch.io

Todo listo para copiar y pegar en la página de edición de **tamara1001.itch.io/simuladorbalistico**.

## 1. Datos del proyecto

| Campo | Qué poner |
|---|---|
| Title | `Simulador Balístico` |
| Project URL | `simuladorbalistico` (ya está) |
| Short description | ver abajo |
| Classification | Games |
| Kind of project | **HTML** |
| Release status | `Released` |
| Pricing | `No payments` |
| Genre | `Simulation` |
| Cover image | `portada.gif` (o `portada-fija.png`) |
| Screenshots | las de `capturas/`, en orden |
| Gameplay video | subir `video.mp4` a YouTube y pegar acá el enlace (`https://youtu.be/swQaoImI_dY` muestra la versión anterior) |

**Short description**

```
Elegí ángulo, velocidad y proyectil, y derribá una pared de cajas en medio de un salar.
```

En inglés:

```
Set the angle, speed and projectile, then knock down a wall of crates on a salt flat.
```

## 2. Archivo y visor

1. En el archivo web, tildar **This file will be played in the browser**.
2. Embed options: **Embed in page**, **1280 × 720**. El ancho del visor también fija el ancho de toda la página: con 1920 queda enorme.
3. Tildar **Fullscreen button**.
4. Dejar sin tildar **Mobile friendly** (no se probó en un celular), **Automatically start on page load** y **SharedArrayBuffer support** (no lo usa).

## 3. Descripción larga

Está en `descripcion-larga.html`. En el editor de la descripción, tocar el botón `<>` (ver HTML), pegar todo y volver a tocarlo.

## 4. Tags

itch.io permite hasta 10. El género Simulation va aparte.

```
physics, educational, 3d, sandbox, destruction, science, cannon, low-poly, unity, singleplayer
```

## 5. Más datos

| Campo | Qué poner |
|---|---|
| Made with | Unity |
| Average session | A few minutes |
| Languages | Spanish; Castilian |
| Inputs | Keyboard, Mouse |
| Multiplayer | ninguno |
| Links | Source code: `https://github.com/Tamara1001/SimuladorBalistica` |
| Community | Comments |
| Visibility | **Draft** hasta revisarla; después Public |

**Generative AI disclosure.** itch.io pregunta si se usó IA generativa. En esta versión el código, los modelos y los textos se hicieron con ayuda de IA, así que lo correcto es contestar que sí. La música y los sonidos se generan por código con `Audio/sintetizar.py`.

## 6. Aspecto de la página (Edit theme)

| Campo | Valor |
|---|---|
| Banner | `hero.png` (reemplaza al título) |
| Background | `fondo-repetible.png`, con repetición (Tile) |
| Embed BG | `fondo-embed.jpg` (sin texto) |
| BG | `#E4ECF3` |
| BG2 | `#F9FBFC`, opacidad 100 % |
| Text | `#12263F` |
| Link | `#1849D6` |
| Button | `#D9301F` |
| Font | Lato |

## 7. Qué hay en esta carpeta

| Archivo | Medida | Uso |
|---|---|---|
| `portada.gif` | 630 × 500 | Portada animada |
| `portada-fija.png` | 630 × 500 | Portada quieta |
| `hero.png` | 1920 × 400 | Banner de la página |
| `banner.png` | 1920 × 640 | Versión alta del banner, por si hace falta en otro lado |
| `social.png` | 1200 × 630 | Vista previa para redes y mensajes |
| `fondo-embed.jpg` | 1280 × 720 | Detrás del botón de iniciar |
| `fondo-repetible.png` | 480 × 416 | Fondo de la página, sin cortes al repetirse |
| `logo.png`, `logo-claro.png` | 1500 × 420 | Logo para fondos claros y oscuros |
| `isotipo.png`, `logo.svg` | 1024 × 1024 y vector | Solo el símbolo |
| `favicon-32.png`, `favicon-180.png` | 32 y 180 | Ícono de la pestaña. itch.io no deja cambiar el suyo: va dentro de la versión web |
| `capturas/` | 1920 × 1080 | Capturas de la página |
| `video.mp4` | 1920 × 1080, 50 s | Video del juego, para subir a YouTube. Se rehace desde `Trailer/` |

Las piezas se rehacen con los programas de `fuente/`.
