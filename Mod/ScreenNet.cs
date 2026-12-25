using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Threading;
namespace StarlightCabaret
{
    /// The way of the hall screen's segments to this player (2.34.78): several addresses of the same files (the evening
    /// server's web port, its film port, later a relay), and files taken in pieces that go on over any of them.
    ///
    /// Some providers let a connection through and freeze it after the first 16-20 kB; some lines lose packets or fall
    /// silent for a while. So a piece that stops is not waited for: what has come is kept, and the rest is asked for on a
    /// new connection, on the next address if need be. An address that keeps freezing gets pieces small enough to pass
    /// before that, many at a time; one that does not answer rests. What is measured is kept for the next video.
    /// No Unity in here: Server/tools/screen/net_test runs it against a proxy that does all this on purpose.
    internal sealed class ScreenNet
    {
        internal sealed class Route
        {
            internal readonly Uri Base;internal int Cap=Whole;internal double Rate;internal int Fails,Freezes,FrozeAt;internal DateTime Rest,Grown;
            internal long Bytes;internal int Testing;internal string LastError="";IPAddress[] at;DateTime atUntil;
            internal Route(string url){Base=new Uri(url);}
            internal bool Small=>Cap<=32<<10;
            internal IPAddress[] Address()
            {
                lock(this)
                {
                    if(at!=null&&DateTime.UtcNow<atUntil)return at;
                    if(IPAddress.TryParse(Base.Host,out var ip)){at=new[]{ip};atUntil=DateTime.MaxValue;return at;}
                }
                var asked=Dns.BeginGetHostAddresses(Base.Host,null,null);
                if(!asked.AsyncWaitHandle.WaitOne(4000)){if(at!=null)return at;throw new IOException("no name answer");}
                IPAddress[] found;try{found=Dns.EndGetHostAddresses(asked);}catch(Exception){if(at!=null)return at;throw;}
                Array.Sort(found,(a,b)=>(a.AddressFamily==AddressFamily.InterNetwork?0:1)-(b.AddressFamily==AddressFamily.InterNetwork?0:1));
                lock(this){at=found;atUntil=DateTime.UtcNow.AddMinutes(1);}
                return found;
            }
        }
        internal const int Whole=256<<10,Least=6<<10;
        /// How long a connection may take, and how long one may say nothing (ms).
        internal static int ConnectMs=2500,SilentMs=1500;
        /// A word on every connection, for the probe; nobody else sets it.
        internal static Action<string> Trace;static readonly DateTime epoch=DateTime.UtcNow;
        static void Say(Route r,string what){var t=Trace;if(t!=null)t((DateTime.UtcNow-epoch).TotalSeconds.ToString("F2")+" :"+r.Base.Port+" "+what);}
        readonly object gate=new object();readonly List<Route> routes=new List<Route>();
        readonly Queue<(DateTime at,int bytes,double ms)> last=new Queue<(DateTime,int,double)>();
        DateTime lastByte=DateTime.MinValue;int failuresSince;
        internal Route[] Routes{get{lock(gate)return routes.ToArray();}}
        /// The addresses in the server's order; what is known of one that stays is kept.
        internal void Use(IEnumerable<string> bases)
        {
            lock(gate)
            {
                var next=new List<Route>();
                foreach(var b in bases)
                {
                    if(string.IsNullOrEmpty(b)||next.Exists(r=>r.Base.OriginalString==b)||!Uri.TryCreate(b,UriKind.Absolute,out var uri)||uri.Scheme!="http"&&uri.Scheme!="https")continue;
                    next.Add(routes.Find(r=>r.Base.OriginalString==b)??new Route(b));
                }
                routes.Clear();routes.AddRange(next);
            }
        }
        /// The best address for the next piece: one nobody has measured yet (once each), then the fastest that does not rest.
        internal Route Pick(Route not=null)
        {
            lock(gate)
            {
                var now=DateTime.UtcNow;Route best=null;double bestRate=-1;
                foreach(var r in routes)
                {
                    if(r.Rest>now)continue;
                    if(r.Rate==0&&r.Fails==0){if(r.Testing==0){r.Testing=1;return r;}if(best==null){best=r;bestRate=0;}continue;}
                    double rate=r.Rate*(r==not?.3:1);if(rate>bestRate){best=r;bestRate=rate;}
                }
                if(best!=null)return best;
                // All of them rest: the one that has rested enough soonest is asked all the same.
                foreach(var r in routes)if(best==null||r.Rest<best.Rest)best=r;
                return best;
            }
        }
        /// What was measured is forgotten: every way is asked afresh.
        internal void Forget(){lock(gate){for(int i=0;i<routes.Count;i++)routes[i]=new Route(routes[i].Base.OriginalString);last.Clear();failuresSince=0;lastByte=DateTime.MinValue;}}
        internal bool AllRest{get{lock(gate){var now=DateTime.UtcNow;return routes.Count>0&&routes.TrueForAll(r=>r.Rest>now);}}}
        /// Pieces at a time: a frozen way needs many small ones; an open one two, so that the urgent one is not kept waiting;
        /// one that is slow or loses packets a few more, of the same file: each connection has its own bad moments.
        internal int Lanes{get{lock(gate){var now=DateTime.UtcNow;foreach(var r in routes)if(r.Rest<=now&&!r.Small&&r.Rate>0)return Weak(r)?6:2;foreach(var r in routes)if(r.Small)return 8;return 3;}}}
        /// How much of a file to ask for at a time: what the fastest open way lets through.
        internal int PieceSize{get{lock(gate){var now=DateTime.UtcNow;Route best=null;foreach(var r in routes)if(r.Rest<=now&&(best==null||r.Rate>best.Rate))best=r;return best==null?Whole:Math.Max(Least,Weak(best)?Math.Min(48<<10,best.Cap):best.Cap);}}}
        static bool Weak(Route r)=>r.Rate>0&&r.Rate<250e3;
        /// Bytes a second over the last ten seconds in which something was fetched; 0 while not known.
        internal double Rate{get{lock(gate){Trim();double bytes=0,ms=0;foreach(var x in last){bytes+=x.bytes;ms+=x.ms;}return ms>300?bytes/ms*1000:0;}}}
        /// Nothing at all has come for a while though it was asked for.
        internal bool Dead{get{lock(gate)return failuresSince>=3&&(DateTime.UtcNow-lastByte).TotalSeconds>4;}}
        void Trim(){var old=DateTime.UtcNow.AddSeconds(-10);while(last.Count>4&&last.Peek().at<old)last.Dequeue();}
        void Came(Route r,int bytes,double ms,int lanes)
        {
            lock(gate)
            {
                r.Bytes+=bytes;double rate=bytes/Math.Max(1,ms)*1000;r.Rate=r.Rate==0?rate:r.Rate*.7+rate*.3;r.Testing=0;
                last.Enqueue((DateTime.UtcNow,bytes,ms/Math.Max(1,lanes)));Trim();
            }
        }
        void Good(Route r){lock(gate){r.Fails=0;r.Rest=DateTime.MinValue;if(r.Cap<Whole&&(DateTime.UtcNow-r.Grown).TotalSeconds>30){r.Cap=Math.Min(Whole,r.Cap*2);r.Grown=DateTime.UtcNow;r.Freezes=r.FrozeAt=0;}}}
        /// Stopped after `got` bytes of this connection; `silent`: not a word more, neither data nor an end.
        void Froze(Route r,int got,bool silent,string why)
        {
            lock(gate)
            {
                r.LastError=why;r.Testing=0;
                if(got>0)
                {
                    // Fallen silent twice after a like amount: this way lets only so much through. The next pieces are smaller
                    // than that. (A connection that is reset, or silent after a lot, is a bad moment and no rule.)
                    r.Rate*=.8;if(!silent||got>300<<10)return;
                    bool like=r.FrozeAt>0&&got<r.FrozeAt*2&&got*2>r.FrozeAt;r.FrozeAt=got;
                    // (What one address has taught counts for the others: it is the same provider in between. Both learn it at once.)
                    foreach(var o in routes)if(o!=r&&o.FrozeAt>0&&got<o.FrozeAt*2&&got*2>o.FrozeAt){like=true;if(o.Cap==Whole){o.Cap=Math.Max(Least,(int)(o.FrozeAt*.75));o.Grown=DateTime.UtcNow;o.Freezes++;}}
                    if(r.Cap<Whole||like){r.Freezes++;r.Cap=Math.Max(Least,Math.Min(r.Cap,(int)(got*.75)));r.Grown=DateTime.UtcNow;}
                    return;
                }
                r.Fails++;r.Rate*=.5;failuresSince++;
                if(r.Fails>=2)r.Rest=DateTime.UtcNow.AddSeconds(Math.Min(45,3*Math.Pow(2,Math.Min(4,r.Fails-2))));
                // Not one byte of small pieces either: not a matter of their size.
                if(r.Fails>=6)r.Cap=Whole;
            }
        }

