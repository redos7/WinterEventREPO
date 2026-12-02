"""Higher-resolution variants of the existing procedural sky (no map/collision changes)."""
from pathlib import Path
import night_sky
from math import pi
night_sky.MOON_BEARING=pi/2
night_sky.MOON_ELEVATION=.48
from night_sky import panorama,veil,lunar_texture
out=Path(__file__).resolve().parents[1]/'Mod/SkyArt'
out.mkdir(exist_ok=True)
for name,data in [('Midwinter sky',panorama(4096,1536,baked_stars=False)),('Sky cirrus',veil('Cloud',4096,1024)),('Sky aurora',veil('Aurora',4096,1024)),('Lunar surface',lunar_texture(1536))]:
 (out/(name+'.png')).write_bytes(data)
 print(name,len(data),flush=True)
