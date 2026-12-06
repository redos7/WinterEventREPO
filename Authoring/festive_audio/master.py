"""Master the six Unity AI takes already present in raw/. Requires ffmpeg and ffprobe.
Run python3 Authoring/festive_audio/master.py [--preview /path/to/audition.mp3].
Optional regions.json maps a take to [start_seconds, end_seconds] in its untrimmed raw file.
"""
import argparse
from array import array
import hashlib
import json
import math
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import wave

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
RATE=44100
# Gated RMS target and true-peak ceiling in dB. The Unity sources control distance and mixer gain.
TRACKS={
    "popper":("Хлопушка",-16,-1.7),
    "spark_ignite":("Бенгальский огонь — зажигание",-18.5,-2.2),
    "spark_loop":("Бенгальский огонь — горение, два оборота",-22,-3.5),
    "confetti":("Конфетти — раскрытие пакета",-19,-2),
    "marsh_toast":("Маршмеллоу — карамелизация",-21,-3),
    "marshmallow":("Маршмеллоу — укус",-18.5,-2.5),
}
def run(args,src=None):
    return subprocess.run(args,input=src,stdout=subprocess.PIPE,check=True).stdout
def floats(data):
    x=array('f');x.frombytes(data)
    if sys.byteorder!="little":x.byteswap()
    return x
def le_bytes(x):
    if sys.byteorder=="little":return x.tobytes()
    result=x[:];result.byteswap();return result.tobytes()
def rms(x):return math.sqrt(sum(v*v for v in x)/max(1,len(x)))
def db(x):return round(20*math.log10(max(1e-10,x)),2)
def env(x,step):return [rms(x[i:i+step]) for i in range(0,len(x),step)]
def active_power(x):
    buckets=env(x,round(.02*RATE));gate=max(buckets)*.10
    return rms([v for v in buckets if v>gate])
def sha(b):return hashlib.sha256(b).hexdigest()

def decode(path):
    meta=json.loads(run(["ffprobe","-v","error","-select_streams","a:0","-show_entries","stream=channels,sample_rate",
        "-of","json",str(path)]))["streams"][0]
    ch=int(meta["channels"])
    if ch not in (1,2):raise ValueError(f"Unexpected channel count in {path}: {ch}")
    # Decode without clipping on fold-down. If a stereo export is largely antiphase,
    # retain the stronger channel instead of erasing its attack in a mono emitter.
    pcm=floats(run(["ffmpeg","-nostdin","-v","error","-i",str(path),"-map","0:a:0","-af","highpass=f=28",
        "-ar",str(RATE),"-f","f32le","pipe:1"]))
    if ch==2:
        left,right=pcm[::2],pcm[1::2];lr,rr=rms(left),rms(right)
        pcm=array('f',((a+b)*.5 for a,b in zip(left,right)))
        if rms(pcm)<max(lr,rr)*.37:
            pcm=left if lr>=rr else right;meta["mono"]="stronger channel, antiphase guard"
        else:meta["mono"]="equal L/R"
    if len(pcm)<.035*RATE or not all(math.isfinite(a) for a in pcm) or max(map(abs,pcm))<.0001:
        raise ValueError(f"Empty or unusable take {path}")
    return pcm,meta

def region(x,manual):
    if manual:
        a,b=[round(float(v)*RATE) for v in manual]
        if not 0<=a<b<=len(x):raise ValueError(f"Region outside take: {manual}")
    else:
        step=round(.004*RATE);levels=env(x,step);top=max(levels)
        # Four-millisecond detection retains short attacks. Keep room for the soft preceding
        # contact, and a longer tail after the last audible decay.
        a=max(0,next(i for i,v in enumerate(levels) if v>=top*.021)*step-round(.012*RATE))
        end=max(i for i,v in enumerate(levels) if v>=top*.009)
        b=min(len(x),(end+1)*step+round(.033*RATE))
    return x[a:b],a,b