        /// One connection, kept by the lane that opened it while it is good for more.
        internal sealed class Line:IDisposable
        {
            internal Route Route;internal TcpClient Client;internal Stream Stream;internal int Carried;internal DateTime Used;
            readonly byte[] buffer=new byte[16<<10];int at,have;
            internal int Read(byte[] into,int offset,int count)
            {
                if(at<have){int n=Math.Min(count,have-at);Buffer.BlockCopy(buffer,at,into,offset,n);at+=n;return n;}
                return Stream.Read(into,offset,count);
            }
            internal string ReadLine()
            {
                var line=new StringBuilder();
                while(true)
                {
                    if(at==have){at=0;have=Stream.Read(buffer,0,buffer.Length);if(have<=0){have=0;throw new IOException("closed");}}
                    char c=(char)buffer[at++];if(c=='\n')return line.ToString().TrimEnd('\r');line.Append(c);if(line.Length>8192)throw new InvalidDataException("long header");
                }
            }
            public void Dispose(){try{Stream?.Dispose();}catch{}try{Client?.Close();}catch{}}
        }
        Line Open(Route r)
        {
            Exception first=null;
            foreach(var ip in r.Address())
            {
                var c=new TcpClient(ip.AddressFamily){NoDelay=true};
                try
                {
                    var asked=c.BeginConnect(ip,r.Base.Port,null,null);if(!asked.AsyncWaitHandle.WaitOne(ConnectMs))throw new IOException("no connection");c.EndConnect(asked);
                    Say(r,"open");c.ReceiveTimeout=SilentMs;c.SendTimeout=SilentMs;Stream s=c.GetStream();
                    if(r.Base.Scheme=="https"){var tls=new SslStream(s,false,ServicePointManager.ServerCertificateValidationCallback);s=tls;tls.ReadTimeout=tls.WriteTimeout=Math.Max(3000,SilentMs);tls.AuthenticateAsClient(r.Base.Host,null,SslProtocols.Tls12,false);tls.ReadTimeout=SilentMs;}
                    return new Line{Route=r,Client=c,Stream=s,Used=DateTime.UtcNow};
                }
                catch(Exception e){first??=e;try{c.Close();}catch{}}
            }
            throw first??new IOException("no address");
        }

