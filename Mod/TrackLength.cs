using System;
using System.IO;
using System.Text;

namespace StarlightCabaret
{
    // A track's length from its own header, for the desk's library: a few kilobytes read, nothing decoded (decoding
    // a folder of tracks to learn their lengths would take the evening's first minute). 0 when the file does not say.
    internal static class TrackLength
    {
        internal static float Of(string path)
        {
            try
            {
                using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                {
                    var head=Read(f,0,(int)Math.Min(f.Length,65536));
                    switch(Path.GetExtension(path).ToLowerInvariant())
                    {
                        case ".wav":return Wav(head,f.Length);
                        case ".ogg":return Ogg(f,head);
                        case ".mp3":return Mp3(f,head);
                    }
                }
            }
            catch(Exception){}
            return 0;
        }
        static byte[] Read(FileStream f,long at,int count){var b=new byte[count];f.Position=at;int got=0;while(got<count){int n=f.Read(b,got,count-got);if(n<=0)break;got+=n;}if(got<count)Array.Resize(ref b,got);return b;}
        static bool Tag(byte[] b,int at,string tag){if(at<0||at+tag.Length>b.Length)return false;for(int i=0;i<tag.Length;i++)if(b[at+i]!=tag[i])return false;return true;}
        static uint U32(byte[] b,int at)=>(uint)(b[at]|b[at+1]<<8|b[at+2]<<16|b[at+3]<<24);
        static uint B32(byte[] b,int at)=>(uint)(b[at]<<24|b[at+1]<<16|b[at+2]<<8|b[at+3]);

        // RIFF: the format's bytes a second and the data chunk's size (a stream's writer may leave that 0 or -1: then
        // the rest of the file is the data).
        static float Wav(byte[] b,long fileLength)
        {
            if(!Tag(b,0,"RIFF")||!Tag(b,8,"WAVE"))return 0;
            uint rate=0;int at=12;
            while(at+8<=b.Length)
            {
                uint size=U32(b,at+4);
                if(Tag(b,at,"fmt ")&&at+16<=b.Length)rate=U32(b,at+16);
                else if(Tag(b,at,"data")){if(rate==0)return 0;long data=size==0||size==uint.MaxValue||at+8+size>fileLength?fileLength-at-8:size;return (float)(data/(double)rate);}
                at+=8+(int)Math.Min(size+(size&1),int.MaxValue-at-16);
            }
            return 0;
        }

        // Ogg: the last page's granule position is the stream's length in samples; the rate is in the first packet
        // (Vorbis; Opus always counts at 48 kHz less its pre-skip).
        static float Ogg(FileStream f,byte[] head)
        {
            double rate=0,skip=0;
            for(int i=0;i+20<head.Length;i++)
            {
                if(head[i]==1&&Tag(head,i+1,"vorbis")&&i+16<=head.Length){rate=U32(head,i+12);break;}
                if(Tag(head,i,"OpusHead")&&i+12<=head.Length){rate=48000;skip=head[i+10]|head[i+11]<<8;break;}
            }
            if(rate<=0)return 0;
            int span=(int)Math.Min(f.Length,65536);var tail=Read(f,f.Length-span,span);
            for(int i=tail.Length-27;i>=0;i--)
            {
                if(!Tag(tail,i,"OggS"))continue;
                long granule=(long)((ulong)U32(tail,i+6)|(ulong)U32(tail,i+10)<<32);
                if(granule>0)return (float)((granule-skip)/rate);
            }
            return 0;
        }

        static readonly int[,] Bitrates={
            {0,32,64,96,128,160,192,224,256,288,320,352,384,416,448},   // MPEG-1 layer I
            {0,32,48,56,64,80,96,112,128,160,192,224,256,320,384},      // MPEG-1 layer II
            {0,32,40,48,56,64,80,96,112,128,160,192,224,256,320},       // MPEG-1 layer III
            {0,32,48,56,64,80,96,112,128,144,160,176,192,224,256},      // MPEG-2/2.5 layer I
            {0,8,16,24,32,40,48,56,64,80,96,112,128,144,160}};          // MPEG-2/2.5 layers II and III
        static readonly int[] Rates={44100,48000,32000};

        // MP3: past an ID3 tag, the first frame; a Xing/Info or VBRI header in it counts the frames (a VBR file),
        // else the bitrate of that frame over the file's size (CBR).
        static float Mp3(FileStream f,byte[] b)
        {
            int at=0;
            if(Tag(b,0,"ID3")&&b.Length>10){at=10+(b[6]<<21|b[7]<<14|b[8]<<7|b[9]);if((b[5]&0x10)!=0)at+=10;if(at+4>b.Length)b=Read(f,at,(int)Math.Min(f.Length-at,8192));else b=Read(f,at,(int)Math.Min(f.Length-at,65536));}
            int offset=at;at=0;
            for(;at+4<=b.Length;at++)
            {
                if(b[at]!=0xFF||(b[at+1]&0xE0)!=0xE0)continue;
                int version=(b[at+1]>>3)&3,layer=(b[at+1]>>1)&3,bitIndex=b[at+2]>>4,rateIndex=(b[at+2]>>2)&3,mode=b[at+3]>>6;
                if(version==1||layer==0||bitIndex==0||bitIndex==15||rateIndex==3)continue;
                bool mpeg1=version==3;int rate=Rates[rateIndex]>>(version==3?0:version==2?1:2);
                int row=mpeg1?3-layer:layer==3?3:4;int kbps=Bitrates[row,bitIndex];
                int samples=layer==3?384:layer==2||mpeg1?1152:576;
                int side=mpeg1?(mode==3?17:32):(mode==3?9:17);
                int x=at+4+side;
                if(x+16<=b.Length&&(Tag(b,x,"Xing")||Tag(b,x,"Info"))&&(B32(b,x+4)&1)!=0){uint frames=B32(b,x+8);if(frames>0)return (float)(frames*(double)samples/rate);}
                if(at+36+18<=b.Length&&Tag(b,at+36,"VBRI")){uint frames=B32(b,at+36+14);if(frames>0)return (float)(frames*(double)samples/rate);}
                long audio=f.Length-offset-at;
                f.Position=Math.Max(0,f.Length-128);var end=Read(f,Math.Max(0,f.Length-128),(int)Math.Min(128,f.Length));if(Tag(end,0,"TAG"))audio-=128;
                return kbps>0?(float)(audio*8.0/(kbps*1000.0)):0;
            }
            return 0;
        }
    }
}
