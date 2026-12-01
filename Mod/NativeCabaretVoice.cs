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
        string room;
        Recorder recorder;
        readonly Dictionary<Speaker,int> speakers=new Dictionary<Speaker,int>();
        static readonly AccessTools.FieldRef<DataDirector,bool> Muted=AccessTools.FieldRefAccess<DataDirector,bool>("toggleMute");
        static readonly AccessTools.FieldRef<SessionManager,string> Device=AccessTools.FieldRefAccess<SessionManager,string>("micDeviceCurrent");
        string selectedDevice;
        internal static NativeCabaretVoice Connect(GameObject owner,string host,int namePort,string room,string ticket)
        {
            var go=new GameObject("Native Cabaret voice");
            var voice=go.AddComponent<NativeCabaretVoice>();go.transform.SetParent(owner.transform,false);voice.room=room;
            voice.Client.AuthValues=new AuthenticationValues(ticket);
            voice.Client.AddressRewriter=(address,server)=>host+address.Substring(address.LastIndexOf(':'));
            voice.Client.LoadBalancingPeer.DisconnectTimeout=30000;
            var settings=PhotonNetwork.PhotonServerSettings.AppSettings.CopyTo(new AppSettings());
            settings.Server=host;settings.Port=namePort+1;settings.UseNameServer=false;settings.AppVersion=DataDirector.instance.PhotonVersionGet()+".native1";settings.Protocol=ExitGames.Client.Photon.ConnectionProtocol.Udp;settings.AuthMode=AuthModeOption.Auth;settings.EnableProtocolFallback=false;settings.ProxyServer=null;
            // The private null-graphics probe never opens a microphone.
            if(!Environment.GetCommandLineArgs().Contains("--red-native-view-probe")&&Microphone.devices.Length>0)
            {
                voice.recorder=go.AddComponent<Recorder>();voice.recorder.RecordWhenJoined=true;voice.recorder.VoiceDetection=true;voice.recorder.VoiceDetectionThreshold=.01f;voice.recorder.TransmitEnabled=false;voice.recorder.SourceType=Recorder.InputSourceType.Microphone;voice.recorder.StopRecordingWhenPaused=false;
                voice.PrimaryRecorder=voice.recorder;voice.AddRecorder(voice.recorder);
            }
            if(!voice.ConnectUsingSettings(settings))Debug.LogWarning("[Native Cabaret] Voice connection could not start");
            return voice;
        }
        protected override void OnVoiceStateChanged(ClientState from,ClientState to)
        {
            base.OnVoiceStateChanged(from,to);
            if(to==ClientState.ConnectedToMasterServer&&!string.IsNullOrEmpty(room))Client.OpJoinOrCreateRoom(new EnterRoomParams{RoomName=room,RoomOptions=new RoomOptions{IsVisible=false,MaxPlayers=30}});
            if(to==ClientState.Disconnected)Debug.LogWarning("[Native Cabaret] Voice disconnected; game connection is independent");
        }
        protected override Speaker InstantiateSpeakerForRemoteVoice(int playerId,byte voiceId,object data)
        {
            if(Client.CurrentRoom==null||!Client.CurrentRoom.Players.TryGetValue(playerId,out var player)||!(player.CustomProperties["native_game_actor"] is int actor)||!NativeCabaretClient.Client.CurrentRoom.Players.ContainsKey(actor))return null;
            var go=new GameObject("Native voice • "+actor);go.transform.SetParent(transform,false);
            var source=go.AddComponent<AudioSource>();source.spatialBlend=1;source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=1.5f;source.maxDistance=28;source.dopplerLevel=0;source.playOnAwake=false;
            var template=Resources.FindObjectsOfTypeAll<PlayerVoiceChat>().FirstOrDefault(v=>v&&v.mixerMicrophoneSound);
            if(template)source.outputAudioMixerGroup=template.mixerMicrophoneSound;
            if(data is Props metadata&&metadata["volume"] is int gain)source.volume=Mathf.Clamp01(gain*.01f);
            var speaker=go.AddComponent<Speaker>();speakers[speaker]=actor;
            speaker.OnRemoteVoiceRemoveAction+=s=>{speakers.Remove(s);if(s)Destroy(s.gameObject);};return speaker;
        }
        protected override void Update()
        {
            base.Update();
            foreach(var entry in speakers.ToArray())
            {
                if(!entry.Key){speakers.Remove(entry.Key);continue;}
                var view=NativeCabaretClient.FindGuest(entry.Value);var source=entry.Key.GetComponent<AudioSource>();
                source.mute=!view||!NativeCabaretClient.Viewing||!LevelGenerator.Instance||!LevelGenerator.Instance.Generated;
                if(view)entry.Key.transform.position=view.position+Vector3.up*1.2f;
            }
            if(!recorder)return;
            bool allow=NativeCabaretClient.Viewing&&LevelGenerator.Instance&&LevelGenerator.Instance.Generated&&DataDirector.instance&&!Muted(DataDirector.instance);
            if(DataDirector.instance&&DataDirector.instance.SettingValueFetch(DataDirector.Setting.PushToTalk)==1)allow&=SemiFunc.InputHold(InputKey.PushToTalk);
            recorder.TransmitEnabled=allow;
            if(SessionManager.instance)
            {
                string device=Device(SessionManager.instance);if(device!=selectedDevice){selectedDevice=device;recorder.MicrophoneDevice=string.IsNullOrEmpty(device)?DeviceInfo.Default:new DeviceInfo(device);}
            }
            if(DataDirector.instance){int gain=DataDirector.instance.SettingValueFetch(DataDirector.Setting.MicVolume);if(!(recorder.UserData is Props current)||!(current["volume"] is int old)||old!=gain)recorder.UserData=new Props{{"volume",Mathf.Clamp(gain,0,100)}};}
        }
        internal void Close(){StopFallbackSendAckThread();if(recorder){recorder.TransmitEnabled=false;recorder.RecordingEnabled=false;RemoveRecorder(recorder);recorder=null;}Client.Disconnect();Destroy(gameObject);}
    }
}
