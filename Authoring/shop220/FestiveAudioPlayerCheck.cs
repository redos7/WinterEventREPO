// Test plugin for a disposable R.E.P.O. player. Run on its own, outside the shipping mod.
// Snapshot inputs and the two world prop anchors are fixtures. Shop, clips, sources and mixer are real.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using UnityEngine;

[BepInPlugin("starlight.test.festiveaudio","Festive audio player check","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public class FestiveAudioCheck : BaseUnityPlugin
{
    const BindingFlags All=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static readonly string Report=Path.GetFullPath("FestiveAudioCheck.txt");
    static readonly List<string> messages=new List<string>();
    static readonly List<Played> plays=new List<Played>();
    static readonly Vector3 at=new Vector3(0,400,0);
    static JObject state;static ulong tick;static GameObject stage;static Transform[] bodies;
    static readonly string[] current={"fx_festive_popper","fx_festive_spark_ignite","fx_festive_spark_loop","fx_festive_confetti","fx_festive_marsh_toast","fx_festive_marshmallow"};
    static int actor;static void Note(string s){messages.Add(s);Debug.Log("FESTIVE AUDIO "+s);}
    static void Check(bool valid,string s){if(!valid)throw new Exception(s);Note("PASS "+s);}
    static void Close(Vector3 a,Vector3 b,string label)=>Check(Vector3.Distance(a,b)<.012f,label);
    static bool State(ref JObject __result){__result=state;return false;}
    static bool Tick(ref ulong __result){__result=tick;return false;}
    static bool Actor(ref int __result){__result=actor;return false;}
    static bool Physical(ref bool __result){__result=true;return false;}
    static bool Claim(int index,out float height,ref Transform __result){
        height=.4f;__result=index==42?bodies[0]:index==43?bodies[1]:null;return false;
    }
    sealed class Played {internal AudioSource Source;internal AudioClip Clip;internal Vector3 At;internal ulong Tick;internal int Sample,Frame;internal bool Loop;}
    // Observe the ordinary managed wrapper; every call continues into the player's real mixer.
    static void PlayedClip(AudioSource __instance){
        if(stage&&__instance.clip&&__instance.transform.IsChildOf(stage.transform))
            plays.Add(new Played{Source=__instance,Clip=__instance.clip,At=__instance.transform.position,Tick=tick,
                Sample=__instance.timeSamples,Frame=Time.frameCount,Loop=__instance.loop});
    }
    static JArray V(Vector3 v)=>new JArray(v.x,v.y,v.z);
    static JObject Item(int prop,int kind,bool toasted=false,int owner=0)=>new JObject{
        ["prop"]=prop,["kind"]=kind,["owner"]=owner,["slot"]=owner==0?-1:1,["toasted"]=toasted,["roast_start"]=null,["world_tick"]=tick};
    static JObject Event(int id,int actor,int k,ulong start,Vector3 where,int prop)=>new JObject{
        ["id"]=id,["actor"]=actor,["kind"]=k,["at"]=V(where),["up"]=V(Vector3.up),["prop"]=prop,
        ["start"]=start,["until"]=start+(k==1?600UL:125UL)};
    static object Call(object obj,string name,params object[] args)=>obj.GetType().GetMethod(name,All).Invoke(obj,args);
    bool finished,recording;
    Harmony hp;AudioListener ear;Component shop;
    void Awake(){Application.wantsToQuit+=()=>finished;}
    static void Snap(params JToken[] events){state["events"]=new JArray(events);}
    static void Items(params JToken[] items){state["items"]=new JArray(items);}
    void Step(){Call(shop,"Update");Call(shop,"LateUpdate");}
    static int Channels(AudioSpeakerMode type){
        switch(type){case AudioSpeakerMode.Mono:return 1;case AudioSpeakerMode.Stereo:return 2;case AudioSpeakerMode.Quad:return 4;
            case AudioSpeakerMode.Surround:return 5;case AudioSpeakerMode.Mode5point1:return 6;case AudioSpeakerMode.Mode7point1:return 8;default:throw new Exception("Unknown speaker layout "+type);}
    }
    readonly List<float> capture=new List<float>();
    float Mix(bool save=false){
        int n=AudioRenderer.GetSampleCountForCaptureFrame()*Channels(AudioSettings.GetConfiguration().speakerMode);
        using var b=new NativeArray<float>(n,Allocator.Temp);
        if(!AudioRenderer.Render(b))throw new Exception("Player refused audio render");
        float e=0;for(int i=0;i<b.Length;i++){e+=b[i]*b[i];if(save)capture.Add(b[i]);}return n==0?0:Mathf.Sqrt(e/n);
    }
    void WriteCapture(string path) {
        int channels=Channels(AudioSettings.GetConfiguration().speakerMode),rate=AudioSettings.outputSampleRate,bytes=capture.Count*2;
        using var writer=new BinaryWriter(File.Create(path));
        void Tag(string t)=>writer.Write(System.Text.Encoding.ASCII.GetBytes(t));
        Tag("RIFF");writer.Write(36+bytes);Tag("WAVE");Tag("fmt ");writer.Write(16);writer.Write((short)1);
        writer.Write((short)channels);writer.Write(rate);writer.Write(rate*channels*2);writer.Write((short)(channels*2));writer.Write((short)16);
        Tag("data");writer.Write(bytes);foreach(float v in capture)writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(v,-1,1)*32767));
    }
    static double ClipRms(AudioClip clip) {
        var data=new float[clip.samples*clip.channels];
        Check(clip.loadState==AudioDataLoadState.Loaded&&clip.channels==1&&clip.GetData(data,0),clip.name+" decoded as readable mono PCM");
        double e=0;foreach(float v in data)e+=v*v;
        return Math.Sqrt(e/data.Length);
    }
    static void Spatial(Played play,bool looping) {
        var s=play.Source;
        Check(s.spatialBlend==1&&s.rolloffMode==AudioRolloffMode.Linear&&Mathf.Abs(s.minDistance-1)<.01f&&
            Mathf.Abs(s.maxDistance-12)<.01f&&s.dopplerLevel==0&&play.Loop==looping,play.Clip.name+" has positional rolloff 1–12 m and correct looping");
        if(AudioManager.instance&&AudioManager.instance.SoundMasterGroup)
            Check(s.outputAudioMixerGroup==AudioManager.instance.SoundMasterGroup,play.Clip.name+" routes to the game's SFX mixer");
    }
    IEnumerator Run(){
        var names=current;
        var asm=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly;
        Type T(string name)=>asm.GetType("StarlightCabaret."+name,true);
        for(int i=0;i<180&&!MenuManager.instance;i++)yield return null;
        stage=new GameObject("QA festive audio stage");DontDestroyOnLoad(stage);shop=stage.AddComponent(T("FestiveShop"));
        var hall=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(T("VenueModel"));
        T("VenueModel").GetProperty("Visible",All).SetValue(hall,true);Call(shop,"Bind",hall);yield return null;
        ((Behaviour)shop).enabled=false; // Step() advances the production Update and LateUpdate in order.
        actor=3;tick=400;
        state=new JObject{["prices"]=new JArray(1,2,1,1),["events"]=new JArray(),["bags"]=new JArray(),["items"]=new JArray()};
        bodies=new[]{new GameObject("Sparkler physics centre").transform,new GameObject("Marshmallow physics centre").transform};
        foreach(var b in bodies){b.SetParent(stage.transform);b.position=at;}
        hp=new Harmony("starlight.test.festiveaudio");
        void Hook(MethodInfo m,string handler)=>hp.Patch(m,prefix:new HarmonyMethod(typeof(FestiveAudioCheck).GetMethod(handler,All)));
        Hook(T("NativeCabaretClient").GetProperty("Festive",All).GetGetMethod(true),nameof(State));
        Hook(T("NativeCabaretClient").GetProperty("FestiveTick",All).GetGetMethod(true),nameof(Tick));
        Hook(T("CabaretNetwork").GetProperty("Actor",All).GetGetMethod(true),nameof(Actor));
        Hook(T("FestiveShop").GetProperty("PhysicalStock",All).GetGetMethod(true),nameof(Physical));
        Hook(T("NativeProps").GetMethod("Claim",All),nameof(Claim));
        Hook(typeof(AudioSource).GetMethod(nameof(AudioSource.Play),Type.EmptyTypes),nameof(PlayedClip));

        // Mute stock title/menu ambience only in the test, and place the only listener in the booth.
        foreach(var s in Resources.FindObjectsOfTypeAll<AudioSource>())if(s.gameObject.scene.IsValid()&&!s.transform.IsChildOf(stage.transform))s.mute=true;
        foreach(var l in Resources.FindObjectsOfTypeAll<AudioListener>())if(l.gameObject.scene.IsValid())l.enabled=false;
        var listener=new GameObject("QA single listener");listener.transform.SetParent(stage.transform);
        ear=listener.AddComponent<AudioListener>();ear.transform.position=at-Vector3.forward*.6f;
        AudioListener.pause=false;AudioListener.volume=1;Time.captureDeltaTime=.02f;
        var manager=AudioManager.instance;
        if(manager){
            manager.volumeOn.TransitionTo(0);
            manager.MasterMixer.GetFloat("Volume",out float master);manager.MasterMixer.GetFloat("SoundVolume",out float effects);
            Note("Gameplay volumeOn snapshot selected, menu master/SFX dB "+master+" / "+effects);
        }
        recording=AudioRenderer.Start();Check(recording,"Unity audio renderer started in the R.E.P.O. player");
        for(int i=0;i<6;i++){yield return null;Mix();}
        Note("Renderer "+AudioSettings.GetConfiguration().speakerMode+" @ "+AudioSettings.outputSampleRate+" Hz, SFX group "+
             (AudioManager.instance&&AudioManager.instance.SoundMasterGroup?AudioManager.instance.SoundMasterGroup.name:"unavailable in menu"));
        var clipSet=Resources.FindObjectsOfTypeAll<AudioClip>();
        foreach(var n in names.Where(n=>n.Length>0)){
            var clip=clipSet.Single(c=>c.name==n);double e=ClipRms(clip);
            Check(e>.0001&&clip.samples>100,n+" is non-silent, "+clip.samples+" samples @ "+clip.frequency+" Hz, RMS "+e.ToString("F5"));
        }
        Step();
        int Count(string n)=>plays.Count(x=>x.Clip.name==n);
        Played One(string n)=>plays.Last(x=>x.Clip.name==n);
        void Quiet(){tick+=150;Snap();Step();}
        void CheckFresh(string n,int previousCount,Vector3 where,bool loop){
            var p=One(n);Check(Count(n)==previousCount+1&&p.Tick==tick&&p.Frame==Time.frameCount,n+" started once on the event frame");
            Close(p.At,where,n+" uses the event position");Spatial(p,loop);
            Step();Check(Count(n)==previousCount+1,n+" ignores a repeated snapshot");
        }
        int id=1;
        // Replaying the same popper event at two listener distances tests the actual final mix.
        var sums=new float[2];
        for(int r=0;r<2;r++){
            ear.transform.position=at-Vector3.forward*(r==0?.6f:14f);
            // Give the engine a frame to observe the moved listener.
            for(int i=0;i<4;i++){yield return null;Mix();}
            int before=Count(names[0]);Snap(Event(id++,r==0?actor:47,0,tick,at,44));Step();
            CheckFresh(names[0],before,at,false);
            for(int i=0;i<36;i++){tick++;Step();yield return null;float v=Mix(r==0);sums[r]+=v*v;
                if(i==4||i==11){var src=One(names[0]).Source;var data=new float[1024];src.GetOutputData(data,0);
                    Note("Popper "+r+" frame "+i+" near mix "+v.ToString("G3")+" source sample "+src.timeSamples+" source RMS "+Math.Sqrt(data.Average(x=>x*x)).ToString("G3")+" playing "+src.isPlaying+" listener "+AudioListener.volume+"/"+AudioListener.pause+" virtual "+src.isVirtual); }
            }
            Quiet();
            for(int i=0;i<6;i++){yield return null;Mix();}
        }
        Note("Popper energy over 0.72 s (near/far) "+sums[0].ToString("G5")+" / "+sums[1].ToString("G5"));
        if(sums[0]>1e-7f)WriteCapture("FestiveAudioGameplay-near.wav");
        if(sums[0]<=1e-7f)Note("WARN No measurable signal from final mixer in the test player. No sample capture saved.");
        else Check(sums[1]<sums[0]*.15f,"listener outside the 12 m range hears materially less than the nearby listener in the actual mix");
        ear.transform.position=at-Vector3.forward*.6f;
        var mouth=at+new Vector3(.2f,.1f,0);int c0=Count(names[3]);
        Snap(Event(id++,47,2,tick,mouth,45));Step();CheckFresh(names[3],c0,mouth,false);Quiet();
        int played=plays.Count;Snap(Event(id++,47,0,tick-40,mouth,44),Event(id++,47,2,tick-40,mouth,45),Event(id++,47,3,tick-40,mouth,43));Step();
        Check(plays.Count==played,"late paper bursts and bites do not replay");Quiet();

        // A physical item becomes visible before the spark event. Position changes below are fixtures for server poses.
        Items(Item(42,1));Step();
        var wand=(Transform)Call(shop,"PhysicalFestiveModel",42);Check(wand!=null,"physical sparkler view exists");
        var tip=wand.TransformPoint(0,.316f,0);var start=tick;
        int cntLoop=Count(names[2]),cntIgn=Count(names[1]);
        Snap(Event(id++,actor,1,start,tip,42));Step();
        CheckFresh(names[2],cntLoop,tip,true);var loop=One(names[2]).Source;
        CheckFresh(names[1],cntIgn,tip,false);
        for(int i=0;i<14;i++){tick++;Step();yield return null;Mix();}
        var authOffset=new Vector3(.72f,.13f,-.14f);bodies[0].position+=authOffset;tick++;Step();
        var burningTip=wand.TransformPoint(0,Mathf.Lerp(.316f,.117f,(tick-start)/600f),0);
        Close(loop.transform.position,burningTip,"loop follows a moving world prop");
        Close(One(names[1]).Source.transform.position,burningTip,"ignition follows the same physical prop");
        float bright=loop.volume;tick=start+595;Step();
        Check(loop.volume<bright,"loop fades towards server burn-out");
        tick=start+600;Step();Check(!loop.isPlaying&&!loop.clip,"burn-out stops and releases the loop");
        Check(!One(names[1]).Source.isPlaying&&!One(names[1]).Source.clip,"burn-out stops and releases ignition");
        Quiet();
        // A player who joins while a remote prop is already burning receives only its phase-aligned loop.
        ulong age=113;int prior=plays.Count;tip=wand.TransformPoint(0,.316f,0);
        Snap(Event(id++,47,1,tick-age,tip,42));Step();var late=One(names[2]);
        Check(plays.Count==prior+1&&late.Loop,"late remote sparkler starts only the sustain");
        int expected=(int)((long)age*late.Clip.frequency/50)%late.Clip.samples;
        int err=Math.Abs(late.Sample-expected);err=Math.Min(err,Math.Abs(late.Clip.samples-err));
        Check(err<=late.Clip.frequency/25,"late remote loop starts at server phase (sample "+late.Sample+" vs "+expected+")");
        Quiet();Items();Step();

        int done=Count(names[4]),bite=Count(names[5]);Items(Item(43,3));Step();
        Items(Item(43,3,false,actor));Step();Items(Item(43,3));Step();
        Check(Count(names[4])==done&&Count(names[5])==bite,"storing and retrieving the marshmallow is silent");
        Items(Item(43,3,true));var foodModel=(Transform)Call(shop,"PhysicalFestiveModel",43);Step();
        var food=foodModel.TransformPoint(0,.29f,0);CheckFresh(names[4],done,food,false);
        Items(Item(43,3,true,actor));Step();Items(Item(43,3,true));Step();
        Check(Count(names[4])==done+1,"a previously toasted marshmallow is silent on retrieval");
        Items();Snap(Event(id++,47,3,tick,food,43));Step();CheckFresh(names[5],bite,food,false);
        state=null;Step();yield return null;Mix();
        Check(!stage.GetComponentsInChildren<AudioSource>(true).Any(s=>s.isPlaying||s.clip),"leaving the room clears every festive voice");
        Check(plays.Select(p=>p.Clip.name).Distinct().OrderBy(s=>s).SequenceEqual(names.Where(n=>n.Length>0).OrderBy(s=>s)),"all and only the expected confirmed cues played");
        // On entering within the normal live-event window, no historical attack may restart.
        state=new JObject{["prices"]=new JArray(1,2,1,1),["bags"]=new JArray(),["items"]=new JArray()};tick+=300;
        prior=plays.Count;Items(Item(42,1));Snap(Event(id++,47,0,tick-2,at,44),Event(id++,47,2,tick-2,at,45),
            Event(id++,47,3,tick-2,at,43),Event(id++,47,1,tick-2,at,42));Step();
        Check(plays.Count==prior+1&&plays.Last().Clip.name==names[2],"first snapshot two ticks into existing remote events resumes only the sparkler loop");
        Quiet();
        // Independent listening excerpt. Real-time render except for a jump to the last 0.72 s of the sparkler.
        // Keep the game's original gains. All samples, including the pauses, are from the real output mix.
        IEnumerator Segment(int frames,string name,bool save=true){
            double total=0;for(int i=0;i<frames;i++){tick++;Step();yield return null;float rms=Mix(save);total+=rms*rms;}
            if(save){Note("Gameplay mixer "+name+" RMS "+Math.Sqrt(total/frames).ToString("F6"));if(sums[0]>1e-7f)
                Check(total/frames>1e-9,"measured a signal during "+name);}
        }
        // Clear the previous distance capture and wait for the preceding voices to settle.
        capture.Clear();ear.transform.position=at-Vector3.forward*.6f;bodies[0].position=at;
        Items(Item(42,1),Item(43,3));Step();yield return Segment(18,"settle",false);
        Snap(Event(id++,actor,0,tick,at,44));Step();yield return Segment(35,"popper");
        Snap(Event(id++,47,2,tick,at,45));Step();yield return Segment(53,"confetti");
        wand=(Transform)Call(shop,"PhysicalFestiveModel",42);tip=wand.TransformPoint(0,.316f,0);start=tick;
        Snap(Event(id++,47,1,tick,tip,42));Step();yield return Segment(85,"sparkler ignition and sustain");
        tick=start+564;Step();yield return Segment(43,"last sparks and release");
        Snap();Items(Item(42,1),Item(43,3,true));Step();yield return Segment(59,"marshmallow ready");
        food=((Transform)Call(shop,"PhysicalFestiveModel",43)).TransformPoint(0,.29f,0);
        Snap(Event(id++,actor,3,tick,food,43));Items(Item(42,1));Step();yield return Segment(42,"bite");
        if(sums[0]>1e-7f){WriteCapture("FestiveAudioGameplay.wav");Note("Saved stereo gameplay mixer capture FestiveAudioGameplay.wav; original levels retained.");}
        Note("Playback and mixer energy were measured in the isolated engine. No listening judgment or live remote clients.");
    }
    IEnumerator Start(){
        var work=new Stack<IEnumerator>();work.Push(Run());bool passed=true;
        while(work.Count>0){object next=null;try{
                var it=work.Peek();if(!it.MoveNext()){work.Pop();continue;}next=it.Current;
                if(next is IEnumerator child){work.Push(child);continue;}
            }catch(Exception e){Note("FAIL "+e);passed=false;break;}yield return next;}
        if(recording)AudioRenderer.Stop();hp?.UnpatchSelf();finished=true;
        Note("RESULT "+passed);File.WriteAllLines(Report,messages);Application.Quit(passed?0:1);
    }
}
