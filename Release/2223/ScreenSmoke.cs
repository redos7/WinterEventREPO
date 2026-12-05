using System;using System.IO;using System.Linq;using System.Text.Json.Nodes;using System.Threading;
class ScreenSmoke {
 static NativeClient c;static bool Wait(Func<bool> f,int seconds=20){var until=DateTime.UtcNow.AddSeconds(seconds);do{c.C.Service();if(f())return true;Thread.Sleep(10);}while(DateTime.UtcNow<until);return false;}
 static void Check(bool b,string why){if(!b)throw new Exception(why+"; error="+c.Error);Console.WriteLine("PASS "+why);}
 static void Cmd(object command)=>c.Send(new{op="action",value=new{action="screen",command}});
 static int Main(string[] args){try{c=new NativeClient(773);Check(Wait(()=>c.World!=null),"public Photon join and compact snapshot");
 File.WriteAllText(args[0],c.C.LocalPlayer.ActorNumber.ToString());Check(Wait(()=>c.World?["players"]?.AsArray().Any(p=>(int)p["actor"]==c.C.LocalPlayer.ActorNumber&&(string)p["role"]?["kind"]=="host")==true),"host role granted in isolated test room");
 Check(c.World["screen"]?["films"]?.AsObject().Count>0,"Plex catalog visible");Cmd(new{ @do="film",id="plex0000000011"});Check(Wait(()=>c.World["screen"]["queue"].AsArray().Any(q=>(string)q["id"]=="plex0000000011"&&(string)q["state"]=="ready"),40),"Plex item prepared");
 int item=(int)c.World["screen"]["queue"][0]["item"];Cmd(new{@do="show",item});Check(Wait(()=>c.World["screen_play"]!=null),"host shows film without operator");Cmd(new{@do="pause"});Check(Wait(()=>(bool?)c.World["screen_play"]?["playing"]==false),"pause acknowledged");Cmd(new{@do="seek_to",at=3600,item});Check(Wait(()=>Math.Abs((double?)c.World["screen_play"]?["at"]-3600??9999)<.1),"absolute one-hour seek acknowledged publicly");Check((bool)c.World["screen_play"]["playing"]==false,"seek preserves pause");Cmd(new{@do="seek",seconds=-60});Check(Wait(()=>Math.Abs((double?)c.World["screen_play"]?["at"]-3540??9999)<.1),"relative minus-one-minute seek");Cmd(new{@do="stop"});Check(Wait(()=>c.World["screen_play"]==null),"stop frees test screen");return 0;
 }catch(Exception e){Console.WriteLine("FAIL "+e.Message);return 1;}finally{if(c!=null){c.C.Disconnect();Wait(()=>c.Down,5);}}
 }
}
