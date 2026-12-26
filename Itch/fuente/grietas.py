# Distancia al borde de cada placa de sal, repetible. 0 = grieta, 255 = 0,5 m o mas. Mosaico de 8x8 placas de 3,4 m.
import random, subprocess, math
N=1024; C=3.4; W=8*C; H=8*C*.866; random.seed(7)
pts=[((c+.5*(f%2)+random.uniform(-.21,.21))*C,(f*.866+random.uniform(-.21,.21))*C) for f in range(8) for c in range(8)]
pts=[(x+i*W,y+j*H) for x,y in pts for i in(-1,0,1) for j in(-1,0,1)]; pts=[p for p in pts if -8<p[0]<W+8 and -8<p[1]<H+8]
grid={}
for p in pts: grid.setdefault((int(p[0]//C),int(p[1]//C)),[]).append(p)
out=bytearray()
for v in range(N):
    y=(v+.5)*H/N; gy=int(y//C)
    for u in range(N):
        x=(u+.5)*W/N; gx=int(x//C)
        if u==0 or gx!=lg: near=[p for a in range(-2,3) for b in range(-2,3) for p in grid.get((gx+a,gy+b),())]; lg=gx
        ds=[((p[0]-x)**2+(p[1]-y)**2,p) for p in near]; d0,a=min(ds); e=9.
        for d,p in ds:
            if p is not a and d<d0+30:
                e=min(e,(d-d0)/(2*math.hypot(p[0]-a[0],p[1]-a[1])))
        out.append(min(255,round(e/.5*255)))
subprocess.run(['magick','-size',f'{N}x{N}','-depth','8','gray:-','-flip','Assets/_Project/Textures/SaltCracks.png'],input=bytes(out),check=True)
