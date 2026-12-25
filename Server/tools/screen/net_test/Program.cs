// The player's side of the hall screen without the game: N clients play a video from the given addresses, each with a
// playhead of its own that starts when three segments are here (or after 8 s, the room's longest wait) and never stops.
//   NetTest <clients> <seconds> <segments> <key> <base,base,...> [small]
// Prints per client: seconds to ready, segments whose sound / picture was not there when the playhead came to them, the
// longest stretch without sound, how many came small; then the ways.
using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Threading;
namespace Photon.Voice{public enum FrameFlags{}public struct FrameBuffer{public FrameBuffer(byte[] b,FrameFlags f,int n){}public void Release(){}}public class FrameOut<T>{public T[] Buf=new T[0];}}
namespace POpusCodec.Enums{public enum SamplingRate{Sampling48000}public enum Channels{Stereo}}
namespace POpusCodec{public class OpusDecoder<T>:IDisposable{public OpusDecoder(Action<Photon.Voice.FrameOut<T>> o,Enums.SamplingRate r,Enums.Channels c,int n){}public void DecodePacket(ref Photon.Voice.FrameBuffer b,bool e){}public void Dispose(){}}}
namespace StarlightCabaret{
static class Program{
 static void Main(string[] a){
  int clients=int.Parse(a[0]),seconds=int.Parse(a[1]),segments=int.Parse(a[2]);string key=a[3];var bases=a[4].Split(',');bool small=a.Length>5;
  string cache=Path.Combine(Path.GetTempPath(),"nettest-"+Environment.ProcessId);ThreadPool.SetMinThreads(200,200);
  var rows=new string[clients];var threads=new List<Thread>();var ready=new double[clients];var lostS=new int[clients];var lostP=new int[clients];
  for(int i=0;i<clients;i++){int n=i;var t=new Thread(()=>One(n));threads.Add(t);t.Start();}
  foreach(var t in threads)t.Join();
  if(clients<4)foreach(var r in rows)Console.WriteLine(r);
  Array.Sort(ready);
  Console.WriteLine("ALL clients "+clients+" ready p50 "+ready[clients/2].ToString("F1")+" max "+ready[clients-1].ToString("F1")+" s; of "+segments*clients+" segments sound late "+lostS.Sum()+", picture late "+lostP.Sum());
  try{Directory.Delete(cache,true);}catch{}
  void One(int n){
   var net=new ScreenNet();net.Use(bases);using var s=new ScreenStream(net,bases[0],key,2,Path.Combine(cache,n.ToString()),small);
   var all=new[]{new[]{0,segments}};var t0=DateTime.UtcNow;s.Want(all,0,10,true,segments);double at=-1;
   while((DateTime.UtcNow-t0).TotalSeconds<60){Thread.Sleep(50);s.Want(all,0,10,true,segments);if(s.Percent(3)>=100){at=(DateTime.UtcNow-t0).TotalSeconds;break;}}
   ready[n]=at<0?60:at;double start=Math.Min(8,ready[n]);var began=t0.AddSeconds(start);int gap=0,worst=0,smalls=0;var lateS=new List<int>();var lateP=new List<int>();
   for(int k=0;k<segments&&k*2<seconds;k++){
    while((DateTime.UtcNow-began).TotalSeconds<k*2){Thread.Sleep(20);int now=(int)Math.Max(0,(DateTime.UtcNow-began).TotalSeconds/2);s.Want(all,now,now+10,true,segments);}
    if(s.SoundOf(k)==null){lateS.Add(k);gap++;worst=Math.Max(worst,gap);}else gap=0;
    var p=s.Picture(k);if(p==null)lateP.Add(k);else if(Path.GetFileName(p)[0]=='l')smalls++;}
   lostS[n]=lateS.Count;lostP[n]=lateP.Count;
   rows[n]="client "+n+" ready "+ready[n].ToString("F1")+" s; sound late "+lateS.Count+" ["+string.Join(",",lateS)+"], picture late "+lateP.Count+" ["+string.Join(",",lateP)+"], longest without sound "+worst*2+" s, small "+smalls+", "+(s.Bytes/1000)+" kB; "+net.Report();}
 }}}
