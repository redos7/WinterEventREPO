using System;using System.Collections.Generic;using System.Linq;using System.Text.Json;using System.Threading;using System.Diagnostics;
using Photon.Realtime;using ExitGames.Client.Photon;
class NativeClient:IConnectionCallbacks,IMatchmakingCallbacks,IOnEventCallback,ILobbyCallbacks{
 public LoadBalancingClient C=new(ConnectionProtocol.Udp);public bool Joined,Rejected,Down,Old;public bool MotionAck,MotionLegacy,MotorFrame;public int MotorActor,MotorBytes;public ushort AppliedAck;public bool MotionCrouched;public JsonElement Snapshot;public string Error;public JsonElement VoiceGrant;public int MasterSwitch;public OperationResponse Response;string room;bool joinRequested,roomJoinSent;bool ViaLobby=>Environment.GetEnvironmentVariable("NATIVE_PROBE_ROOM_LIST")=="1";
 public NativeClient(int i,string room="RED Native Test",bool old=false){Old=old;this.room=Environment.GetEnvironmentVariable("NATIVE_PROBE_ROOM")??room;var basePort=int.Parse(Environment.GetEnvironmentVariable("NATIVE_PROBE_PORT")??"28000");var endpoint=Environment.GetEnvironmentVariable("NATIVE_PROBE_HOST")??"127.0.0.1";C.AddressRewriter=(address,server)=>endpoint+address.Substring(address.LastIndexOf(':'));C.AddCallbackTarget(this);C.OpResponseReceived+=r=>Response=r;C.NickName="native-test-"+i;C.AuthValues=new AuthenticationValues();C.ConnectUsingSettings(new AppSettings{AppIdRealtime="99515094-45b7-4c98-ab70-a448c548c83d",AppVersion="v0.5.4.net3.native1",UseNameServer=Environment.GetEnvironmentVariable("NATIVE_PROBE_NAME_SERVER")=="1",Server=endpoint,Port=Environment.GetEnvironmentVariable("NATIVE_PROBE_NAME_SERVER")=="1"?basePort:basePort+1,FixedRegion="europe",Protocol=ConnectionProtocol.Udp});}
 public void OnConnected(){}public void OnConnectedToMaster(){if(joinRequested||Rejected||Down)return;joinRequested=true;if(ViaLobby)C.OpJoinLobby(TypedLobby.Default);else JoinSelected();}
 public void JoinSelected(){if(roomJoinSent)return;roomJoinSent=true;C.OpJoinRoom(new EnterRoomParams{RoomName=room,PlayerProperties=new Hashtable{{(byte)255,C.NickName}}});}
 public void OnJoinedLobby(){}public void OnLeftLobby(){}public void OnLobbyStatisticsUpdate(List<TypedLobbyInfo> list){}public void OnRoomListUpdate(List<RoomInfo> list){if(ViaLobby&&list.Any(r=>r.Name==room&&r.IsOpen&&!r.RemovedFromList))JoinSelected();}
 public void OnDisconnected(DisconnectCause cause){Down=true;if(!Joined){Rejected=true;Error=cause+" response="+Response?.OperationCode+"/"+Response?.ReturnCode+" "+Response?.DebugMessage;Console.WriteLine("CONNECT-DENIED "+C.NickName+" "+Error);}}
 public void OnRegionListReceived(RegionHandler h){}public void OnCustomAuthenticationResponse(Dictionary<string,object>d){}public void OnCustomAuthenticationFailed(string e){Error=e;}
 public void OnCreatedRoom(){throw new Exception("CLIENT CREATED A ROOM");}public void OnCreateRoomFailed(short c,string m){Rejected=true;Error=m;}public void OnJoinRoomFailed(short c,string m){Rejected=true;Error=m;}public void OnJoinRandomFailed(short c,string m){Rejected=true;Error=m;}public void OnFriendListUpdate(List<FriendInfo> f){}public void OnLeftRoom(){}
 public void OnJoinedRoom(){Joined=true;Send(new{op="hello",protocol=1,map_sha256=(string)C.CurrentRoom.CustomProperties["native_map_sha256"],motion_ack=C.NickName.EndsWith("-1"),motor=Old?1:3,motion=3,patch=true});}
 public void Send(object payload)=>C.OpRaiseEvent(180,JsonSerializer.Serialize(payload),new RaiseEventOptions{Receivers=ReceiverGroup.All},SendOptions.SendReliable);
 public void OnEvent(EventData e){
 if((e.Code==190||e.Code==189)&&e.CustomData is byte[] data){var node=System.Text.Json.Nodes.JsonNode.Parse(data);
 if(e.Code==190)World=node;else if(node?["set"] is System.Text.Json.Nodes.JsonObject set)foreach(var kv in set)World[kv.Key]=kv.Value?.DeepClone();
 if(e.Code==189&&node?["players"] is System.Text.Json.Nodes.JsonArray changes){foreach(var delta in changes){var player=World["players"].AsArray().FirstOrDefault(p=>(int)p["actor"]==(int)delta["actor"]);if(player!=null)foreach(var kv in delta.AsObject())player[kv.Key]=kv.Value?.DeepClone();}}
 Snapshot=JsonDocument.Parse(World.ToJsonString()).RootElement.Clone();}
 if(e.Code==181&&e.CustomData is string err)Error=JsonDocument.Parse(err).RootElement.GetProperty("error").GetString();
 }
 public System.Text.Json.Nodes.JsonNode World;
}
