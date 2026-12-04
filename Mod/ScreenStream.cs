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
 // sound as .opk (a small header, then 20 ms Opus packets; kept in memory). A thread of its own fetches the segments
 // around the playhead that the world says exist, a few ahead, in order (sound first: it is the clock); the game's
 // frame never waits on the network. HttpWebRequest, not UnityWebRequest: the stand serves plain http, which a Unity
 // player built without insecure http refuses, and the edge serves https.
 internal sealed class ScreenStream:IDisposable {
  internal sealed class Sound {internal int K,Run;internal long Start,RunStart;internal byte[][] Packets;}
  sealed class Piece {internal string Picture;internal Sound Sound;internal int Tries;internal DateTime Next;internal bool PictureLost,SoundLost;}
  internal readonly string Base,Key;internal readonly double Seg;
  readonly string folder;readonly object gate=new object();readonly Dictionary<int,Piece> pieces=new Dictionary<int,Piece>();
  int[][] have=new int[0][];int from,to;bool pictures=true;volatile bool stop;readonly Thread worker;readonly AutoResetEvent wake=new AutoResetEvent(false);
  /// What the probe and the console read: bytes fetched, failures in a row, the slowest of the last fetches.
  internal long Bytes;internal int Failures,Fetched;internal string LastError="";internal double SlowestMs;
  internal ScreenStream(string baseUrl,string key,double seg,string cache){Base=baseUrl;Key=key;Seg=seg;
   folder=Path.Combine(cache,key);try{if(Directory.Exists(folder))Directory.Delete(folder,true);}catch{}Directory.CreateDirectory(folder);
   worker=new Thread(Run){IsBackground=true,Name="Cabaret screen fetch"};worker.Start();}
  /// The segments the world says exist; the stretch wanted now; whether pictures are wanted at all (not in a quest room).
  internal void Want(int[][] made,int first,int last,bool withPictures){lock(gate){have=made;from=first;to=last;pictures=withPictures;
    // Segments well behind the playhead are let go (their files deleted).
    var gone=new List<int>();foreach(var k in pieces.Keys)if(k<first-2||k>last+30)gone.Add(k);
    foreach(var k in gone){var p=pieces[k];pieces.Remove(k);if(p.Picture!=null)try{File.Delete(p.Picture);}catch{}}}
   wake.Set();}
  internal bool Made(int k){var h=have;foreach(var r in h)if(r[0]<=k&&k<r[1])return true;return false;}
  internal string Picture(int k){lock(gate)return pieces.TryGetValue(k,out var p)?p.Picture:null;}
  internal Sound SoundOf(int k){lock(gate)return pieces.TryGetValue(k,out var p)?p.Sound:null;}
  internal bool Lost(int k){lock(gate)return pieces.TryGetValue(k,out var p)&&(p.SoundLost||p.PictureLost);}
  void Run(){
   while(!stop){
    int k=-1;bool picture=false;
    lock(gate){
     // Sound of a segment, then its picture, then the next segment: in order from the playhead.
     for(int i=from;i<to&&k<0;i++){if(!Made(i))continue;if(!pieces.TryGetValue(i,out var p))pieces[i]=p=new Piece();if(DateTime.UtcNow<p.Next)continue;
      if(p.Sound==null&&!p.SoundLost){k=i;picture=false;}else if(pictures&&p.Picture==null&&!p.PictureLost){k=i;picture=true;}}}
    if(k<0){wake.WaitOne(200);continue;}
    string name=(picture?"v":"a")+k.ToString("D5")+(picture?".webm":".opk");
    try{var started=DateTime.UtcNow;var data=Get(Base+Key+"/"+name);var ms=(DateTime.UtcNow-started).TotalMilliseconds;
     string path=null;Sound sound=null;
     if(picture){path=Path.Combine(folder,name);File.WriteAllBytes(path,data);}else sound=Parse(data,k);
     lock(gate){if(!pieces.TryGetValue(k,out var p)){if(path!=null)try{File.Delete(path);}catch{}continue;}if(picture)p.Picture=path;else p.Sound=sound;p.Tries=0;}
     Interlocked.Add(ref Bytes,data.Length);Fetched++;Failures=0;SlowestMs=Math.Max(SlowestMs*.9,ms);}
    catch(Exception e){Failures++;LastError=e.GetType().Name+": "+e.Message;
     lock(gate){if(pieces.TryGetValue(k,out var p)){p.Tries++;p.Next=DateTime.UtcNow.AddSeconds(Math.Min(4,.25*p.Tries));if(p.Tries>=8){if(picture)p.PictureLost=true;else p.SoundLost=true;}}}
     wake.WaitOne(100);}
   }
  }
  static byte[] Get(string url){
   var request=(HttpWebRequest)WebRequest.Create(url);request.Timeout=8000;request.ReadWriteTimeout=8000;request.KeepAlive=true;request.UserAgent="StarlightCabaret-screen";request.AutomaticDecompression=DecompressionMethods.None;
   using(var response=(HttpWebResponse)request.GetResponse())using(var stream=response.GetResponseStream())using(var memory=new MemoryStream(response.ContentLength>0&&response.ContentLength<(16<<20)?(int)response.ContentLength:1<<16)){
    var buffer=new byte[1<<16];int n;while((n=stream.Read(buffer,0,buffer.Length))>0){memory.Write(buffer,0,n);if(memory.Length>(16<<20))throw new InvalidDataException("segment too large");}
    return memory.ToArray();}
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
  public void Dispose(){stop=true;wake.Set();try{worker.Join(1000);}catch{}lock(gate){pieces.Clear();}try{Directory.Delete(folder,true);}catch{}}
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