def fade(x):
    n=min(round(.00065*RATE),len(x)//5);m=min(round(.012*RATE),len(x)//4)
    for i in range(n):x[i]*=.5-.5*math.cos(i*math.pi/max(1,n-1))
    for i in range(m):x[-1-i]*=.5-.5*math.cos(i*math.pi/max(1,m-1))
def loop(x):
    if len(x)<.40*RATE:raise ValueError("Burning take is too short to loop")
    # Omit the opening and dying crackles. The ignition has its own one-shot.
    margin=min(len(x)//11,round(.21*RATE));s=x[margin:len(x)-margin]
    n=min(round(.125*RATE),len(s)//7)
    # Align the head and tail in energy; do not flatten all the natural crackling between them.
    head,tail=s[:n],s[-n:]
    h,t=rms(head),rms(tail)
    corr=sum(a*b for a,b in zip(head,tail))/max(1e-12,n*h*t)
    corr=max(0,min(1,corr))
    splice=array('f')
    for i,(a,b) in enumerate(zip(tail,head)):
        phase=i/(n-1)*math.pi/2;wa,wb=math.cos(phase),math.sin(phase)
        splice.append((a*wa+b*wb)/math.sqrt(1+2*corr*wa*wb))
    # Both joins of the blend, and the rotated loop boundary, are contiguous source samples.
    seq=s[n:-n]+splice
    j=min(range(1,min(len(seq),round(.045*RATE))),key=lambda k:abs(seq[k])+abs(seq[k-1]))
    return seq[j:]+seq[:j],{"crossfade_s":round(n/RATE,3),"end_margin_s":round(margin/RATE,3)}
def true_peak(x):
    up=floats(run(["ffmpeg","-v","error","-f","f32le","-ac","1","-ar",str(RATE),"-i","pipe:0",
        "-af",f"aresample={RATE*4}","-f","f32le","pipe:1"],le_bytes(x)))
    return max(max(map(abs,x)),max(map(abs,up)))
def write_wav(path,pcm):
    with wave.open(str(path),"wb") as out:
        out.setparams((1,2,RATE,0,"NONE","not compressed"));out.writeframes(le_bytes(pcm))
def master(key,src,dst,override):
    full,meta=decode(src);clip,a,b=region(full,override)
    info={"source_sha256":sha(src.read_bytes()),"source":meta,"source_seconds":round(len(full)/RATE,4),"region_s":[round(a/RATE,4),round(b/RATE,4)]}
    if key=="spark_loop":clip,info["loop"]=loop(clip)
    else:fade(clip)
    target,ceiling=TRACKS[key][1:]
    gain=min(10**(target/20)/max(active_power(clip),1e-10),10**(ceiling/20)/true_peak(clip))
    pcm=array('h',(round(v*gain*32767) for v in clip))
    write_wav(dst,pcm)
    scaled=array('f',(v/32768 for v in pcm))
    peak=db(true_peak(scaled))
    if peak>ceiling+.07:raise ValueError("Inter-sample peak too high in "+key)
    info.update(duration_s=round(len(pcm)/RATE,4),gain_db=db(gain),active_rms_dbfs=db(active_power(scaled)),
        true_peak_dbtp=peak,sha256=sha(dst.read_bytes()))
    if key=="spark_loop":
        delta=abs(int(pcm[0])-int(pcm[-1]))
        info["loop"]["seam_step_dbfs"]=db(delta/32768)
    return pcm,info

def audition(clips,tmp,preview):
    audio=array('h');chapters=[];txt=[";FFMETADATA1","title=Starlight Cabaret — звуки зимней лавки","artist=Starlight Cabaret"]
    for key,(title,*_) in TRACKS.items():
        if audio:audio.extend([0]*round(.38*RATE))
        start=len(audio);audio.extend(clips[key])
        if key=="spark_loop":audio.extend(clips[key])
        end=len(audio)
        start_ms=round(start*1000/RATE);end_ms=round(end*1000/RATE)
        chapters.append({"start":start_ms/1000,"end":end_ms/1000,"title":title})
        txt.extend(["[CHAPTER]","TIMEBASE=1/1000",f"START={start_ms}",f"END={end_ms}","title="+title])
    s=tmp/"sequence.wav";m=tmp/"chapters.ffmeta";write_wav(s,audio);m.write_text("\n".join(txt)+"\n",encoding="utf-8")
    run(["ffmpeg","-v","error","-y","-i",str(s),"-f","ffmetadata","-i",str(m),"-map","0:a","-map_metadata","1","-map_chapters","1",
        "-c:a","libmp3lame","-b:a","144k","-id3v2_version","3",str(preview)])
    encoded=json.loads(run(["ffprobe","-v","error","-show_chapters","-of","json",str(preview)]))
    if [c["tags"]["title"] for c in encoded["chapters"]]!=[c["title"] for c in chapters]:raise RuntimeError("Missing MP3 timeline")
    return chapters

def main():
    ap=argparse.ArgumentParser(description=__doc__);ap.add_argument("--raw",type=Path,default=HERE/"raw")
    ap.add_argument("--audio",type=Path,default=ROOT/"Audio");ap.add_argument("--preview",type=Path,default=ROOT/"dist/StarlightCabaret-2.23.2-festive-sounds.mp3")
    args=ap.parse_args()
    for key in TRACKS:
        if not (args.raw/(key+".wav")).is_file():ap.error("Missing generated take "+str(args.raw/(key+".wav")))
    r=HERE/"regions.json";overrides=json.loads(r.read_text()) if r.exists() else {}
    with tempfile.TemporaryDirectory() as folder:
        tmp=Path(folder);clips={};report={}
        for key in TRACKS:
            clips[key],report[key]=master(key,args.raw/(key+".wav"),tmp/("fx_festive_"+key+".wav"),overrides.get(key))
        mp3=tmp/"audition.mp3";chapters=audition(clips,tmp,mp3)
        args.audio.mkdir(parents=True,exist_ok=True);args.preview.parent.mkdir(parents=True,exist_ok=True)
        for key in TRACKS:
            name="fx_festive_"+key+".wav";shutil.copyfile(tmp/name,args.audio/name)
        shutil.copyfile(mp3,args.preview)
        (HERE/"mastering.json").write_text(json.dumps({"sample_rate":RATE,"mono":True,"tracks":report,"audition":chapters},ensure_ascii=False,indent=2)+"\n")
    for key,stat in report.items():print(key,stat["duration_s"],"s",stat["true_peak_dbtp"],"dBTP",stat["active_rms_dbfs"],"dBFS")
    for c in chapters:print(f"{c['start']:06.3f} — {c['title']}")
if __name__=="__main__":main()
