using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using Photon.Voice;
using POpusCodec;
using POpusCodec.Enums;
namespace StarlightCabaret {
 // One video on the stage screen as this client fetches it (2.19). The server's fetcher cuts it into 2-second
 // segments: the picture as WebM VP8 files (written to a folder here, which is what Unity's VideoPlayer opens) and the
 // sound as .opk (a small header, then 20 ms Opus packets; kept in memory). Threads of its own fetch the segments
 // around the playhead that the world says exist (the game's frame never waits on the network): the sound before the
 // picture (it is the clock, and small), the next three segments before the ones after them; over ScreenNet, in pieces that go on over any address
 // the server names. Nothing is ever given up (2.34.78): what did not come is asked for until the playhead has passed it.
 // On a slow line the small picture (l<n>.webm) is taken instead of the big one, where the server makes one.
 internal sealed class ScreenStream:IDisposable {
  internal sealed class Sound {internal int K,Run;internal long Start,RunStart;internal byte[][] Packets;}
  sealed class Piece {internal string Picture;internal Sound Sound;internal ScreenNet.Part SoundPart,PicturePart;internal bool Small;}
  internal readonly string Key;internal readonly double Seg;internal readonly ScreenNet Net;internal string Base;
  static int serial;readonly string folder;readonly bool hasSmall;readonly object gate=new object();readonly Dictionary<int,Piece> pieces=new Dictionary<int,Piece>();
  int[][] have=new int[0][];int from,to,limit=int.MaxValue;bool pictures=true;volatile bool stop;readonly Thread[] workers;readonly AutoResetEvent wake=new AutoResetEvent(false);
  /// What the probe and the console read: bytes fetched, tries in a row that brought nothing, files fetched.
  internal long Bytes;internal int Failures,Fetched;internal string LastError="";
  /// The small picture is taken now, because the line cannot carry the big one.
  internal bool Small{get;private set;}
  internal bool SmallToo=>hasSmall;
  DateTime fastSince=DateTime.MinValue,plainAt;double bigBytes=475e3,soundBytes=34e3;
  internal ScreenStream(ScreenNet net,string baseUrl,string key,double seg,string cache,bool small){Net=net;Base=baseUrl;Key=key;Seg=seg;hasSmall=small;
   folder=Path.Combine(cache,key+"-"+Interlocked.Increment(ref serial));Directory.CreateDirectory(folder);
   if(hasSmall&&net.Rate>0&&net.Rate<Need*1.1)Small=true;
   workers=new Thread[8];for(int i=0;i<workers.Length;i++){int lane=i;workers[i]=new Thread(()=>Run(lane)){IsBackground=true,Name="Cabaret screen fetch "+i};workers[i].Start();}}
  /// Bytes a second the big picture and the sound need.
  double Need=>(bigBytes+soundBytes)/Seg;
  /// The segments the world says exist; the stretch wanted now; whether pictures are wanted at all (not in a quest room);
  /// how many segments the video has.
  internal void Want(int[][] made,int first,int last,bool withPictures,int count=int.MaxValue){lock(gate){have=made;from=first;to=last;pictures=withPictures;limit=count;
    // Segments well behind the playhead are let go (their files deleted).
    var gone=new List<int>();foreach(var k in pieces.Keys)if(k<first-2||k>last+30)gone.Add(k);
    foreach(var k in gone){var p=pieces[k];pieces.Remove(k);if(p.Picture!=null)try{File.Delete(p.Picture);}catch{}}
    Judge();}
   wake.Set();}
  internal bool Made(int k){var h=have;foreach(var r in h)if(r[0]<=k&&k<r[1])return true;return false;}
  internal string Picture(int k){lock(gate)return pieces.TryGetValue(k,out var p)?p.Picture:null;}
  internal Sound SoundOf(int k){lock(gate)return pieces.TryGetValue(k,out var p)?p.Sound:null;}
  /// Percent of the next `count` segments that are here (what the start waits for), pictures counted where they are wanted.
  internal int Percent(int count){
   double got=0,want=0;
   lock(gate)for(int k=from;k<from+count&&k<limit;k++){
    pieces.TryGetValue(k,out var p);double small=bigBytes*.25;
    want+=soundBytes;got+=p==null?0:p.Sound!=null?soundBytes:Part(p.SoundPart,soundBytes);
    if(!pictures)continue;double size=p!=null&&p.Small||p==null&&Small?small:bigBytes;want+=size;got+=p==null?0:p.Picture!=null?size:Part(p.PicturePart,size);}
   return want<=0?100:got>=want-.5?100:Math.Min(99,(int)(got*100/want));}
  static double Part(ScreenNet.Part p,double size)=>p==null||p.Total<=0?0:size*Math.Min(.99,p.Got/(double)p.Total);
  /// The line against what the picture needs: down when it cannot carry it, up again after it could for a good while.
  void Judge(){
   if(!hasSmall)return;double rate=Net.Rate;if(rate<=0)return;var now=DateTime.UtcNow;
   if(!Small){if(rate<Need*1.25){Small=true;fastSince=DateTime.MinValue;
     // What is not here yet and not nearly here comes small.
     foreach(var x in pieces)if(x.Value.Picture==null&&x.Value.PicturePart!=null&&(x.Value.PicturePart.Total<=0||x.Value.PicturePart.Got<x.Value.PicturePart.Total*.7)){x.Value.PicturePart.Gone=true;x.Value.PicturePart=null;x.Value.Small=true;}}}
   else if(rate>Need*2.5){if(fastSince==DateTime.MinValue)fastSince=now;else if((now-fastSince).TotalSeconds>20){Small=false;fastSince=DateTime.MinValue;}}
   else fastSince=DateTime.MinValue;}
  /// The next piece to fetch: under the lock.
  ScreenNet.Part Next(int size,out int k,out bool picture,out int a,out int b){
   var now=DateTime.UtcNow;a=b=0;
   // The first three segments whole (that is what a start and a return wait for), their sound first; then the rest the same way.
   for(int pass=0;pass<4;pass++){picture=pass%2==1;if(picture&&!pictures)continue;
    for(k=pass<2?from:from+3;k<(pass<2?Math.Min(to,from+3):to)&&k<limit;k++){
     if(!Made(k))continue;if(!pieces.TryGetValue(k,out var p))pieces[k]=p=new Piece{Small=Small};
     if(picture?p.Picture!=null:p.Sound!=null)continue;
     var part=picture?p.PicturePart:p.SoundPart;
     if(part==null||part.Gone){if(picture&&part==null)p.Small=Small;part=new ScreenNet.Part(Key+"/"+(!picture?"a":p.Small?"l":"v")+k.ToString("D5")+(picture?".webm":".opk"));if(picture)p.PicturePart=part;else p.SoundPart=part;}
     lock(part)if(now>=part.Next&&part.Take(size,out a,out b))return part;}}
   k=-1;picture=false;return null;}
  /// The playhead has passed it and it never came: a hole for whoever listens ahead.
  internal bool Lost(int k){lock(gate)return k<from&&(!pieces.TryGetValue(k,out var p)||p.Sound==null);}
  void Run(int lane){
   ScreenNet.Line line=null;
   while(!stop){
    ScreenNet.Part part=null;int k=-1,a=0,b=0;bool picture=false;int lanes=Net.Lanes;
    if(lane<lanes){lock(gate)part=Next(Net.PieceSize,out k,out picture,out a,out b);}
    if(part==null){wake.WaitOne(lane<lanes?60:250);continue;}
    bool came=Net.Fetch(part,a,b,ref line,lanes,()=>stop||part.Gone);
    if(came)Failures=0;else{Failures++;foreach(var r in Net.Routes)if(r.LastError.Length>0)LastError=r.LastError;}
    // No address answers: once in a while as the game itself would ask, with the system's proxy.
    if(!came&&Failures>=6&&Net.AllRest&&DateTime.UtcNow>plainAt){plainAt=DateTime.UtcNow.AddSeconds(15);
     try{var data=ScreenNet.Plain(Base+part.Path);lock(part){part.Data=data;part.Total=part.Got=data.Length;part.Missing.Clear();}Failures=0;}catch(Exception e){LastError=e.GetType().Name+": "+e.Message;}}
    bool done;lock(part)done=part.Done&&part.Busy==0;if(done)Whole(part,k,picture);
   }
   line?.Dispose();
  }
  void Whole(ScreenNet.Part part,int k,bool picture){
   lock(part){if(part.Gone)return;part.Gone=true;}
   string path=null;
   try{Sound sound=null;var data=part.Data;
    if(picture){if(data.Length<8||data[0]!=0x1A||data[1]!=0x45||data[2]!=0xDF||data[3]!=0xA3)throw new InvalidDataException("not a picture segment");
     path=Path.Combine(folder,part.Path.Substring(part.Path.LastIndexOf('/')+1));File.WriteAllBytes(path,data);}
    else sound=Parse(data,k);
    lock(gate){
     if(!pieces.TryGetValue(k,out var p)||(picture?p.PicturePart:p.SoundPart)!=part){if(path!=null)try{File.Delete(path);}catch{}return;}
     if(picture){p.Picture=path;p.PicturePart=null;if(!p.Small)bigBytes=bigBytes*.7+data.Length*.3;}else{p.Sound=sound;p.SoundPart=null;soundBytes=soundBytes*.7+data.Length*.3;}}
    Interlocked.Add(ref Bytes,data.Length);Interlocked.Increment(ref Fetched);}
   catch(Exception e){Failures++;LastError=e.GetType().Name+": "+e.Message;
    // (Not our file: a web page of an address that has no segments, or a full disk. Asked for again, after a moment.)
    lock(gate)if(pieces.TryGetValue(k,out var p)){var again=new ScreenNet.Part(part.Path){Next=DateTime.UtcNow.AddSeconds(1)};if(picture)p.PicturePart=again;else p.SoundPart=again;}}
  }
  /// .opk: "RSO1", segment, run, the first sample of its first packet and the run's first real sample (48 kHz samples
  /// from the video's start), rate, channels, samples a packet, count; then each packet with a u16 length.
  static Sound Parse(byte[] d,int k){
   if(d.Length<40||d[0]!='R'||d[1]!='S'||d[2]!='O'||d[3]!='1')throw new InvalidDataException("not a sound segment");
   int seg=BitConverter.ToInt32(d,4),run=BitConverter.ToInt32(d,8);long start=BitConverter.ToInt64(d,12),runStart=BitConverter.ToInt64(d,20);int rate=BitConverter.ToInt32(d,28),channels=BitConverter.ToUInt16(d,32),packet=BitConverter.ToUInt16(d,34),count=BitConverter.ToInt32(d,36);
   if(seg!=k||rate!=48000||channels!=2||packet!=960||count<0||count>1000)throw new InvalidDataException("unexpected sound segment");
   var packets=new byte[count][];int at=40;
   for(int i=0;i<count;i++){if(at+2>d.Length)throw new InvalidDataException("short sound segment");int n=BitConverter.ToUInt16(d,at);at+=2;if(n==0||at+n>d.Length)throw new InvalidDataException("bad packet");packets[i]=new byte[n];Buffer.BlockCopy(d,at,packets[i],0,n);at+=n;}
   return new Sound{K=k,Run=run,Start=start,RunStart=runStart,Packets=packets};
  }
  public void Dispose(){stop=true;wake.Set();lock(gate)pieces.Clear();
   // (Not on the game's frame: a lane may sit in a read for a moment.)
   new Thread(()=>{foreach(var w in workers)try{w.Join(6000);}catch{}try{Directory.Delete(folder,true);}catch{}}){IsBackground=true}.Start();}
 }

