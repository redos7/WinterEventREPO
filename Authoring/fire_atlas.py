"""Bake a seamless two-second fire cycle. Each tongue advects upwards at a different speed."""
from math import sin,cos,pi,exp
from pathlib import Path
import struct,zlib

def bake(path):
    n=96;cols=8;rows=4;w=cols*n;h=rows*n;pixels=bytearray(w*h*4)
    for frame in range(32):
        t=frame*2*pi/32
        for iy in range(n):
            y=1-(iy+.5)/n
            layers=[]
            for j,base in enumerate((-.56,-.29,-.08,.18,.49)):
                height=.52+.16*sin(1.8*j+.6)+.115*sin(t+j*1.8)+.055*sin(2*t+j)
                tip=y/height
                if tip>1.05:continue
                x=base*(1-.26*y)+.15*y*sin(7*y-t+2*j)+.14*y*sin(13*y-2*t+j)
                radius=(.27+.035*cos(j))*(1-min(tip,1)**1.19)
                layers.append((x,radius,tip))
            for ix in range(n):
                x=(ix+.5)/n*2-1
                wave=.025*sin(12*x+15*y-2*t)+.017*sin(29*x-18*y+3*t)+.014*sin(44*y-4*t+8*x)
                field=0
                for cx,r,tip in layers:
                    dist=abs(x-cx+wave)/max(.009,r)
                    if dist<1.34:
                        field=max(field,(1-dist*.76)*min(1,max(0,(1.025-tip)*12)))
                field*=min(1,y*22)*min(1,(1-y)*20)
                alpha=max(0,min(1,(field-.055)*4))
                heat=min(1,max(0,field*(1-.48*y)))
                rgb=(min(255,172+117*heat),min(239,44+213*heat**1.20),min(145,9+146*heat**2.8))
                index=(((frame//cols)*n+iy)*w+(frame%cols)*n+ix)*4
                pixels[index:index+4]=bytes([*(round(c) for c in rgb),round(alpha*235)])
    def chunk(kind,data):return struct.pack('>I',len(data))+kind+data+struct.pack('>I',zlib.crc32(kind+data))
    scan=b''.join(b'\0'+pixels[i:i+w*4] for i in range(0,len(pixels),w*4))
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(scan,9))+chunk(b'IEND',b''))
if __name__=='__main__':bake(Path(__file__).resolve().parents[1]/'Map/Firelight.png')
