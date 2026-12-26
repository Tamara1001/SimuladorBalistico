# Portada animada. Uso: bash Itch/fuente/gif.sh <lista de cuadros para ffmpeg concat>
ffmpeg -v error -y -f concat -safe 0 -i "$1" -i Itch/fuente/tomas/nombre.png -filter_complex "[0]fps=15,scale=630:500:flags=area,crop=630:452:0:48,pad=630:500:0:0[a];[a][1]overlay,split[x][y];[x]palettegen=max_colors=112:stats_mode=full[p];[y][p]paletteuse=dither=none:diff_mode=rectangle" Itch/portada.gif