        /// A file as it comes, in any order of its pieces.
        internal sealed class Part
        {
            internal readonly string Path;internal byte[] Data;internal int Total=-1,Got;internal readonly List<(int from,int to)> Missing=new List<(int,int)>();
            internal int Busy,Tries;internal DateTime Next;internal bool Gone;
            internal Part(string path){Path=path;Missing.Add((0,int.MaxValue));}
            internal bool Done=>Total>=0&&Got>=Total;
            /// The next stretch nobody is fetching, at most `size` long.
            internal bool Take(int size,out int from,out int to)
            {
                from=to=0;if(Gone||Missing.Count==0||Total<0&&Busy>0)return false;
                (from,to)=Missing[0];if(to-from>size){to=from+size;Missing[0]=(to,Missing[0].to);}else Missing.RemoveAt(0);
                Busy++;return true;
            }
            internal void Back(int from,int to){if(Total>=0)to=Math.Min(to,Total);if(from<to)Missing.Insert(0,(from,to));}
        }
        const int Biggest=16<<20;
        /// Fetch one stretch [from,to) of a file on this lane; `line` is the lane's connection, kept or replaced. Takes the
        /// lock of `part` for its state. -> whether anything came. Never throws.
        internal bool Fetch(Part part,int from,int to,ref Line line,int lanes,Func<bool> stop)
        {
            Route r=null;int at=from;var began=DateTime.UtcNow;bool kept=false,answered=false;string why="";
            try
            {
                var best=Pick();if(best==null)throw new IOException("no address");
                if(line!=null&&(line.Route!=best||line.Carried+(to-from)>best.Cap&&best.Cap<Whole||(began-line.Used).TotalSeconds>15)){line.Dispose();line=null;}
                r=best;kept=line!=null;Say(r,"wants "+part.Path.Substring(part.Path.Length-11)+" "+from+"+"+(to-from)+(kept?" (kept)":""));if(line==null)line=Open(r);
                int ask=(int)Math.Min((long)to,(long)from+Math.Max(Least,r.Cap));
                var head=Encoding.ASCII.GetBytes("GET "+r.Base.AbsolutePath+part.Path+" HTTP/1.1\r\nHost: "+r.Base.Authority+"\r\nRange: bytes="+from+"-"+(ask-1)+"\r\nUser-Agent: StarlightCabaret-screen\r\nAccept: */*\r\nConnection: "+(r.Small?"close":"keep-alive")+"\r\n\r\n");
                line.Stream.Write(head,0,head.Length);
                string status=line.ReadLine();int code=status.Length>12&&int.TryParse(status.Substring(9,3),out int c)?c:0;
                long length=-1;int start=0,total=-1;bool close=r.Small;string text;
                while((text=line.ReadLine()).Length>0)
                {
                    int colon=text.IndexOf(':');if(colon<1)continue;string name=text.Substring(0,colon).ToLowerInvariant(),value=text.Substring(colon+1).Trim();
                    if(name=="content-length")long.TryParse(value,out length);
                    else if(name=="connection"&&value.ToLowerInvariant()=="close")close=true;
                    else if(name=="transfer-encoding")throw new InvalidDataException("unexpected encoding");
                    else if(name=="content-range"&&value.StartsWith("bytes ")){int dash=value.IndexOf('-'),slash=value.IndexOf('/');if(dash>6&&slash>dash){int.TryParse(value.Substring(6,dash-6),out start);int.TryParse(value.Substring(slash+1),out total);}}
                }
                answered=true;
                if(code==416&&from>0){lock(part)part.Gone=true;throw new InvalidDataException("another file now");}
                if(code!=200&&code!=206)throw new WebException("HTTP "+code);
                if(code==200){start=0;total=(int)Math.Min(length,int.MaxValue);}
                if(length<0||total<=0||total>Biggest||start>from)throw new InvalidDataException("unexpected answer");
                lock(part)
                {
                    if(part.Total<0){part.Total=total;part.Data=new byte[total];for(int i=part.Missing.Count-1;i>=0;i--){var m=part.Missing[i];part.Missing.RemoveAt(i);if(m.from<total)part.Missing.Insert(i,(m.from,Math.Min(m.to,total)));}}
                    else if(part.Total!=total)throw new InvalidDataException("another size");
                }
                // A server that knows no pieces sends the whole file: then the rest of it is taken along at once.
                if(code==200)lock(part){int rest=part.Missing.FindIndex(m=>m.from==to);if(rest>=0){to=part.Missing[rest].to;part.Missing.RemoveAt(rest);}}
                int end=Math.Min(to,total);var block=new byte[16<<10];long read=0;int pos=start;
                while(read<length)
                {
                    int n=line.Read(block,0,(int)Math.Min(block.Length,length-read));if(n<=0)throw new IOException("closed early");
                    read+=n;line.Carried+=n;lock(gate){lastByte=DateTime.UtcNow;failuresSince=0;}
                    int skip=Math.Max(0,at-pos),use=Math.Min(n-skip,end-at);if(use>0){lock(part){Buffer.BlockCopy(block,skip,part.Data,at,use);part.Got+=use;}at+=use;}pos+=n;
                    if(at>=end&&code==200||stop()){close|=read<length;break;}
                }
                // (Asked for less than wanted: the rest goes back.)
                if(at<end)lock(part)part.Back(at,end);
                line.Used=DateTime.UtcNow;if(close){line.Dispose();line=null;}
                Say(r,"got "+(at-from)+" in "+(int)(DateTime.UtcNow-began).TotalMilliseconds+" ms");Came(r,at-from,(DateTime.UtcNow-began).TotalMilliseconds,lanes);Good(r);
                lock(part){part.Busy--;part.Tries=0;}
                return true;
            }
            catch(Exception e)
            {
                why=e.GetType().Name+": "+e.Message;int carried=line?.Carried??0;line?.Dispose();line=null;
                lock(part){part.Busy--;part.Back(at,to);if(at==from){part.Tries++;if(!kept)part.Next=DateTime.UtcNow.AddMilliseconds(Math.Min(1500,answered?300*part.Tries:100*part.Tries));}}
                if(r!=null)
                {
                    Say(r,"broke after "+(at-from)+" in "+(int)(DateTime.UtcNow-began).TotalMilliseconds+" ms: "+why);
                    if(at>from)Came(r,at-from,(DateTime.UtcNow-began).TotalMilliseconds,lanes);
                    // (A kept connection the server has closed meanwhile is nobody's fault.)
                    if(!kept||carried>0&&at>from)Froze(r,at>from?Math.Max(1,carried):0,Silent(e),why);
                }
                return at>from;
            }
        }
        static bool Silent(Exception e){for(;e!=null;e=e.InnerException)if(e is SocketException s)return s.SocketErrorCode==SocketError.TimedOut||s.SocketErrorCode==SocketError.WouldBlock;return false;}
        /// As the game itself would ask, with the system's proxy: the last thing tried while no address answers.
        internal static byte[] Plain(string url)
        {
            var request=(HttpWebRequest)WebRequest.Create(url);request.Timeout=8000;request.ReadWriteTimeout=8000;request.KeepAlive=true;request.UserAgent="StarlightCabaret-screen";request.AutomaticDecompression=DecompressionMethods.None;
            using(var response=(HttpWebResponse)request.GetResponse())using(var stream=response.GetResponseStream())using(var memory=new MemoryStream())
            {
                var buffer=new byte[1<<16];int n;while((n=stream.Read(buffer,0,buffer.Length))>0){memory.Write(buffer,0,n);if(memory.Length>Biggest)throw new InvalidDataException("segment too large");}
                return memory.ToArray();
            }
        }
        internal string Report(){var s=new StringBuilder();foreach(var r in Routes)s.Append(s.Length>0?"; ":"").Append(r.Base.Scheme+":"+r.Base.Port).Append(' ').Append((r.Rate/1000).ToString("F0")).Append(" kB/s, piece ").Append(r.Cap>>10).Append("k, fails ").Append(r.Fails).Append(r.Rest>DateTime.UtcNow?" (rests)":"");return s.ToString();}
    }
}
