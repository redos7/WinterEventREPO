using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;
using Props=ExitGames.Client.Photon.Hashtable;
namespace StarlightCabaret
{
    // Maintained Photon Voice audio transport. It is not a PUN game authority.
    internal sealed class NativeCabaretVoice:VoiceConnection
    {
        internal static NativeCabaretVoice Current;
        internal float LocalLevel=>recorder&&recorder.RecordingEnabled&&recorder.TransmitEnabled&&speechMeter!=null?Mathf.Clamp01(speechMeter.Level*(DataDirector.instance?DataDirector.instance.SettingValueFetch(DataDirector.Setting.MicVolume)*.01f:1)):0;
        NativeSpeechMeter speechMeter;
        LocalVoice meteredVoice;
        void PhotonVoiceCreated(PhotonVoiceCreatedParams parameters)
        {
            PhotonVoiceRemoved();
            var meter=new NativeSpeechMeter();
            if(parameters.Voice is LocalVoiceAudioFloat floats) floats.AddPostProcessor(meter);
            else if(parameters.Voice is LocalVoiceAudioShort shorts) shorts.AddPostProcessor(meter);
            else { meter.Dispose();return; }
            meteredVoice=parameters.Voice;speechMeter=meter;
            if(parameters.Voice.Info.Bitrate>=64000)MusicCodec(parameters.Voice);
        }
        /// The DJ's stream is coded as music. Photon makes every Opus encoder for VoIP, which high-passes everything
        /// under 60-100 Hz (the kick drum and the bass line) and leans the coding to speech. The encoder is replaced
        /// under its own lock (it encodes inside it), so between two frames; the stream's format does not change and
        /// every client, 2.17 too, decodes it as before.
        internal static bool MusicCodec(LocalVoice voice)
        {
            try
            {
                var encoder=AccessTools.Field(typeof(LocalVoice),"encoder")?.GetValue(voice);var field=encoder==null?null:AccessTools.Field(encoder.GetType(),"encoder");
                if(field==null||field.FieldType!=typeof(POpusCodec.OpusEncoder))return false;var info=voice.Info;
                lock(encoder)
                {
                    var old=(POpusCodec.OpusEncoder)field.GetValue(encoder);
                    // The wrapper hands its packet sink to the encoder once (its Output setter): the new one needs it too.
                    var fresh=new POpusCodec.OpusEncoder((POpusCodec.Enums.SamplingRate)info.SamplingRate,(POpusCodec.Enums.Channels)info.Channels,info.Bitrate,POpusCodec.Enums.OpusApplicationType.Audio,(POpusCodec.Enums.Delay)(info.FrameDurationUs*2/1000)){Output=old?.Output};
                    if(fresh.Output==null){fresh.Dispose();return false;}
                    field.SetValue(encoder,fresh);old.Dispose();
                }
                Debug.Log("[Native Cabaret] Music coding: Opus audio at "+info.Bitrate/1000+" kbit/s, "+info.Channels+" ch");return true;
            }
            catch(Exception e){Debug.LogWarning("[Native Cabaret] Music coding unavailable, VoIP kept: "+e.GetType().Name+" "+e.Message);return false;}
        }
        void PhotonVoiceRemoved()
        {
            if(speechMeter==null)return;
            if(meteredVoice is LocalVoiceAudioFloat floats) floats.RemoveProcessor(speechMeter);
            else if(meteredVoice is LocalVoiceAudioShort shorts) shorts.RemoveProcessor(speechMeter);
            speechMeter.Dispose();speechMeter=null;meteredVoice=null;
        }
        string room;
        Recorder recorder;
        readonly Dictionary<Speaker,int> speakers=new Dictionary<Speaker,int>();
        readonly Dictionary<int,float> walls=new Dictionary<int,float>();
        static readonly AccessTools.FieldRef<DataDirector,bool> Muted=AccessTools.FieldRefAccess<DataDirector,bool>("toggleMute");
        static readonly AccessTools.FieldRef<SessionManager,string> Device=AccessTools.FieldRefAccess<SessionManager,string>("micDeviceCurrent");
        string selectedDevice;float nextDeviceCheck;
        internal string CaptureStatus=>!Client.InRoom?"Voice connecting":!recorder?"Microphone unavailable":recorder.IsCurrentlyTransmitting?"Speaking":recorder.TransmitEnabled?"Microphone ready":"Microphone muted";
        internal static NativeCabaretVoice Connect(GameObject owner,string host,int namePort,string room,string ticket)
        {
            var go=new GameObject("Native Cabaret voice");
            var voice=go.AddComponent<NativeCabaretVoice>();go.transform.SetParent(owner.transform,false);voice.room=room;Current=voice;
            voice.Client.AuthValues=new AuthenticationValues(ticket);
            voice.Client.AddressRewriter=(address,server)=>host+address.Substring(address.LastIndexOf(':'));
            NativeCabaretClient.Patient(voice.Client.LoadBalancingPeer);
            var settings=PhotonNetwork.PhotonServerSettings.AppSettings.CopyTo(new AppSettings());
            settings.Server=host;settings.Port=namePort+1;settings.UseNameServer=false;settings.AppVersion=DataDirector.instance.PhotonVersionGet()+".native1";settings.Protocol=ExitGames.Client.Photon.ConnectionProtocol.Udp;settings.AuthMode=AuthModeOption.Auth;settings.EnableProtocolFallback=false;settings.ProxyServer=null;
            if(!voice.ConnectUsingSettings(settings))Debug.LogWarning("[Native Cabaret] Voice connection could not start");
            return voice;
        }
        protected override void OnVoiceStateChanged(ClientState from,ClientState to)
        {
            base.OnVoiceStateChanged(from,to);
            if(to==ClientState.ConnectedToMasterServer&&!string.IsNullOrEmpty(room))Client.OpJoinOrCreateRoom(new EnterRoomParams{RoomName=room,RoomOptions=new RoomOptions{IsVisible=false,MaxPlayers=60}});
            if(to==ClientState.Disconnected)Debug.LogWarning("[Native Cabaret] Voice disconnected; game connection is independent");
        }
        protected override Speaker InstantiateSpeakerForRemoteVoice(int playerId,byte voiceId,object data)
        {
            if(Client.CurrentRoom==null)return null;
            var go=new GameObject("Native voice • "+playerId);go.transform.SetParent(transform,false);
            var source=go.AddMapSound(MapBus.Voice);source.SetAudible(false);source.spatialBlend=1;source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=1.5f;source.maxDistance=28;source.dopplerLevel=0;source.playOnAwake=false;
            if(data is Props metadata&&metadata["volume"] is int gain)source.volume=Mathf.Clamp01(gain*.01f);
            var speaker=go.AddComponent<Speaker>();speakers[speaker]=playerId;
            speaker.OnRemoteVoiceRemoveAction+=s=>{speakers.Remove(s);walls.Remove(playerId);if(s)Destroy(s.gameObject);};return speaker;
        }
        protected override void Update()
        {
            base.Update();
            foreach(var entry in speakers.ToArray())
            {
                if(!entry.Key){speakers.Remove(entry.Key);continue;}
                int actor=0;if(Client.CurrentRoom!=null&&Client.CurrentRoom.Players.TryGetValue(entry.Value,out var peer)&&peer.CustomProperties["native_game_actor"] is int bound&&NativeCabaretClient.Client.CurrentRoom.Players.ContainsKey(bound))actor=bound;
                var view=NativeCabaretClient.FindGuest(actor);var source=entry.Key.GetComponent<AudioSource>();
                source.SetAudible(view&&NativeCabaretClient.Viewing&&LevelGenerator.Instance&&LevelGenerator.Instance.Generated);
                var pa=entry.Key.GetComponent<StagePA>();if(!pa){pa=entry.Key.gameObject.AddComponent<StagePA>();pa.Bind(actor,source);}
                var guest=view?view.GetComponent<NativeGuestView>():null;
                if(view)entry.Key.transform.position=guest&&guest.VisualScale<1?guest.Head:view.position+LibraryGravity.Frame(view.position)*Vector3.up*1.2f;
                // (2.35) The glass between us: the voice comes from where the guest is seen, through a filter.
                Vector3 heardAt=default;bool giant=false,through=view&&Places.VoiceThrough(entry.Key.transform.position,out heardAt,out giant);
                if(through)entry.Key.transform.position=heardAt;
                // The bar's wall: who stands on its other side is heard dull and low while its door is shut, and as ever through the open one. (Not who speaks by the hall's loudspeakers: those know the door.)
                float leaf=1;if(!through&&view&&!StageRoles.Amplified(actor)&&StagePA.Ears() is {} ears&&ears&&Bar.Between(ears.position-CabaretPlugin.Origin,view.position-CabaretPlugin.Origin,out float ajar,out _))leaf=ajar;
                if(!walls.TryGetValue(entry.Value,out float wall))wall=leaf;walls[entry.Value]=wall=Mathf.MoveTowards(wall,leaf,Time.unscaledDeltaTime*4);
                var muffle=entry.Key.GetComponent<AudioLowPassFilter>();
                if((through||wall<1)&&!muffle)muffle=entry.Key.gameObject.AddComponent<AudioLowPassFilter>();
                // (Once made it stays switched on and only its corner glides: switching a filter clicks. 800 Hz behind the shut door.)
                if(muffle){bool open=!through&&wall>=1;muffle.enabled=!open||muffle.enabled&&muffle.cutoffFrequency<21000;muffle.cutoffFrequency=through?giant?780:22000:800*Mathf.Pow(22000f/800,wall);}
                var thin=entry.Key.GetComponent<AudioHighPassFilter>();
                if(through&&!giant&&!thin)thin=entry.Key.gameObject.AddComponent<AudioHighPassFilter>();
                if(thin){thin.enabled=through&&!giant;thin.cutoffFrequency=1300;}
                pa.Trim=LocalGain(actor)*HostGain(actor)*HostHall.VoiceGain(actor)*(view?Places.FilmVoice(view.position):1)*Mathf.Lerp(.35f,1,wall);pa.Frame(actor);
                // The server sends a voice only to its zone. Somebody who becomes audible again after a silence (walked into
                // my room, or their room went on the stage screen) would otherwise be mute for up to 2.5 s: see Resync.
                bool audible=Audible(actor);if(audible&&(!heard.TryGetValue(entry.Value,out bool was)||!was))Resync(entry.Value);heard[entry.Value]=audible;
                if(guest){guest.MusicBeat=pa.Beat;guest.RemoteSpeech(entry.Key.CurrentAvgAmp*source.volume,source.mute||source.volume<=0);}
                // The DJ's music on the hall's speakers drives the hall's lights by its beat (HallMusic, 2.30; pa.Beat is there
                // only while the DJ's track plays). Speech, the host's included, does not move them.
                if(!source.mute&&StageRoles.Amplified(actor))HallMusic.Hear(pa.Beat,2);
            }
            Settle();
            if(!recorder&&Time.unscaledTime>=nextDeviceCheck){nextDeviceCheck=Time.unscaledTime+2;
                if(!Environment.GetCommandLineArgs().Contains("--red-native-view-probe")&&Microphone.devices.Length>0)MakeRecorder();}
            // The DJ's desk: at it, what goes out is the desk's mix (the decks and the microphone over them, DjMixer)
            // through this same recorder; away from it, the microphone as everybody's. The music pauses off the desk.
            bool atDesk=(string)StageRoles.Mine?["role"]?["kind"]=="dj"&&StageRoles.Amplified(CabaretNetwork.Actor);
            DjDeck.Tick(atDesk);
            var mixer=atDesk?DjMixer.Live:null;
            // (2.31) The karaoke's singer: the microphone through KaraokeMic (no gate, the pitch detector) for the song.
            bool singing=mixer==null&&Karaoke.SingingMe;KaraokeMic.Pump();
            // A DJ with no microphone can still play music: the recorder is made for the desk (and for a singer).
            if((mixer!=null||singing)&&!recorder){MakeRecorder();if(recorder)Source(true);}
            if(!recorder)return;
            // At the desk the DJ's own lights follow the decks' mix before the microphone (HallMusic).
            if(mixer!=null)HallMusic.Hear(mixer.Beat,3);
            bool allow=NativeCabaretClient.Viewing&&LevelGenerator.Instance&&LevelGenerator.Instance.Generated&&DataDirector.instance&&!Muted(DataDirector.instance);
            if(DataDirector.instance&&DataDirector.instance.SettingValueFetch(DataDirector.Setting.PushToTalk)==1)allow&=SemiFunc.InputHold(InputKey.PushToTalk);
            // Music is not the microphone: muting oneself or letting go of push-to-talk silences the desk's microphone,
            // not the track. With nothing playing and the microphone shut the desk sends nothing.
            if(mixer!=null){mixer.MicAllowed=allow;allow=NativeCabaretClient.Viewing&&mixer.Busy;}
            // A singer sings with both hands free: push-to-talk does not hold the song back (muting oneself still does).
            if(singing)allow=NativeCabaretClient.Viewing&&!(DataDirector.instance&&Muted(DataDirector.instance));
            Source(mixer!=null||singing);if(!recorder)return;
            recorder.TransmitEnabled=allow;
            // The DJ's microphone carries music. The speech gate would chop its quiet passages and tails and a
            // speech bitrate would smear it, so for that role the capture goes out as it is: no voice detection
            // (the only processing this recorder has: it is created without the stock noise suppression, echo
            // cancelling and gain control) and a music bitrate. Either change restarts the recording once.
            var profile=Profile((string)StageRoles.Mine?["role"]?["kind"]);
            if(recorder.VoiceDetection!=profile.gate)recorder.VoiceDetection=profile.gate;
            if(recorder.Bitrate!=profile.bitrate){recorder.Bitrate=profile.bitrate;Debug.Log("[Native Cabaret] Microphone profile: "+(profile.gate?"speech":"raw, no voice gate")+" at "+profile.bitrate/1000+" kbit/s");}
            if(SessionManager.instance)
            {
                string device=Device(SessionManager.instance);if(device!=selectedDevice){selectedDevice=device;recorder.MicrophoneDevice=string.IsNullOrEmpty(device)||!Microphone.devices.Contains(device)?DeviceInfo.Default:new DeviceInfo(device);}
            }
            // The desk sets its own levels (the microphone's among them): the listeners play its mix as it is sent.
            if(DataDirector.instance){int gain=mixer!=null?100:DataDirector.instance.SettingValueFetch(DataDirector.Setting.MicVolume);if(!(recorder.UserData is Props current)||!(current["volume"] is int old)||old!=gain)recorder.UserData=new Props{{"volume",Mathf.Clamp(gain,0,100)}};}
        }
        // «Тише для себя»: kept by name for the session, as the list's slider sets it (1 is as they are, 0 silent).
        static readonly Dictionary<string,float> localGain=new Dictionary<string,float>();
        internal static float LocalGain(int actor){string name=NativeCabaretClient.NameFor(actor)??"";return localGain.TryGetValue(name,out float gain)?gain:1;}
        internal static void SetLocalGain(int actor,float gain){localGain[NativeCabaretClient.NameFor(actor)??""]=Mathf.Clamp(gain,0,2);}
        /// «Тише для всех»: the host's setting for a player, from the server (0..1).
        internal static float HostGain(int actor)=>Mathf.Clamp01(((int?)StageRoles.Player(actor)?["gain"]??100)*.01f);
        /// How loud somebody is right now, as I hear them (my own microphone for myself): 0..1.
        /// While the whole estate bows its head for the great tree (GreatTree.Bow: the listener's own volume goes down) the guests' voices stay as they are.
        internal static void OverBow(bool on)
        {
            foreach(var voice in UnityEngine.Object.FindObjectsByType<Speaker>(UnityEngine.FindObjectsSortMode.None))if(voice&&voice.GetComponent<AudioSource>() is {} source&&source)source.ignoreListenerVolume=on;
        }
        internal float LevelOf(int actor)
        {
            if(actor==CabaretNetwork.Actor)return LocalLevel;
            foreach(var entry in speakers)
            {
                if(!entry.Key||Client.CurrentRoom==null||!Client.CurrentRoom.Players.TryGetValue(entry.Value,out var peer)||!(peer.CustomProperties["native_game_actor"] is int bound)||bound!=actor)continue;
                var source=entry.Key.GetComponent<AudioSource>();return source&&!source.mute?Mathf.Clamp01(entry.Key.CurrentAvgAmp):0;
            }
            return 0;
        }
        /// A track is on the air from the desk (2.18's question; the desk's mix may be the microphone alone).
        internal bool PlayingMusic=>recorder&&recorder.SourceType==Recorder.InputSourceType.Factory&&DjMixer.Live!=null&&DjMixer.Live.Playing;
        void MakeRecorder()
        {
            recorder=gameObject.AddComponent<Recorder>();recorder.RecordWhenJoined=true;recorder.VoiceDetection=true;recorder.VoiceDetectionThreshold=.005f;recorder.TransmitEnabled=false;recorder.SamplingRate=POpusCodec.Enums.SamplingRate.Sampling48000;recorder.SourceType=Recorder.InputSourceType.Microphone;recorder.MicrophoneType=Recorder.MicType.Unity;recorder.StopRecordingWhenPaused=false;
            PrimaryRecorder=recorder;if(!AddRecorder(recorder)){Debug.LogWarning("[Native Cabaret] Cannot initialize microphone recorder");Destroy(recorder);recorder=null;}else{recorder.RecordingEnabled=Client.InRoom;Debug.Log("[Native Cabaret] Microphone recorder initialized at48kHz");}
        }
        float mixSince;bool karaokeSource;
        /// The recorder's source: the desk's mix at the desk, else the microphone. A change restarts the recording once.
        void Source(bool mixing)
        {
            var mixer=DjMixer.Live;
            if(mixing)
            {
                bool karaoke=Karaoke.SingingMe&&!((string)StageRoles.Mine?["role"]?["kind"]=="dj"&&StageRoles.Amplified(CabaretNetwork.Actor));
                if(recorder.SourceType!=Recorder.InputSourceType.Factory||karaoke!=karaokeSource)
                {
                    mixer?.MicStop();KaraokeMic.Stop();karaokeSource=karaoke;
                    recorder.InputFactory=karaoke?(Func<IAudioDesc>)(()=>new KaraokeVoiceSource()):()=>new DjVoiceSource();recorder.SourceType=Recorder.InputSourceType.Factory;recorder.RecordingEnabled=Client.InRoom;mixSince=Time.unscaledTime;
                    Debug.Log(karaoke?"[Native Cabaret] Karaoke: the singer's microphone goes out (no gate)":"[Native Cabaret] DJ desk: the desk's mix goes out (decks and microphone)");
                }
                // The desk's (or the singer's) microphone opens once the recorder has let its own go.
                if(Time.unscaledTime-mixSince>.5f&&Microphone.devices.Length>0){if(karaoke)KaraokeMic.MicDevice(selectedDevice);else mixer?.MicDevice(selectedDevice);}
                return;
            }
            if(recorder.SourceType!=Recorder.InputSourceType.Factory)return;
            mixer?.MicStop();KaraokeMic.Stop();karaokeSource=false;
            if(Microphone.devices.Length>0){recorder.SourceType=Recorder.InputSourceType.Microphone;Debug.Log("[Native Cabaret] DJ desk: back to the microphone");return;}
            // No microphone to go back to: the recorder that was made for the desk goes with it.
            recorder.TransmitEnabled=false;recorder.RecordingEnabled=false;RemoveRecorder(recorder);if(PrimaryRecorder==recorder)PrimaryRecorder=null;Destroy(recorder);recorder=null;
        }
        readonly Dictionary<int,bool> heard=new Dictionary<int,bool>();
        /// Whether the server lets me hear this player now: the same zone (the estate, or the same quest room), or I am
        /// in the estate and their room is on the stage screen.
        internal static bool Audible(int actor)
        {
            if(actor<=0)return false;var mine=StageRoles.Mine;var theirs=NativeCabaretClient.World?["players"]?.FirstOrDefault(p=>(int)p["actor"]==actor);if(mine==null||theirs==null)return true;
            var here=mine["wing"];var there=theirs["wing"];bool inWing=here!=null&&here.Type==Newtonsoft.Json.Linq.JTokenType.Integer,theyInWing=there!=null&&there.Type==Newtonsoft.Json.Linq.JTokenType.Integer;
            if(inWing!=theyInWing)return !inWing&&StageRoles.OnAir(actor);
            return !inWing||(int)here==(int)there;
        }
        static readonly System.Reflection.FieldInfo RemoteVoices=AccessTools.Field(typeof(VoiceClient),"remoteVoices");
        static System.Reflection.FieldInfo voiceStarted;
        /// Whoever's connection was cut goes on numbering their frames while these are lost, and those numbers are one byte: after the
        /// cut half of all listeners took the new frames for old ones and heard nothing for up to two and a half seconds. A voice that
        /// has brought nothing for a second (a pause in speaking too) begins afresh with its next frame.
        readonly Dictionary<object,(byte at,float since)> resting=new Dictionary<object,(byte,float)>();float nextSettle;System.Reflection.FieldInfo voiceAt;
        void Settle()
        {
            float now=Time.unscaledTime;if(now<nextSettle)return;nextSettle=now+.25f;
            try
            {
                if(!(RemoteVoices?.GetValue(VoiceClient) is System.Collections.IDictionary all))return;
                if(resting.Count>400)resting.Clear();
                foreach(var player in all.Values)if(player is System.Collections.IDictionary voices)foreach(var voice in voices.Values)
                {
                    voiceAt=voiceAt??AccessTools.Field(voice.GetType(),"frameWritePos");voiceStarted=voiceStarted??AccessTools.Field(voice.GetType(),"started");
                    if(voiceAt==null||voiceStarted==null)return;byte at=(byte)voiceAt.GetValue(voice);
                    if(!resting.TryGetValue(voice,out var was)||was.at!=at)resting[voice]=(at,now);
                    else if(now-was.since>1){voiceStarted.SetValue(voice,false);resting[voice]=(at,float.PositiveInfinity);}
                }
            }
            catch(Exception){}
        }
        // The voice library keeps each remote voice's frames in a ring of 256 and takes a frame numbered far from the
        // last one it had for an old one. After a silence of unknown length that verdict is a coin toss, and the
        // voice may stay mute until its counter comes round. Told that the voice has not started, the library takes
        // the next frame as the first.
        void Resync(int voicePlayer)
        {
            try
            {
                if(!(RemoteVoices?.GetValue(VoiceClient) is System.Collections.IDictionary all)||!all.Contains(voicePlayer)||!(all[voicePlayer] is System.Collections.IDictionary voices))return;
                foreach(var voice in voices.Values){voiceStarted=voiceStarted??AccessTools.Field(voice.GetType(),"started");voiceStarted?.SetValue(voice,false);}
            }
            catch(Exception e){Debug.LogWarning("[Native Cabaret] Voice resync unavailable: "+e.GetType().Name);}
        }
        /// How the microphone is captured for a stage role: whether quiet input is gated out, and the Opus bitrate.
        internal static (bool gate,int bitrate) Profile(string role)=>role=="dj"?(false,128000):Karaoke.SingingMe?(false,64000):(true,30000);
        /// The microphone exists, and what it hears is being sent right now.
        internal bool HasMicrophone=>recorder;
        internal bool Live=>recorder&&recorder.RecordingEnabled&&recorder.TransmitEnabled;
        /// Frames are going out now (the DJ's HUD lamp).
        /// (The voice's own flag goes on and off between frames; the lamp holds it for 0.4 s.)
        internal bool Transmitting{get{if(Live&&recorder.IsCurrentlyTransmitting)transmittedAt=Time.unscaledTime;return Live&&Time.unscaledTime-transmittedAt<.4f;}}
        float transmittedAt=-10;
        internal void Close(){DjMixer.Live?.MicStop();PhotonVoiceRemoved();if(Current==this)Current=null;StopFallbackSendAckThread();if(recorder){recorder.TransmitEnabled=false;recorder.RecordingEnabled=false;RemoveRecorder(recorder);recorder=null;}Client.Disconnect();Destroy(gameObject);}
    }
}