 // The sound of the video, decoded: one Opus decoder runs through the segments in order (the encoder made one stream
 // of them, so the joins have no seams); it starts again only where the stream does (a seek's new encoder run, a gap,
 // a jump of the playhead). Read gives the mono samples of a stretch of the video's time; what is not there yet is
 // silence (the playhead never waits for one client). On the main thread: a 2-second segment decodes in about 2 ms.
 internal sealed class ScreenDecoder:IDisposable {
  const int Rate=48000,Packet=960;
  readonly ScreenStream stream;OpusDecoder<float> decoder;float[] frame;bool fresh;
  // Decoded mono samples [bufferStart, bufferStart+filled) of the video's time, and where decoding goes on.
  float[] buffer=new float[Rate*3];long bufferStart;int filled;int nextK=-1,nextPacket,run;long nextSample;long validFrom;
  /// Times the decoder had to start again, and samples read that were not there (silence).
  internal int Restarts,Missing;
  internal ScreenDecoder(ScreenStream s){stream=s;}
  void Output(FrameOut<float> f){var b=f.Buf;int n=Math.Min(b.Length,frame.Length);Array.Copy(b,frame,n);}
  void Reset(){decoder?.Dispose();frame=new float[Packet*2];decoder=new OpusDecoder<float>(Output,SamplingRate.Sampling48000,Channels.Stereo,Packet);fresh=true;}
  /// Where a segment's sound is good from when a decoder starts on it: after the encoder's priming at the start of a
  /// run, else after 80 ms (an Opus decoder started inside a stream needs that much to settle).
  static long GoodFrom(ScreenStream.Sound s)=>s.Start<s.RunStart?s.RunStart:s.Start+Rate/12;
  /// Start decoding at the segment that holds `sample`.
  void Seek(long sample){
   int k=(int)Math.Max(0,Math.Floor(sample/(stream.Seg*Rate)));var s=stream.SoundOf(k);
   filled=0;nextPacket=0;
   if(s==null){nextK=-1;bufferStart=sample;nextSample=sample;return;}
   Restarts++;
   nextK=k;bufferStart=nextSample=s.Start;run=s.Run;validFrom=GoodFrom(s);Reset();}
  bool DecodeOne(){
   while(true){
    if(nextK<0)return false;var s=stream.SoundOf(nextK);if(s==null)return false;
    // A segment that does not go on from the last one (another encoder run after a seek on the server, or a gap)
    // starts the decoder again; the samples between stay silent.
    if(nextPacket==0&&(s.Run!=run||s.Start!=nextSample)){run=s.Run;nextSample=s.Start;validFrom=GoodFrom(s);Reset();if(filled==0)bufferStart=s.Start;}
    if(nextPacket<s.Packets.Length)break;
    nextK++;nextPacket=0;}
   var seg=stream.SoundOf(nextK);var packet=new FrameBuffer(seg.Packets[nextPacket],(FrameFlags)0,0);
   try{decoder.DecodePacket(ref packet,false);}finally{packet.Release();}
   nextPacket++;
   EnsureRoom(nextSample+Packet);
   int first=(int)(nextSample-bufferStart);if(first>filled)Array.Clear(buffer,filled,Math.Min(buffer.Length,first)-filled);
   for(int i=0;i<Packet;i++){long at=nextSample+i;int slot=first+i;if(slot<0||slot>=buffer.Length)continue;float m=(frame[2*i]+frame[2*i+1])*.5f;
    // What lies before a fresh decoder's good samples is silence; then 20 ms of fade-in.
    if(at<validFrom)m=0;else if(fresh&&at<validFrom+Rate/50)m*=(at-validFrom)/(float)(Rate/50);buffer[slot]=m;if(slot+1>filled)filled=slot+1;}
   if(nextSample+Packet>validFrom+Rate/50)fresh=false;
   nextSample+=Packet;return true;}
  void EnsureRoom(long end){if(end-bufferStart<=buffer.Length)return;long keep=Math.Max(bufferStart,end-buffer.Length);Compact(keep);}
  void Compact(long newStart){int drop=(int)Math.Min(filled,Math.Max(0,newStart-bufferStart));if(drop>0){Array.Copy(buffer,drop,buffer,0,filled-drop);filled-=drop;}bufferStart=newStart;if(filled<0)filled=0;}
  /// count mono samples of the video from `sample`; true if all of them were there.
  internal bool Read(long sample,float[] into,int offset,int count){
   bool whole=true;
   // Behind what is decoded, or far beyond it: start again there.
   if(nextK<0||sample<bufferStart||sample>nextSample+Rate/2)Seek(sample);
   while(nextSample<sample+count&&DecodeOne()){}
   for(int i=0;i<count;i++){long at=sample+i;int slot=(int)(at-bufferStart);if(slot>=0&&slot<filled&&at<nextSample)into[offset+i]=buffer[slot];else{into[offset+i]=0;whole=false;}}
   if(!whole)Missing+=count;
   // Keep a little behind for the next call; let the rest go.
   if(sample-bufferStart>Rate)Compact(sample-Rate/4);
   return whole;}
  public void Dispose(){decoder?.Dispose();decoder=null;}
 }
}
