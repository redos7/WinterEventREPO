using System;
using HarmonyLib;
using UnityEngine;
namespace StarlightCabaret {
 // The rooms' acoustics (2.18). The game's mixer has one reverb that every sound routed through it passes (voices, the
 // hall's loudspeakers, footsteps, impacts, drinks, props); the game's ReverbDirector sets it from presets as the player
 // goes from room to room. The cabaret's room volumes carry no preset, so the director kept the stock small padded
 // room everywhere: the venue's footsteps had a small room, out on the snow too, and the voices and the PA none (they
 // bypassed the mixer). This picks the preset by where the listener is: a concert hall inside the conservatory, the
 // stock small room in the lobby and the quest wing (as before), a wooden taproom in the bar, open air outside (the PA's estate outs keep their own
 // muffled echo). One reverb for everything, already running: no extra cost.
 internal static class HallAcoustics {
  /// Off: the hall gets the small room like the rest (the probe measures the difference and the cost).
  internal static bool On=true;
  internal static ReverbPreset Hall,Air,Small,Mine,Taproom;
  static readonly Action<ReverbDirector> Apply=AccessTools.MethodDelegate<Action<ReverbDirector>>(AccessTools.Method(typeof(ReverbDirector),"NewPreset"));
  static ReverbPreset Make(string name,float room,float roomHF,float roomLF,float decay,float hfRatio,float reflections,float reflectDelay,float reverb,float reverbDelay,float hfReference,float lfReference){
   var p=ScriptableObject.CreateInstance<ReverbPreset>();p.name=name;p.hideFlags=HideFlags.HideAndDontSave;p.dryLevel=0;p.room=room;p.roomHF=roomHF;p.roomLF=roomLF;p.decayTime=decay;p.decayHFRatio=hfRatio;
   p.reflections=reflections;p.reflectDelay=reflectDelay;p.reverb=reverb;p.reverbDelay=reverbDelay;p.diffusion=100;p.density=100;p.hfReference=hfReference;p.lfReference=lfReference;return p;}
  // A glass conservatory of 15 x 15 x 7 m (about 1500 m3) with a wooden floor, velvet curtains, upholstered chairs
  // and a full house: a mid-frequency decay of about 1.4 s (a chamber hall's, long enough for music, short enough for
  // the voices the room also has to carry), the top a little shorter (the people and the velvet; glass keeps it from
  // going dull), the bass a little longer than the middle (warmth). Early reflections from the floor, the stage and the
  // glass in the first 10-35 ms, then a smooth tail. Measured in game (HallViewChecks): the mixer's reverb decays in
  // about three quarters of its decayTime, and at -1000 mB room the hall was too dry for music (C80 +11 dB, EDT 0.3 s).
  static void Make(){if(Hall)return;
   Hall=Make("Reverb - Starlight concert hall",-500,-250,-150,2.0f,.9f,-400,.013f,-100,.022f,5000,200);
   Mine=Make("Reverb - Starlight mine",-900,-500,-100,1.1f,.6f,-150,.009f,-350,.014f,4200,220);
   // The bar: 8 x 10 x 3.6 m (300 m3), wood, velvet and bottles: some .7 s, short first echoes, faint, so that a glass set down rings a little and a voice stays clear.
   Taproom=Make("Reverb - Starlight bar",-700,-450,-50,.95f,.6f,-400,.012f,-200,.016f,4500,220);
   Air=Make("Reverb - Starlight open air",-10000,-10000,0,.3f,.5f,-10000,0,-10000,0,5000,250);}
  /// Every frame (StageRoles). Only when the wanted room changes is the director told: it then glides there.
  internal static void Tick(){var director=ReverbDirector.instance;if(!director)return;Make();
   if(!Small)Small=director.currentPreset??ScriptableObject.CreateInstance<ReverbPreset>();
   var ears=StagePA.Ears();var p=ears?ears.position-CabaretPlugin.Origin:new Vector3(0,1.6f,0);
   var want=ears&&Prison.Contains(ears.position)?Mine:StagePA.Inside(p)>.5f?(On?Hall:Small):StagePA.InWing()||StagePA.InLobby(p)?Small:Bar.Hears(p,out _,out _)?Taproom:Air;
   if(director.currentPreset==want)return;director.currentPreset=want;director.lerpMult=1;Apply(director);}
 }
}
