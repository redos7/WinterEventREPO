using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using BepInEx.Configuration;
using ExitGames.Client.Photon;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Photon.Pun;
using Photon.Realtime;
using Platforms;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    // Native authority client for the managed Event Server; a visit hosted by a player still works without it.
    // The Rust backend, not this local viewing scene, owns every world decision.
    // Publish the predicted pose before the stock camera Update chain samples it.
    [DefaultExecutionOrder(-10000)]
    internal sealed partial class NativeCabaretClient : MonoBehaviour, IConnectionCallbacks, IMatchmakingCallbacks, IOnEventCallback, ILobbyCallbacks
    {
        internal static NativeCabaretClient Instance;
        ulong lastMotorTick;
        MoonDoorHistory doorHistory;
        float sprintPresentationUntil,inputYaw;
        internal static LoadBalancingClient Client => Instance?.client;
        internal static bool Active => Instance && Instance.active && Instance.client?.InRoom == true;
        internal static bool Viewing => Instance && Instance.viewing;
        internal static bool StockMovement => Instance && Instance.prediction.Stock2;
        internal static bool Grounded => !StockMovement || Instance.prediction.Grounded;
        /// The library, and not the other place that has its flag (WinterGlass.cs, StillWater.cs).
        internal static bool InLibrary => InDoorway && !(PlayerController.instance && PlayerController.instance.rb && Places.Elsewhere(PlayerController.instance.rb.position));
        internal static bool InDoorway => Active && (Instance.predictionSupported && Instance.prediction.Ready
            ? Instance.prediction.InLibrary : (bool?)Instance.PlayerFor(Client.LocalPlayer.ActorNumber)?["doorway"] == true);
        internal static bool LibraryAvailable => !Active ||
            Instance.PlayerFor(Client.LocalPlayer.ActorNumber)?["doorway"]?.Type == JTokenType.Boolean;
        internal static bool Enabled => Instance&&Instance.enabledSetting.Value;
        internal static bool ProtectSaves => Instance && Instance.protectSaves;
        // The fixed PhysX profile's rate; validated against the room before prediction starts.
        internal const int MotorProfile=3;
        internal const float PhysicsTickHz=50f;
        internal static float TickHz=PhysicsTickHz;
        internal const float ClockLimit=.25f;
        // Wrap integer milliseconds like Activities::clock, including on long-running servers.
        internal static int Timestamp => Active ? unchecked((int)(long)(Instance.serverTick * (1000.0 / TickHz)) +
            (int)(Mathf.Min(ClockLimit,Time.unscaledTime-Instance.received)*1000)) : 0;
        ConfigEntry<bool> enabledSetting;
        CabaretServerConfig.Server server;
        LoadBalancingClient client;
        ConnectionHandler keepAlive;
        AppSettings transportSettings;
        HandshakeRetry handshake;
        int normalResendTime, normalSendLimit;
        byte normalQuickResends;
        bool resumeJoin;
        NativeCabaretVoice voice;
        bool previousBackground,backgroundOwned;
        bool requested,active,viewing,returning,protectSaves;
        // (2.30) No room list: the server's rooms in its own order, the first open one with places is entered (PickRoom).
        readonly Dictionary<string,RoomInfo> rooms=new Dictionary<string,RoomInfo>();readonly List<string> roomOrder=new List<string>();
        readonly HashSet<string> refused=new HashSet<string>();bool picking,repick,joiningPhase;float listBy;
        (string head,string why)? failure;
        CabaretJoinButton checkingButton,lastButton;
        readonly List<Button> blockedButtons=new List<Button>();
        readonly List<MenuSelectableElement> blockedOptions=new List<MenuSelectableElement>();
        int generation;
        string oldSave,status="";
        /// (worked out on a worker while the menu is up; waited for only here, where the server is asked or answers)
        string mapHash=>MapHash.Result;
        JObject state;
        // Point at the same objects the view reads, including after a whole refresh or a late join.
        readonly Dictionary<int,JObject> playersByActor=new Dictionary<int,JObject>();
        JObject PlayerFor(int actor)=>playersByActor.TryGetValue(actor,out var player)?player:null;
        internal static JObject PlayerRow(int actor)=>Active?Instance.PlayerFor(actor):null;
        ulong epoch,serverTick,lastFullTick;
        // The tick the players' places in the state are of (a patch moves the room's tick on and carries no places).
        ulong motionTick;
        bool motionHasPitch;
        float received,nextInput,deadline;
        // A path that goes quiet for a few seconds (a home uplink, Wi-Fi, the relay) is not the end of the evening: the
        // player is told and waits, and everything held back arrives when it comes back. Only a long silence ends it.
        const float QuietNotice=2.5f,QuietGiveUp=45f;
        float quietSince=-1,nextQuietNote,nextViewNote;int quietSpells;
        uint inputSequence;
        int inputFrame=-1;
        float inputVertical;
        readonly List<JObject> frameActions=new List<JObject>();
        bool handEdge,actionAim;
        double inputCredit=2,creditAt;
        float actionYaw,actionPitch;
        bool predictionSupported,cameraPoseSupported,propsSupported,compactMotion,patched,crouchToggle,sprintToggle,predictionFrozen;
        // Input is unreliable: a press rides three consecutive packets and the
        // server acts on the flag's rising edge only.
        // A test stand has no focused window; with this switch the keys are read all the same.
        static readonly bool UnattendedInput=Environment.GetCommandLineArgs().Contains("--red-native-unattended-input");
        int jumpPackets,tumblePackets;
        readonly NativeMotionPrediction prediction=new NativeMotionPrediction();
        // The tumble (the stock game's Q): the server throws the body down and says where it lies and how it is
        // turned; here the game's own tumble is switched on at the key, so that the sound, the camera and the
        // body are the stock ones, and its body is carried to where the server has it.
        static readonly AccessTools.FieldRef<PlayerAvatar,PlayerTumble> Tumble=AccessTools.FieldRefAccess<PlayerAvatar,PlayerTumble>("tumble");
        static readonly AccessTools.FieldRef<PlayerController,bool> JumpImpulse=AccessTools.FieldRefAccess<PlayerController,bool>("JumpImpulse");
        bool ownTumbling,tumbleShown;float tumbleAsked=-10,landedAt=-10,jumpedAt=-10,slidAt=-10;Vector3 tumbleAt;Quaternion tumbleTurn=Quaternion.identity;
        /// Knocked down by a snowball (2.25, the puff that says so, on the immediate path): down at once, before the motor frame
        /// that carries the fall (its own logic takes over from there; within 1.2 s without it, up again).
        internal static void SnowFelled()
        {
            if(!Active||Instance.ownTumbling||Instance.tumbleShown)return;
            Instance.tumbleAsked=Time.unscaledTime+.6f;Instance.ShowTumble(true);
        }
        void ShowTumble(bool on)
        {
            if(tumbleShown==on||!PlayerAvatar.instance)return;var tumble=Tumble(PlayerAvatar.instance);if(!tumble)return;
            tumbleShown=on;
            if(on){tumbleAt=PlayerAvatar.instance.transform.position+Vector3.up*.3f;tumbleTurn=PlayerAvatar.instance.transform.rotation;}
            try{tumble.TumbleSet(on,true);}catch(Exception e){Debug.LogWarning("[Native Cabaret] Tumble presentation: "+e.GetType().Name+" "+e.Message);}
        }
        /// Knocked down by a firecracker's bang (2.25, the bang in the festive state that lists this client): down at once,
        /// not on the motor frame after it (that frame's own tumble takes over; within 1.2 s without it, up again).
        /// Same as the snowball knock-down's early fall on red/225-hit (SnowFelled) — one of the two may go at the merge.
        internal static void BangFelled()
        {
            if(!Active||Instance==null||Instance.ownTumbling||Instance.tumbleShown)return;
            Instance.tumbleAsked=Time.unscaledTime+.6f;Instance.ShowTumble(true);
        }
        void LateUpdate()
        {
            // PlayerCollision.Update applies the stock quarter-height crouch.
            // The native motor already put that pose into the shape below.
            var pc=PlayerController.instance;
            if(Viewing&&pc&&pc.rb==controlled&&pc.PlayerCollision&&pc.col&&pc.col.transform==pc.PlayerCollision.transform)
                pc.col.transform.localScale=Vector3.one;
            // By now the stock grabber and all Update handlers have sampled this frame.
            if(client!=null){
                if(Active)FlushFrame();
                while(client.LoadBalancingPeer.SendOutgoingCommands()){}
            }
            // After the game's own tumble has had its frame: its body is not left to this machine's physics.
            if(!tumbleShown||!PlayerAvatar.instance)return;var tumble=Tumble(PlayerAvatar.instance);var body=tumble?tumble.GetComponent<Rigidbody>():null;if(!body)return;
            body.isKinematic=true;float follow=1-Mathf.Exp(-20*Time.unscaledDeltaTime);
            var at=Vector3.Lerp(body.position,tumbleAt,(body.position-tumbleAt).sqrMagnitude>4?1:follow);var turn=Quaternion.Slerp(body.rotation,tumbleTurn,follow).normalized;
            body.position=at;body.rotation=turn;tumble.transform.SetPositionAndRotation(at,turn);
        }
        static readonly AccessTools.FieldRef<PlayerController,bool> CanSlideView=AccessTools.FieldRefAccess<PlayerController,bool>("CanSlide");
        static readonly AccessTools.FieldRef<PlayerAvatar,string> AvatarName=AccessTools.FieldRefAccess<PlayerAvatar,string>("playerName");
        static readonly AccessTools.FieldRef<PlayerAvatar,Vector3> AvatarVelocity=AccessTools.FieldRefAccess<PlayerAvatar,Vector3>("rbVelocity");
        static readonly AccessTools.FieldRef<PlayerAvatar,Vector3> AvatarRawVelocity=AccessTools.FieldRefAccess<PlayerAvatar,Vector3>("rbVelocityRaw");
        static readonly AccessTools.FieldRef<PlayerAvatar,bool> AvatarGrounded=AccessTools.FieldRefAccess<PlayerAvatar,bool>("isGrounded");
        Vector2 inputMove;bool inputCrouch,inputSprint;
        MoonDoorBody body;
        void ReleaseBody()
        {
            body?.Restore();
            body=null;
            controlled=null;
        }
        void OnDisable() => ReleaseBody();
        internal static string NameFor(int actor)=>Active?(string)Instance.PlayerFor(actor)?["name"]:null;
        internal static int CostumeFor(int actor)=>Active?Finery.Chosen(Instance.PlayerFor(actor)):0;
        Vector3 bodyOffset;
        Rigidbody controlled;
        readonly Dictionary<int,NativeGuestView> guests = new Dictionary<int,NativeGuestView>();
        internal static Dictionary<int,NativeGuestView> Guests => Active ? Instance.guests : null;
        readonly NativeAttention attention = new NativeAttention();

        internal static void Install(CabaretPlugin plugin)
        {
            Instance=plugin.gameObject.AddComponent<NativeCabaretClient>();
            // (2.29 rc) No server is built in: see CabaretServerConfig (cfg Host > sidecar > none).
            CabaretServerConfig.Bind(plugin.Config);Instance.enabledSetting=CabaretServerConfig.Enabled;
            RoomPasswords.Init(plugin.Config);PrivateFolder.TakeOverPhotos();
            // (2.25 reg) The foresight of other riders' bodies aboard the express (2.25 c) is off by default: in game it made the
            // own corrections worse near another rider (content225/motion.md, rides at 0 and 120 ms), not better.
            NativeMotionPrediction.ForeseeRiders=plugin.Config.Bind("Motion","Foresee riders aboard",false,"Experimental: predict bumping into other riders on the express. Off by default (measured worse).").Value;
            ExcursionTrain.CarryDrawnTrain=plugin.Config.Bind("Motion","Carry the drawn express on",true,"Draw the express where the world has it now (2.25). Off: the 2.24 easing, about 26 cm behind at full speed.").Value;
            new Harmony("winterevent.native.client").PatchAll(typeof(NativeGameHooks));
            _=MapHash;
        }
        internal static void AddButton(MenuPageMain menu)
        {
            if(!Instance)return;
            if(Instance.returning){Instance.returning=false;Instance.protectSaves=false;}
            if(!Instance.enabledSetting.Value)return;
            var button = CabaretJoinButton.Create(menu);
            button.Bind(() => Instance.Begin(button));
        }
        // (2.34.19) The map's hash (unzipping and hashing 32 MB, a second on a slow machine) is worked out on a worker
        // thread once the plugin loads, not in the frame of the click on «Join».
        static System.Threading.Tasks.Task<string> mapHashTask;
        static System.Threading.Tasks.Task<string> MapHash=>mapHashTask??=System.Threading.Tasks.Task.Run(GetNativeMapHash);
        /// From the click until the guest has stood in the finished hall for a moment (or the join is over some other way).
        internal static bool Joining
        {
            get
            {
                var c=Instance;if(!c||!c.requested||c.returning)return false;
                if(c.viewing&&LevelGenerator.Instance&&LevelGenerator.Instance.Generated&&!HallStaging.Loading&&CabaretLevel.Selected&&CabaretPlugin.Active&&CabaretPlugin.Active.BuildBegun&&CabaretPlugin.Active.HallReady){if(c.arrivedAt<0)c.arrivedAt=Time.unscaledTime;return Time.unscaledTime-c.arrivedAt<6;}
                c.arrivedAt=-1;return true;
            }
        }
        float arrivedAt=-1;
        /// (2.34.40) The hall's background work is started a kind a frame: starting it all was 0.3 s of the click's own frame.
        IEnumerator PrepareHall(int token)
        {
            HallWork.Quiet(true);
            foreach(var start in new Action[]{StaticGltf.PrefetchHall,DrinkModels.PrepareAhead,Grounds.PrepareAhead,WorkerTexture.PrepareHall,SnowPrints.PrepareAhead,HallPixels.PrepareAhead,HallPictures.PrepareAhead,Places.PrepareAhead,EventFoley.PrefetchAudio})
            {
                if(token!=generation||!requested||returning)yield break;
                using(LoadTrace.Mark("click prepare"))start();
                yield return null;
            }
        }
        internal static void HashAhead(){_=MapHash;}
        static string GetNativeMapHash()
        {
            using var sha=SHA256.Create();
            using var map=Packed.Open("StarlightCabaret.glb");
            string hash=BitConverter.ToString(sha.ComputeHash(map)).Replace("-","").ToLowerInvariant();
            // These visual revisions export the same collision meshes, sockets and interactions.
            const string visualMapHash="e6fd02b2c2c9ca350955b13bcf80f1928cf2e258749b85727bd29d45e17ab3a0";
            const string charredFirewoodMapHash="a87d5f342ce1f264cc8f6d322b90e3de7390227fe7dd287c4ea8ffdfe198fb37";
            const string valleyRoofMapHash="d4960526928cd3b7bf1a4a98c248c8b0206c5668fb5018a492652629dbb78d29";
            const string noelExpressMapHash="6f617f64189009392e545ba0c7a6a14aa6bfa1c0853f96fbf28928d2f7594329";
            const string serverMapHash="2e0ff1548ec50fe5c9f37847436ee185481b8458abecb6069d05b29e9154f487";
            return hash == visualMapHash || hash == charredFirewoodMapHash || hash == valleyRoofMapHash || hash == noelExpressMapHash ? serverMapHash : hash;
        }
        /// Photon gives a silent path up by itself in two ways, and the second one was forgotten: after DisconnectTimeout, and after
        /// so many resends of one command (15, at most 0.8 s apart). Ten seconds without network ended the evening, whatever the
        /// timeout said. Now the server decides (30 s for a player, a minute and more for a game that loads) and QuietGiveUp here.
        internal static void Patient(LoadBalancingPeer peer){peer.DisconnectTimeout=60000;peer.SentCountAllowance=100;}
        void Begin(CabaretJoinButton button)=>BeginJoin(button,false);
        /// again: the join window's Retry (the button is still under the closing pop-up, so it is not asked whether it is interactable).
        void BeginJoin(CabaretJoinButton button,bool again)
        {
            if (requested || !button || (!again && !button.Control.IsInteractable()) || !SemiFunc.IsMainMenu() || !enabledSetting.Value) return;
            lastButton=button;failure=null;
            var chosen=CabaretServerConfig.Resolve(out var problem);
            if(chosen==null){CabaretServerConfig.Explain(problem);return;}
            server=chosen;client=null;
            var menu=Object.FindFirstObjectByType<MenuPageMain>();if(menu){foreach(var b in menu.GetComponentsInChildren<Button>(false))if(b.interactable){blockedButtons.Add(b);b.interactable=false;}foreach(var e in menu.GetComponentsInChildren<MenuSelectableElement>(false))if(e.interactable){blockedOptions.Add(e);e.interactable=false;}}
            button.PlayChime();
            checkingButton = button;
            checkingButton.SetChecking(true);
            playersByActor.Clear();
            generation++;ResetFrame();inputCredit=2;creditAt=Time.unscaledTimeAsDouble;picking=repick=joiningPhase=false;rooms.Clear();roomOrder.Clear();refused.Clear();requested=true;hitsKnown=false;hitsSeen=0;returning=false;active=false;viewing=false;state=null;epoch=serverTick=lastFullTick=0;inputSequence=0;sprintPresentationUntil=0;prediction.Reset();predictionSupported=false;predictionFrozen=false;crouchToggle=sprintToggle=false;deadline=Time.unscaledTime+20;
            LoadTrace.Begin("join");LoadGc.Begin();
            // (2.34.19) The models the hall reads start parsing on worker threads now, while the connection is made.
            StartCoroutine(PrepareHall(generation));
            _=MapHash;
            previousBackground=Application.runInBackground;backgroundOwned=true;Application.runInBackground=true;
            var platform=PlatformManager.instance;
            string nickname=platform&&platform.IsInitialised()?platform.GetUsername():Environment.MachineName;
            string host=server.Host;
            var app=PhotonNetwork.PhotonServerSettings.AppSettings.CopyTo(new AppSettings());
            app.Server=host;app.Port=server.Port;app.UseNameServer=true;app.FixedRegion="europe";app.Protocol=ConnectionProtocol.Udp;app.AuthMode=AuthModeOption.Auth;app.EnableProtocolFallback=false;app.ProxyServer=null;
            app.AppVersion=DataDirector.instance.PhotonVersionGet()+".native1";
            status=L.T("Подключение к серверу…");
            BeginTransport(app,nickname);
        }
        void BeginTransport(AppSettings settings,string nickname)
        {
            ComebackReset();
            handshake=new HandshakeRetry();
            resumeJoin=false;
            transportSettings=settings;
            OpenTransport(nickname);
        }
        void OpenTransport(string nickname,int masterPort=0)
        {
            client=Dial(this,out keepAlive,nickname,masterPort);
            if(client==null)Fail("Could not start native connection");
        }

        // Both the initial join and automatic recovery use the same server
        // settings. Each connection gets a new invitation and fresh login.
        EveningClient Dial(object target,out ConnectionHandler keep,string nickname,int masterPort=0)
        {
            var settings=transportSettings.CopyTo(new AppSettings());
            string host=settings.Server;
            if(masterPort!=0)
            {
                settings.UseNameServer=false;
                settings.Port=masterPort;
            }
            var made=new EveningClient();
            made.AddCallbackTarget(target);
            var peer=made.LoadBalancingPeer;
            Patient(peer);
            if(ReferenceEquals(target,this))
            {
                normalResendTime=peer.InitialResendTimeMax;
                normalQuickResends=peer.QuickResendAttempts;
                normalSendLimit=peer.SentCountAllowance;
                peer.InitialResendTimeMax=handshake.ProbeInterval(normalResendTime,Time.realtimeSinceStartupAsDouble);
                peer.QuickResendAttempts=4;
            }
            made.NickName=nickname;
            made.AuthValues=new AuthenticationValues();
            made.AddressRewriter=(address,kind)=>kind==ServerConnection.NameServer?address:host+address.Substring(address.LastIndexOf(':'));
            keep=gameObject.AddComponent<ConnectionHandler>();
            keep.Client=made;keep.KeepAliveInBackground=60000;keep.StartFallbackSendAckThread();
            if(made.ConnectUsingSettings(settings))
            {
                peer.SendOutgoingCommands();
                return made;
            }
            keep.StopFallbackSendAckThread();
            Object.Destroy(keep);keep=null;
            return null;
        }
        void StopKeepAlive()
        {
            if(!keepAlive)return;
            keepAlive.StopFallbackSendAckThread();
            // A timer callback already in progress may still read Client.
            // Leave it pointing at the retiring socket until the handler dies.
            Object.Destroy(keepAlive);
            keepAlive=null;
        }
        // Outside Photon callbacks. A room entry is still provisional until
        // the first authoritative snapshot containing this player arrives.
        void RetryStalledHandshake()
        {
            if(!requested || active || returning || viewing || client==null || handshake==null ||
               PasswordPending || Time.unscaledTime>=deadline)return;
            // Photon returns to the Master after a refusal. Let it deliver that
            // result instead of automatically submitting a rejected password.
            bool returningToMaster=joiningPhase && !resumeJoin && client.Server==ServerConnection.MasterServer;
            var stage=client.State switch
            {
                ClientState.ConnectingToNameServer or ClientState.ConnectedToNameServer => HandshakeRetry.Stage.Name,
                ClientState.ConnectingToMasterServer when !returningToMaster => HandshakeRetry.Stage.Master,
                ClientState.ConnectingToGameServer or ClientState.ConnectedToGameServer when joinRoom!=null => HandshakeRetry.Stage.Game,
                ClientState.Authenticating when client.Server==ServerConnection.GameServer => HandshakeRetry.Stage.GameAuthentication,
                ClientState.Authenticating when !returningToMaster && client.Server==ServerConnection.MasterServer => HandshakeRetry.Stage.MasterAuthentication,
                ClientState.Authenticating when !returningToMaster => HandshakeRetry.Stage.Authentication,
                ClientState.JoiningLobby => HandshakeRetry.Stage.Lobby,
                ClientState.Joining when joinRoom!=null && client.Server==ServerConnection.MasterServer => HandshakeRetry.Stage.RoomRequest,
                ClientState.Joining when joinRoom!=null => HandshakeRetry.Stage.Join,
                ClientState.Joined when joinRoom!=null => HandshakeRetry.Stage.FirstSnapshot,
                _ => HandshakeRetry.Stage.None
            };
            var peer=client.LoadBalancingPeer;
            double now=Time.realtimeSinceStartupAsDouble;
            bool retry=handshake.Due(stage,now,peer.BytesIn,peer.LastRoundTripTime);
            peer.InitialResendTimeMax=handshake.ProbeInterval(normalResendTime,now);
            if(!retry)return;
            // A fresh Master invitation requires a new proof. Preserve the room
            // and its original deadline. Stop any stale lobby selection.
            resumeJoin=joinRoom!=null;
            picking=repick=joiningPhase=false;
            ++joinAttempt;
            var old=client;
            var nickname=old.NickName;
            int masterPort=handshake.NextMasterPort(stage,transportSettings.Server,old.MasterServerAddress,old.IsUsingNameServer);
            client=null;
            StopKeepAlive();
            ClearJoinProperties(old);
            if(old is EveningClient retired)retired.Letting=true;
            old.RemoveCallbackTarget(this);
            old.Disconnect();
            old.LoadBalancingPeer.StopThread();
            OpenTransport(nickname,masterPort);
        }
        void Update()
        {
            // Only what has come: what goes, goes at the end of the frame (LateUpdate).
            if(client!=null)using(LoadTrace.Mark("client dispatch")){
                // (2.34.41) While the level is being loaded what has come is taken in a few packets a frame, in the same order:
                // the first snapshots together were 0.3 s of one frame. In play all of it at once, as ever.
                bool loading=!viewing||HallStaging.Loading||!LevelGenerator.Instance||!LevelGenerator.Instance.Generated;double from=loading?LoadTrace.NowMs:0;
                while(client!=null&&client.LoadBalancingPeer.DispatchIncomingCommands())if(loading&&LoadTrace.NowMs-from>20)break;
            }
            RetryStalledHandshake();
            if(client!=null)PlayerList.Tick(client.LoadBalancingPeer.RoundTripTime);
            using(LoadTrace.Mark("client join window"))JoinWindow();
            // (Lost between the door and the first picture: nothing to come back to yet.)
            if(requested&&!active&&!returning&&Evening?.Lost is StatusCode ended){Fail(PlayerList.KickMessage(true)??"Native transport disconnected: "+ended);return;}
            if(requested&&!active&&!PasswordPending&&Time.unscaledTime>deadline){Fail(CabaretServerConfig.NoAnswer(server),L.T("Сервер не отвечает"));return;}
            if(!Active)return;
            float quiet=Time.unscaledTime-received;
            if(ComebackTick()||client==null)return;
            if(quiet>QuietNotice)
            {
                if(quietSince<0){quietSince=received;quietSpells++;Debug.LogWarning("[Native Cabaret] the world has gone quiet ("+quiet.ToString("F1")+" s); waiting, not leaving");}
                if(Time.unscaledTime>=nextQuietNote){nextQuietNote=Time.unscaledTime+1;try{SemiFunc.UIFocusText(L.T("Связь прервалась. Возвращаемся… (")+Mathf.FloorToInt(quiet)+L.T(" с)"),Color.white,new Color(1f,.72f,.3f),1.2f);}catch(Exception){}}
            }
            else if(quietSince>=0){Debug.Log("[Native Cabaret] the world is back after "+(received-quietSince).ToString("F1")+" s quiet (spell "+quietSpells+")");quietSince=-1;}
            if(!viewing||!LevelGenerator.Instance||!LevelGenerator.Instance.Generated||!PlayerController.instance||!PlayerController.instance.rb)return;
            if(WardrobeProfile.Renewed&&!Joining&&WardrobeProfile.TookNew())NoticeCards.Show(NoticeIcon.Title,L.T("Для вас создан новый профиль гостя"),L.T("Прежний на этом компьютере не открылся"),seconds:9);
            var pc=PlayerController.instance;
            if(controlled!=pc.rb||body?.Collider!=pc.col)
            {
                ReleaseBody();
                controlled=pc.rb;
                bodyOffset=pc.col?pc.col.bounds.center-pc.rb.position:Vector3.up*.4f;
                controlled.isKinematic=true;
                controlled.interpolation=RigidbodyInterpolation.None;
                body=new MoonDoorBody(pc.col);
            }
            bool accepting=((Application.isFocused&&WorldKeys.Locked)||UnattendedInput)&&!WorldKeys.Typing;
            StageRoles.Keys(accepting);Karaoke.Keys(accepting);
            if(PartyGame.Blocked){accepting=false;jumpPackets=0;tumblePackets=0;}
            bool flying=StageRoles.Flying;
            float vertical=flying&&accepting?Mathf.Clamp((Input.GetKey(KeyCode.Space)?1:0)-(Input.GetKey(KeyCode.LeftControl)?1:0)+Pad.Climb,-1,1):0;
            bool jumped=!flying&&accepting&&(!DjDeck.KeysActive||Pad.On)&&SemiFunc.InputDown(InputKey.Jump);// (At the DJ desk the space bar is play/pause, not a jump.) (A jump goes out in the frame it is pressed, not at the next tick: the server leaves the ground that much sooner after the picture does.)
            if(jumped){jumpPackets=3;nextInput=0;}
            if(prediction.Stock2&&!flying&&accepting&&SemiFunc.InputDown(InputKey.Tumble))
            {
                tumblePackets=3;
                // Down at once, as in the stock game; the server's word follows within a moment (and if it
                // says no, the body is stood up again below).
                if(!ownTumbling&&!tumbleShown&&!predictionFrozen&&prediction.TumbleLock<=0){tumbleAsked=Time.unscaledTime;ShowTumble(true);}
            }
            if(InputManager.instance&&InputManager.instance.InputToggleGet(InputKey.Crouch))
            {if(accepting&&SemiFunc.InputDown(InputKey.Crouch)){crouchToggle=!crouchToggle;if(crouchToggle)sprintToggle=false;}inputCrouch=crouchToggle;}
            else inputCrouch=accepting&&SemiFunc.InputHold(InputKey.Crouch);
            if(flying)inputCrouch=false;
            // (2.34.34) Sprint as the stock controller has it (PlayerController.Update): one press starts it where the player's
            // setting for the device in use says so (a pad's default), it takes the crouch off and a crouch takes it off, and on
            // a pad the stick let go ends it. The button still down after the press that ended it goes on sprinting, as there.
            Vector2 stick=SemiFunc.InputMovement();
            if(InputManager.instance&&InputManager.instance.InputToggleGet(InputKey.Sprint))
            {
                if(accepting&&!flying&&!ownTumbling&&SemiFunc.InputDown(InputKey.Sprint)){sprintToggle=!sprintToggle;if(sprintToggle){crouchToggle=false;if(InputManager.instance.InputToggleGet(InputKey.Crouch))inputCrouch=false;}}
                if(sprintToggle&&Pad.On&&stick.sqrMagnitude<.0001f)sprintToggle=false;
            }
            else sprintToggle=false;
            inputSprint=!flying&&accepting&&(sprintToggle||SemiFunc.InputHold(InputKey.Sprint));
            // The stick's tilt as there (FixedUpdate): the way it points, at a tenth to the whole of the pace; a sprint is whole.
            float tilt=stick.sqrMagnitude<=0?0:Pad.On&&!(inputSprint&&!inputCrouch)?Mathf.Lerp(pc.analogMovementMinSpeed,1,Mathf.Clamp01(stick.magnitude)):1;
            Vector2 movement=accepting?stick.normalized*tilt:Vector2.zero;
            pc.InputDirectionRaw=new Vector3(movement.x,0,movement.y).normalized;
            pc.InputAnalogAmount=accepting&&tilt>0?tilt:1f;
            // Match stock aim: rendered camera includes bob/noise and must not steer the motor.
            float yaw=pc.cameraGameObject?pc.cameraGameObject.transform.localRotation.eulerAngles.y:pc.transform.eulerAngles.y;inputYaw=yaw;
            Vector3 move=Quaternion.Euler(0,yaw,0)*new Vector3(movement.x,0,movement.y);inputMove=new Vector2(move.x,move.z);
            // One sequence per predicted render sample; packets may skip sequences.
            // Publishing the same sequence across several frames makes an ACK
            // retire future input that the server has never received.
            ++inputSequence;
            // A world that runs the client's own ticks one a step (Server/src/commands.rs) gets them numbered.
            prediction.Ticked=predictionSupported&&prediction.Stock2&&Implements("tick_input");
            prediction.Decks=prediction.Ticked&&Implements("deck");prediction.Low=prediction.Ticked&&Implements("crawl");
            prediction.Light=prediction.Ticked&&Passives.Mine>=Passives.Lights;
            prediction.CrawlHop=prediction.Low&&PlayerFor(client.LocalPlayer.ActorNumber)?["crawl_impulse"]!=null;
            if(predictionSupported&&!predictionFrozen&&!PartyGame.Blocked)prediction.Advance(inputSequence,inputMove,Time.unscaledDeltaTime,jumped,inputCrouch,inputSprint,flying,vertical,movement,yaw);
            else if(predictionSupported)prediction.Pace(inputMove,Time.unscaledDeltaTime,jumped,inputCrouch,inputSprint,flying,vertical,movement,yaw);
            if(prediction.Stock2)
            {
                // What the stock controller does at these moments, at the moment the prediction has them.
                // (An acknowledgement from a moment earlier can put the prediction back before a jump or a slide it has
                // already shown; it takes it again, and the sound is not played twice.)
                if(prediction.Landed>0){prediction.Landed=0;if(Time.unscaledTime-landedAt>1){landedAt=Time.unscaledTime;try{if(CameraJump.instance)CameraJump.instance.Land();PlayerAvatar.instance?.Land();}catch(Exception){}}}
                if(prediction.SlideBegan){prediction.SlideBegan=false;if(Time.unscaledTime-slidAt>.7f){slidAt=Time.unscaledTime;try{PlayerAvatar.instance?.Slide();}catch(Exception){}}}
                // The server has the last word on the tumble: up when it says up, and when it never said down.
                if(ownTumbling)ShowTumble(true);else if(tumbleShown&&Time.unscaledTime-tumbleAsked>.6f)ShowTumble(false);
            }
            inputVertical=vertical;inputFrame=Time.frameCount;
            NativeExpressionSync.Tick();
            SayColours();
            ApplyViews();
            // JumpImpulse reads isCrawling. Publish the current posture first, so
            // a hop under cover never plays the standing jump through a table.
            if(prediction.Stock2&&prediction.Jumped)
            {
                prediction.Jumped=false;
                if(Time.unscaledTime-jumpedAt>.28f)
                {
                    jumpedAt=Time.unscaledTime;
                    var avatar=PlayerAvatar.instance;
                    if(CameraJump.instance)CameraJump.instance.Jump();
                    if(avatar&&avatar.playerAvatarVisuals)
                    {
                        avatar.Jump(false);
                        if(prediction.Crawling)avatar.playerAvatarVisuals.HeadTiltImpulse(-180f);
                    }
                    if(!prediction.Crawling)crouchToggle=false;
                }
            }
        }
        /// Nothing at all has come over this connection for two and a half seconds, not even an acknowledgement: the path is dead (a
        /// slow world still answers). An adapter without Luxon patch 0003 takes no movement ever again once 256 in a row were lost, five
        /// seconds of them: there they go twice a second meanwhile. (A voice goes in another mode, which has no such window.)
        bool Hushed=>!windowMoves&&client.LoadBalancingPeer.ConnectionTime-client.LoadBalancingPeer.TimestampOfLastSocketReceive>2500;
        bool windowMoves;
        float nextHushed;
        void FlushFrame()
        {
            if(inputFrame!=Time.frameCount){ResetFrame();return;}
            double now=Time.unscaledTimeAsDouble;
            inputCredit=Math.Min(2,inputCredit+Math.Max(0,now-creditAt)*TickHz);creditAt=now;
            bool due=Time.unscaledTime>=nextInput;
            // (By the tick, a tick goes as soon as it has begun: the world waits for it, not for the next packet.)
            var ticks=prediction.Commands;bool newTick=prediction.Ticked&&ticks.Count>0&&ticks[ticks.Count-1].Index!=sentCommand;
            bool hushed=Hushed;if(hushed&&Time.unscaledTime<nextHushed)due=newTick=false;
            if(due||handEdge||newTick)
            {
                if(hushed)nextHushed=Time.unscaledTime+.5f;
                // Permit one immediate edge, but never build a burst after a slow frame or send
                // at render frequency when the player alternates grab and release rapidly.
                if(inputCredit<1-1e-6){inputFrame=-1;return;}
                inputCredit=Math.Max(0,inputCredit-1);
                nextInput=due?Mathf.Max(nextInput+1f/TickHz,Time.unscaledTime):Time.unscaledTime+1f/TickHz;
                var command=new JObject{{"seq",inputSequence},{"direction",new JArray(inputMove.x,inputMove.y)},{"yaw",actionAim?actionYaw:handEdge?InputYaw:inputYaw},{"jump",jumpPackets>0}};
                if(predictionSupported){command["crouch"]=inputCrouch;command["sprint"]=inputSprint;}
                if(prediction.Ticked&&prediction.Unacknowledged(out uint firstTick,tickRuns,SendWindow()))
                {
                    var runs=new JArray();foreach(var run in tickRuns)runs.Add(new JArray(run[0],run[1],run[2],run[3],run[4],run[5]));
                    command["cmds"]=new JObject{{"first",firstTick},{"runs",runs}};sentCommand=ticks[ticks.Count-1].Index;sentRing[sentAt++%sentRing.Length]=sentCommand;
                }
                if(prediction.Decks)command["deck"]=true;if(prediction.Low)command["crawl"]=true;if(prediction.Light)command["light"]=true;
                if(prediction.Stock2){command["tumble"]=tumblePackets>0;if(tumblePackets>0)tumblePackets--;}
                if(StageRoles.Supported){command["vertical"]=inputVertical;command["fov"]=Camera.main?Mathf.Clamp(Camera.main.fieldOfView,30,140):75;}
                command["pitch"]=actionAim?actionPitch:InputPitch;
                if(propsSupported&&NativeProps.Aim(inputSequence,out var pull,out var turn)){command["pull"]=new JArray(pull.x,pull.y,pull.z);command["turn"]=new JArray(turn.x,turn.y,turn.z,turn.w);}
                // On a grab, drop or throw, order this input before the action even on a legacy server.
                Transmit(new JObject{{"op","input"},{"input",command}},handEdge);
                if(jumpPackets>0)jumpPackets--;
            }
            foreach(var action in frameActions)Transmit(action,true);
            ResetFrame();
        }
        uint sentCommand;readonly List<float[]> tickRuns=new List<float[]>(8);
        // The newest tick of each of the last four packets: every tick rides at least four packets (a lost one is in the
        // next three), however many ticks a slow frame makes; ten at least, the world's 48 at most.
        readonly uint[] sentRing=new uint[4];int sentAt;
        int SendWindow(){var ticks=prediction.Commands;if(ticks.Count==0)return NativeMotionPrediction.MostSent;uint oldest=sentRing[sentAt%sentRing.Length];long span=(long)ticks[ticks.Count-1].Index-oldest;return (int)Math.Max(NativeMotionPrediction.MostSent,Math.Min(48,span));}
        void ResetFrame(){inputFrame=-1;handEdge=actionAim=false;frameActions.Clear();}
        void ApplyViews()
        {
            if(!(state?["players"] is JArray players))return;
            var live=new HashSet<int>();int drawn=0,others=0;prediction.Riders.Clear();
            foreach(JObject player in players)
            {
                int actor=(int)(player["actor"]??0);if(actor==0)continue;if(actor!=client.LocalPlayer.ActorNumber)others++;
                // One player's bad record must not leave everybody after it undrawn.
                try{
                var pos=V(player["position"]);var velocity=V(player["velocity"]);
                float elapsed=Mathf.Clamp(Time.unscaledTime-received,0,.12f);pos+=velocity*elapsed;
                // Both views use the same interpolated carriage. Extrapolating the rider in
                // world space and then easing again makes them slide off the bench on bends.
                bool riding=(bool?)player["riding"]==true;
                Vector3 riderCenter=default;
                bool anchored=riding&&CabaretPlugin.Active&&CabaretPlugin.Active.NativeRiderCenter(actor,out riderCenter);
                // The local player among the others, for a live picture that should have them in it (OwnBody.cs).
                if(actor==client.LocalPlayer.ActorNumber&&OwnBody.For(player) is {} self){Draw(self,actor,player,pos,velocity,riding,anchored,riderCenter);self.Talk(NativeVoicePresentation.LocalLevel);}
                if(actor==client.LocalPlayer.ActorNumber)
                {
                    var pc=PlayerController.instance;bool seated=player["seat"].Type!=JTokenType.Null||riding;bool crouched=seated||(predictionSupported?prediction.Crouched:(bool?)player["crouched"]==true);
                    if(predictionSupported&&prediction.Ready&&!ownTumbling){pos=prediction.VisualPosition;velocity=prediction.Velocity;}
                    var axes=!ownTumbling&&!seated&&InDoorway&&!StageRoles.Flying?LibraryGravity.Frame(pos):Quaternion.identity;
                    if(predictionSupported&&prediction.Ready&&!ownTumbling)pos+=axes*(Vector3.up*prediction.WireLift);
                    if(ownTumbling)tumbleAt=pos;
                    if(anchored){pos=riderCenter;velocity=Vector3.zero;}
                    Vector3 target=ownTumbling?pos+Vector3.down*.30f:pos-axes*(bodyOffset-Vector3.up*(crouched&&!seated?.35f:0));
                    // (2.30) In a chair, on a bench or a log the eye comes down with the body the others see (NativeGuestView.Seat).
                    if(seated&&!riding&&!ownTumbling&&player["seat"].Type==JTokenType.Integer)target+=Vector3.down*NativeGuestView.OwnSeatedDrop;
                    var current=pc.rb.position;var final=predictionSupported?target:Vector3.Lerp(current,target,1-Mathf.Exp(-22*Time.unscaledDeltaTime));
                    var facing=axes*Quaternion.Euler(0,inputYaw,0);pc.rb.rotation=facing;pc.transform.rotation=facing;
                    pc.rb.position=final;pc.transform.position=final;pc.Velocity=pc.transform.InverseTransformDirection(velocity);pc.VelocityRelative=pc.Velocity;pc.moving=pc.Velocity.x*pc.Velocity.x+pc.Velocity.z*pc.Velocity.z>.02f;
                    // Fallen, the stock controller counts as crouched and crawling: that is what brings the camera down to
                    // the floor with the body (its crouch camera and its crawl camera read these two).
                    bool crawling=predictionSupported&&(prediction.Crawling||Prison.Ducks)&&crouched&&!seated;pc.Crouching=crouched||tumbleShown;pc.Crawling=tumbleShown||crawling;pc.sprinting=prediction.Stock2?prediction.Sprinting&&!predictionFrozen:inputSprint&&!crouched&&!predictionFrozen;pc.Sliding=prediction.Sliding&&!predictionFrozen;
                    // The controller's own jump is the prediction's here (see Update): its own never fires.
                    if(prediction.Stock2)JumpImpulse(pc)=true;
                    // Stock camera bob/zoom consume controller state, not motor velocity.
                    pc.SprintSpeedLerp=pc.sprinting?(prediction.StockMotor?prediction.SprintProgress:Mathf.Min(1,pc.SprintSpeedLerp+10*Time.unscaledDeltaTime)):0;
                    if(pc.sprinting&&pc.moving)sprintPresentationUntil=Time.unscaledTime+.5f;
                    CanSlideView(pc)=!crouched&&!predictionFrozen&&Time.unscaledTime<sprintPresentationUntil;
                    float scale=ownTumbling||seated||StageRoles.Flying?1:MoonDoor.ScaleAt(final);
                    body?.Fit(scale,crouched,crouched&&!seated&&prediction.Low);
                    PlayerAvatar.instance?.UpdateState(crouched,pc.sprinting,crawling,pc.Sliding,pc.moving);
                    if(PlayerAvatar.instance)
                    {
                        var avatar=PlayerAvatar.instance;AvatarName(avatar)=(string)player["name"]??client.LocalPlayer.NickName;
                        // PlayerAvatarVisuals reads local-space velocity for lean and leg twist,
                        // world vertical speed for falling, and the avatar's own facing for yaw.
                        // The native kinematic rigidbody cannot supply these via FixedUpdate.
                        AvatarVelocity(avatar)=pc.VelocityRelative;
                        AvatarRawVelocity(avatar)=Quaternion.Inverse(axes)*velocity;
                        AvatarGrounded(avatar)=seated||!predictionSupported||prediction.Grounded;
                        avatar.transform.SetPositionAndRotation(final,facing);
                        var rb=avatar.GetComponent<Rigidbody>();
                        if(rb){rb.isKinematic=true;rb.interpolation=RigidbodyInterpolation.None;rb.position=final;rb.rotation=facing;}
                    }
                }
                else
                {
                    live.Add(actor);
                    if(!guests.TryGetValue(actor,out var guest)||!guest||!guest.Valid)
                    {
                        if(guest)Object.Destroy(guest.gameObject);
                        guests.Remove(actor);
                        var template=NativeGuestView.Template();if(!template)continue;
                        guest=NativeGuestView.Create(template);guests[actor]=guest;
                    }
                    Draw(guest,actor,player,pos,velocity,riding,anchored,riderCenter);
                    // (2.25 c) Somebody else's body as the own foresight meets it (NativeMotionPrediction.RiderContact).
                    if(NativeMotionPrediction.ForeseeRiders&&predictionSupported&&prediction.Decks&&(bool?)player["tumbling"]!=true&&(bool?)player["role"]?["flying"]!=true&&(bool?)player["role"]?["hidden"]!=true)
                    {
                        bool held=player["seat"].Type!=JTokenType.Null||(bool?)player["riding"]==true||PartyGame.Held(actor);
                        bool low=(bool?)player["low"]==true&&(bool?)player["crouched"]==true&&!riding&&player["seat"].Type==JTokenType.Null;
                        var middle=V(player["position"])-LibraryGravity.Frame(V(player["position"]))*Vector3.up*(low?NativeMotionPrediction.LowLift:0);
                        int deck=ExcursionTrain.ToDeck(middle,V(player["velocity"]),out var inDeck,out var overDeck);
                        if(deck>=0||prediction.RidersOnGround)prediction.Riders.Add(new NativeMotionPrediction.Rider{Id=actor,Deck=deck,At=inDeck,Pace=held?Vector3.zero:overDeck,Tick=motionTick,Fixed=held,Crouched=(bool?)player["crouched"]==true,Low=low,InLibrary=(bool?)player["doorway"]==true});
                    }
                    if(guest.gameObject.activeSelf)drawn++;
                }
                }
                catch(Exception e){if(viewFailures.Add(actor))Debug.LogWarning("[Native Cabaret] player "+actor+" could not be drawn: "+e);}
            }
            Impacts();
            if(Time.unscaledTime>=nextViewNote){nextViewNote=Time.unscaledTime+30;Debug.Log("[Native Cabaret] view: "+others+" others in the room, "+drawn+" drawn, quiet spells "+quietSpells+", last word "+((Time.unscaledTime-received)*1000).ToString("F0")+" ms ago"+(PlayerAvatar.instance&&PlayerAvatar.instance.playerAvatarVisuals?"":", no local avatar to copy"));}
            foreach(int id in guests.Keys.Where(id=>!live.Contains(id)).ToArray()){if(guests[id])Object.Destroy(guests[id].gameObject);guests.Remove(id);}
            int me=client.LocalPlayer.ActorNumber;
            attention.Begin(me,PlayerAvatar.instance);
            foreach(var pair in guests)attention.Include(pair.Key,pair.Value);
            attention.LookLocal(me,PlayerAvatar.instance);
        }
        /// One player as the world tells them: where and how they stand, what they wear and do.
        void Draw(NativeGuestView guest,int actor,JObject player,Vector3 pos,Vector3 velocity,bool riding,bool anchored,Vector3 riderCenter)
        {
            bool fallen=(bool?)player["tumbling"]==true;
            if(!fallen&&riding&&Prison.Rests(actor,out var rest)){fallen=true;guest.Turned(rest,null,false);}
            else if(fallen)guest.Turned(player["spin"] as JArray,player["whirl"] as JArray,state["tumble_hits"]!=null);
            // (2.25) Crouched, the world's middle is 0.50 over the feet, not the standing 0.85 the body offset is: drawn
            // 0.35 m higher (they were drawn sunk into the ground), and crawling where they have no room to stand.
            bool seated=player["seat"].Type!=JTokenType.Null||riding;
            bool guestCrouched=(bool?)player["crouched"]==true&&!seated&&!fallen;var guestLift=Vector3.up*(guestCrouched?.35f:0);
            Vector3 Sole(Vector3 centre) => centre-LibraryGravity.Frame(centre)*(bodyOffset-guestLift);
            if(player["crawling"] is JValue crawling)guest.Crawl(guestCrouched&&(bool)crawling);
            else guest.Crawl(guestCrouched,Sole(V(player["position"])));
            if(anchored){pos=riderCenter;velocity=Vector3.zero;}
            guest.Look(actor,player,attention,serverTick);
            guest.Set(fallen?pos:Sole(pos),(float)player["yaw"],velocity,(string)player["name"],guestCrouched||seated,fallen,seated,anchored);
            {var plugin=CabaretPlugin.Active;int seatIndex=player["seat"].Type==JTokenType.Integer?(int)player["seat"]:-1;
             if(!riding&&!fallen&&seatIndex>=0&&plugin&&plugin.SeatPose(seatIndex,out var sitAt,out var sitFacing,out float sitSurface))guest.Seat(true,SeatPlace.Forward(guest.Preset,seatIndex,sitAt,sitFacing),sitFacing,sitSurface);else guest.Seat(false);}
            // On foot (not seated, riding, flying or fallen): drawn where the world has them by now (NativeGuestView.Afoot).
            guest.Afoot(!fallen&&!seated&&(bool?)player["role"]?["flying"]!=true,Sole(V(player["position"])),velocity,motionTick);
            guest.Costume(Finery.Shown(player));guest.Colours((string)player["colors"]);
            guest.Expression(player["expressions"] as JArray);
            guest.transform.localScale=Vector3.one*(riding?Prison.Curled(actor):1);
            guest.gameObject.SetActive((bool?)player["role"]?["hidden"]!=true);
        }
        readonly HashSet<int> viewFailures=new HashSet<int>();
        // A tumbling body that ran into somebody and knocked them down (the server's tumble_hits): the stock impact,
        // played once each where it happened (PlayerTumble.TumbleImpactRPC): its particles and its sound, the camera
        // knocked and shaken by how near it is, and both of them still for 0.15 s.
        uint hitsSeen;bool hitsKnown;int impactsShown;
        void Impacts()
        {
            if(!(state?["tumble_hits"] is JArray hits))return;
            uint newest=hitsSeen;
            foreach(var hit in hits)
            {
                uint serial=(uint?)hit["serial"]??0;if(serial>newest)newest=serial;
                // (Not those that were over before this player came in.)
                if(!hitsKnown||serial<=hitsSeen||!(hit["at"] is JArray a)||a.Count!=3)continue;
                int by=(int?)hit["by"]??0,who=(int?)hit["hit"]??0;
                try
                {
                    var at=V(a);impactsShown++;
                    var own=PlayerAvatar.instance?Tumble(PlayerAvatar.instance):null;
                    if(own&&own.impactParticle){var puff=Object.Instantiate(own.impactParticle.gameObject,at,Quaternion.identity);puff.SetActive(true);foreach(var ps in puff.GetComponentsInChildren<ParticleSystem>(true))ps.Play(true);Object.Destroy(puff,4);}
                    if(own&&own.impactSound!=null)own.impactSound.Play(at);
                    if(GameDirector.instance){GameDirector.instance.CameraImpact.ShakeDistance(5,5,15,at,.1f);GameDirector.instance.CameraShake.ShakeDistance(3,5,15,at,.5f);}
                    foreach(int one in new[]{by,who}){if(one==client.LocalPlayer.ActorNumber){if(PlayerAvatar.instance&&PlayerAvatar.instance.playerHealth)PlayerAvatar.instance.playerHealth.HurtFreezeOverride(.15f);}else if(guests.TryGetValue(one,out var g)&&g)g.Freeze(.15f);}
                }
                catch(Exception e){Debug.LogWarning("[Native Cabaret] tumble impact: "+e.GetType().Name+" "+e.Message);}
            }
            hitsSeen=newest;hitsKnown=true;
        }
        static Vector3 V(JToken a)=>new Vector3((float)a[0],(float)a[1],(float)a[2]);
        internal static Transform FindGuest(int actor)=>Active&&Instance.guests.TryGetValue(actor,out var guest)&&guest&&guest.Valid?guest.transform:null;
        internal static void ResetRolePrediction(){Instance?.prediction.Reset();}
        /// Where this player looks as the inputs say it (the yaw and pitch the server aims a throw by) and how fast the
        /// prediction has this player going: what PropThrow needs to send the thing in the hand off as the server will.
        internal static float InputYaw {
            get {var pc=PlayerController.instance;return pc?(pc.cameraGameObject?pc.cameraGameObject.transform.localRotation.eulerAngles.y:pc.transform.eulerAngles.y):Instance?Instance.inputYaw:0;}
        }
        internal static float InputPitch
        {
            get
            {
                var cam=Camera.main;
                if(!cam)return 0;
                var pc=PlayerController.instance;
                var axes=InDoorway&&pc&&pc.rb?LibraryGravity.Frame(pc.rb.position):Quaternion.identity;
                return Mathf.Clamp(Mathf.DeltaAngle(0,(Quaternion.Inverse(axes)*cam.transform.rotation).eulerAngles.x),-90,90);
            }
        }
        internal static Vector3 OwnVelocity=>Instance&&Instance.predictionSupported?Instance.prediction.Velocity:Vector3.zero;
        internal static JObject World=>Active?Instance.state:null;
        internal static void RoleAction(string action){if(StageRoles.Supported)Instance.Send(new JObject{{"op","action"},{"value",new JObject{{"action",action}}}});}
        /// The DJ desk's «now playing» for the hall (2.19 servers; DjDeck asks only a server that shows it).
        internal static void DjTrack(string title,int decks,int fader){if(StageRoles.Supported)Instance.Send(new JObject{{"op","action"},{"value",new JObject{{"action","dj_track"},{"title",title},{"decks",decks},{"fader",fader}}}});}
        // The quest evening (see QuestRooms): static room descriptions arrive once as a room property.
        JObject questDefs;string questSource;uint ownWarp;bool ownWarpKnown;
        internal static JObject QuestDefs{get{var self=Instance;if(!Active)return null;var source=self.client.CurrentRoom.CustomProperties["native_quest"] as string;if(source!=self.questSource||L.Code!=self.questLang){self.questSource=source;self.questLang=L.Code;try{self.questDefs=string.IsNullOrEmpty(source)?null:L.Quest(JObject.Parse(source));}catch(Exception){self.questDefs=null;}}return self.questDefs;}}
        string questLang;
        // The server's last refusal (event 181), for an interface that has to say why nothing happened.
        internal static string LastError;internal static float LastErrorAt=-100;
        internal static JObject Quest=>Active?Instance.state?["quest"] as JObject:null;
        internal static void QuestAction(JObject value){if(Active&&QuestDefs!=null)Instance.Send(new JObject{{"op","action"},{"value",value}});}
        /// (2.30) An action any player sends whatever the world's quest (the own ping, PlayerList).
        internal static void AnyAction(JObject value){if(Active)Instance.Send(new JObject{{"op","action"},{"value",value}});}
        internal static void PropAction(JObject value)
        {
            if(!Active||!Instance.propsSupported)return;
            string action=(string)value["action"];
            if(action=="prop_grab"||action=="prop_release"||action=="prop_throw"||action=="snow_make"||
                (action=="festive_use"&&(string)value["mode"]=="take"))Instance.handEdge=true;
            Instance.frameActions.Add(new JObject{{"op","action"},{"value",value}});
        }
        internal static JObject ThrowCommand(float strength,int prop,float yaw,float pitch,ulong tick,bool bound)
        {
            var action=new JObject{{"action","prop_throw"},{"strength",Math.Round(strength,3)}};
            if(bound)action["aim"]=new JObject{{"prop",prop},{"tick",tick},{"yaw",yaw},{"pitch",pitch}};
            return action;
        }
        internal static void ThrowProp(float strength,int prop,float yaw,float pitch)
        {
            if(!Active||!Instance.propsSupported)return;
            Instance.actionAim=true;Instance.actionYaw=yaw;Instance.actionPitch=pitch;
            PropAction(ThrowCommand(strength,prop,yaw,pitch,Math.Max(Instance.serverTick,Instance.lastMotorTick),Implements("throw_aim")));
        }
        // The reliable input may wait for a send credit. Keep the view used
        // to pick the hider, even if the seeker turns away before that send.
        internal static void CatchGuest(int target,Vector3 aim)
        {
            if(!Active||QuestDefs==null)return;
            Instance.handEdge=Instance.actionAim=true;
            Instance.actionYaw=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;
            Instance.actionPitch=-Mathf.Asin(Mathf.Clamp(aim.y,-1,1))*Mathf.Rad2Deg;
            QuestAction(new JObject{{"action","quest"},{"command",new JObject{{"do","party_catch"},{"target",target}}}});
        }
        // The room can run longer than the signed millisecond timestamp; retain the server's tick width.
        // The station and HUD use the same fractional tick, including when
        // the owner's motor sample arrives ahead of the room motion stream.
        QuestSweepClock sweepClock;
        void ObserveSweep(ulong tick)=>sweepClock.Observe(tick,Time.unscaledTimeAsDouble,TickHz,ClockLimit,
            client?.LoadBalancingPeer?.RoundTripTime??0);
        internal static ulong LatestQuestTick=>Active?Math.Max(Instance.serverTick,Instance.lastMotorTick):0;
        internal static double QuestClock=>Active?Instance.sweepClock.Read(Time.unscaledTimeAsDouble,TickHz,ClockLimit):0d;
        internal static ulong FestiveTick=>Active?Instance.serverTick+(ulong)(Mathf.Clamp(Time.unscaledTime-Instance.received,0,.25f)*TickHz):0;
        /// Every sparkler burning out of a bag, short (FestiveSparks.cs).
        internal static ulong Epoch=>Active?Instance.epoch:0;
        internal static JArray Sparks=>Active?Instance.state?["sparks"] as JArray:null;
        internal static JArray Cups=>Active?Instance.state?["cups"] as JArray:null;
        internal static JObject Festive=>Active?Instance.state?["festive"] as JObject:null;
        internal static JArray FestivePlayers=>Active?Instance.state?["players"] as JArray:null;
        internal static void FestiveAction(string action,int kind,string mode=null)
        {
            if(!Active||!Implements("festive"))return;
            var value=new JObject{{"action",action},{"kind",kind}};
            if(mode!=null)value["mode"]=mode;
            Instance.Send(new JObject{{"op","action"},{"value",value}});
        }
        internal static JArray Drinks=>Active?Instance.state?["drinks"] as JArray:null;
        // What this server says it does (a 2.16 client on an older server must not slide on ice the server does not have).
        // The avatar's colours (2.18): the others draw this player in the colours chosen in the game (MetaManager's, one a
        // colour part). Said whenever the server's word on this player differs from them: on coming in (to any room, again
        // after a reconnect), when they change, and again if the server did not take them (a refused or lost action is
        // tried again five seconds on). A server that does not take colours is not told.
        float nextColours;string coloursLogged;
        void SayColours()
        {
            if(Time.unscaledTime<nextColours)return;nextColours=Time.unscaledTime+2;
            if(!Implements("colors"))return;
            var code=NativeGuestView.ColourCode();if(code==null)return;
            var own=PlayerFor(CabaretNetwork.Actor);
            if(own==null||(string)own["colors"]==code)return;
            nextColours=Time.unscaledTime+5;Send(new JObject{{"op","action"},{"value",new JObject{{"action","colors"},{"colors",code}}}});
            if(code!=coloursLogged){coloursLogged=code;Debug.Log("[Native Cabaret] own colours said: "+code);}
        }
        internal static bool Implements(string what){if(!Active)return false;var self=Instance;if(!ReferenceEquals(self.implementedFrom,self.state?["implemented"])){self.implementedFrom=self.state?["implemented"];self.implemented.Clear();if(self.implementedFrom is JArray list)foreach(var item in list)self.implemented.Add((string)item);}return self.implemented.Contains(what);}
        JToken implementedFrom;readonly HashSet<string> implemented=new HashSet<string>();
        internal static void Buy(int kind){if(Drinks?.Count>=36)Instance.Send(new JObject{{"op","action"},{"value",new JObject{{"action","drink_buy"},{"kind",kind}}}});}
        // What one has to spend at the stall (the server counts: three to begin with, more for finds and rooms).
        internal static int Tokens=>Active?(int?)Instance.PlayerFor(Client.LocalPlayer.ActorNumber)?["tokens"]??0:0;
        internal static void Gulp(int drink){if(Drinks?.Count>=30)Instance.Send(new JObject{{"op","action"},{"value",new JObject{{"action","drink_sip"},{"drink",drink},{"gulp",true}}}});}
        internal static void Drink(string action,int drink){if(Drinks?.Count>=30)Instance.Send(new JObject{{"op","action"},{"value",new JObject{{"action",action},{"drink",drink}}}});}
        internal static void Costume(int preset){if(Active)Instance.Send(new JObject{{"op","action"},{"value",new JObject{{"action","costume"},{"preset",preset}}}});}
        internal static bool SupportsExpressions=>Active&&Instance.PlayerFor(Client.LocalPlayer.ActorNumber)?["expressions"] is JArray;
        internal static void Expressions(byte[] weights){if(SupportsExpressions)Instance.Send(new JObject{{"op","action"},{"value",new JObject{{"action","expression"},{"weights",new JArray(weights.Select(x=>(int)x))}}}});}
        void Send(JObject payload)
        {
            if(client?.InRoom!=true)return;
            if((string)payload["op"]=="action")
            {
                // Legacy cup splashes use the most recent input to aim. Other actions
                // keep their original order with any grab or release already queued.
                if((string)payload["value"]?["action"]=="drink_splash")handEdge=true;
                if(handEdge||frameActions.Count!=0){frameActions.Add(payload);return;}
            }
            Transmit(payload,true);
        }
        // Photo chunks share the adapter's 10 actions/s, burst 40 budget
        // with expressions and interactions. Back off before the burst runs out.
        double actionDebt,lastActionTime;
        double RemainingDebt(double now)=>Math.Max(0,actionDebt-(now-lastActionTime)*10);
        internal static bool CanSendPhoto=>Active && Instance.RemainingDebt(Time.realtimeSinceStartupAsDouble)<26;
        // Accepted and rejected actions share one bounded history. Ignore replies that
        // arrive after their slot has been reused, including across a reconnect.
        readonly (uint id,double sent)[] recentActions=new (uint,double)[128];
        uint nextReceipt;
        bool direct;
        bool wardrobeAttempted;
        internal static bool UsesWardrobeProfiles => Active && Instance.wardrobeAttempted;
        double nextSlowActionLog;
        void Confirm(JObject reply)
        {
            if(!direct||reply["receipt"]==null)return;
            uint id=(uint)reply["receipt"];
            int slot=(int)(id%recentActions.Length);
            if(id==0||recentActions[slot].id!=id)return;
            double now=Time.realtimeSinceStartupAsDouble,elapsed=now-recentActions[slot].sent;
            recentActions[slot]=default;
            if(elapsed<.25||now<nextSlowActionLog)return;
            nextSlowActionLog=now+10;
            Debug.LogWarning($"[Native Cabaret] Action round trip {elapsed*1000:F0} ms");
        }
        void Transmit(JObject payload,bool reliable)
        {
            if(client?.InRoom!=true)return;
            uint receipt=0;
            if((string)payload["op"]=="action"){
                double now=Time.realtimeSinceStartupAsDouble;
                actionDebt=Math.Min(40,RemainingDebt(now)+1);
                lastActionTime=now;
                if(direct)
                {
                    unchecked{if(++nextReceipt==0)nextReceipt++;}
                    payload["receipt"]=receipt=nextReceipt;
                }
            }
            string text=payload.ToString(Newtonsoft.Json.Formatting.None);
            // Preserve the adapter's 4096-byte command budget for large photo chunks.
            if(receipt!=0&&System.Text.Encoding.UTF8.GetByteCount(text)>4096)
            {
                payload.Remove("receipt");receipt=0;
                text=payload.ToString(Newtonsoft.Json.Formatting.None);
            }
            if(client.OpRaiseEvent(180,text,new RaiseEventOptions{Receivers=ReceiverGroup.All},reliable?SendOptions.SendReliable:SendOptions.SendUnreliable)&&receipt!=0)
                recentActions[receipt%recentActions.Length]=(receipt,lastActionTime);
        }
        internal static bool Change(Props values,Props expected)
        {
            if(!Active)return false;
            if(values.Count==1)
            {
                foreach(var pair in values)
                {
                    if(pair.Key is string key&&key.StartsWith("StarlightCabaret.seat.")&&pair.Value is int owner&&int.TryParse(key.Substring("StarlightCabaret.seat.".Length),out int seat))
                    {
                        if(owner==CabaretNetwork.Actor){Instance.Send(new JObject{{"op","action"},{"value",new JObject{{"action","sit"},{"seat",seat-1}}}});return true;}
                        if(owner==0){Instance.Send(new JObject{{"op","action"},{"value",new JObject{{"action","stand"}}}});return true;}
                    }
                }
            }
            // A native room never writes PUN properties. Send only one primary
            // intent; derived timers/first-arrival values are set by Rust.
            if(expected!=null)foreach(var pair in expected)if(pair.Key is string key&&values.ContainsKey(key))
            {
                if(key.StartsWith("StarlightCabaret.loop.seat")&&int.TryParse(key.Substring("StarlightCabaret.loop.seat".Length),out int berth))
                {
                    if(values[key] is int who&&(who==0||who==CabaretNetwork.Actor)){Instance.Send(new JObject{{"op","action"},{"value",who==0?new JObject{{"action","disembark"}}:new JObject{{"action","board"},{"berth",berth}}}});return true;}
                    return false;
                }
                Instance.SendProperty(key,pair.Value,values[key]);return true;
            }
            if(values.Count==1)foreach(var pair in values)if(pair.Key is string key&&key=="StarlightCabaret.loop.direction"){Instance.SendProperty(key,null,pair.Value);return true;}
            Instance.status=L.T("Сервер не знает такого действия");return false;
        }
        void SendProperty(string key,object expected,object value)=>Send(new JObject{{"op","action"},{"value",new JObject{{"action","property"},{"key",key},{"expected",expected==null?JValue.CreateNull():JToken.FromObject(expected)},{"value",JToken.FromObject(value)}}}});
        // (2.35) A light of one's own on the tree below (StarThreads.cs), in the message the adapter relays for every toy of the estate.
        internal static void TakeHourGear(){if(Active)Instance.SendProperty("StarlightCabaret.hour.gear",0,1);}
        internal static void AskProperty(string key,int value){if(Active)Instance.SendProperty(key,0,value);}
        internal static void SendWater(string what){if(Active)Instance.SendProperty("StarlightCabaret.water."+what,0,1);}
        internal static void SendGlass(string what,int value=1){if(Active)Instance.SendProperty("StarlightCabaret.glass."+what,0,value);}
        internal static void TouchTree(){if(Active)Instance.SendProperty("StarlightCabaret.moon.touch",0,1);}
        void ApplyProperties(JObject set,JObject changed=null)
        {
            var props=client.CurrentRoom.CustomProperties;
            var canonical=set?["properties"] as JObject??changed;
            if(canonical!=null)foreach(var pair in canonical)
            {
                // Reliable world snapshots can arrive after newer unreliable motion.
                // Never rewind the train to the older full-state sample.
                if(pair.Key=="StarlightCabaret.loop.motion"&&pair.Value is JArray sample&&sample.Count==4&&props[pair.Key] is int[] current&&current.Length==4&&unchecked((int)sample[0]-current[0])<=0)continue;
                props[pair.Key]=pair.Value.Type==JTokenType.Array?pair.Value.Select(v=>(int)v).ToArray():pair.Value.Type==JTokenType.Boolean?(object)(bool)pair.Value:(int)pair.Value;
            }
            if(set?["seats"] is JArray seats)for(int i=0;i<seats.Count;i++)props["StarlightCabaret.seat."+(i+1)]=(int)seats[i];
            if(set?["stamp"]!=null)props["StarlightCabaret.post.lock"]=(int)set["stamp"];
        }
        IEnumerator Boot(int token)
        {
            if(!protectSaves)oldSave=(string)AccessTools.Field(typeof(StatsManager),"saveFileCurrent").GetValue(StatsManager.instance);protectSaves=true;
            PhotonNetwork.Disconnect();float until=Time.unscaledTime+5;
            while(PhotonNetwork.NetworkClientState!=ClientState.Disconnected&&PhotonNetwork.NetworkClientState!=ClientState.PeerCreated){if(token!=generation)yield break;if(Time.unscaledTime>until){Fail("Could not leave the previous PUN session");yield break;}yield return null;}
            if(token!=generation)yield break;
            GameManager.instance.SetConnectRandom(false);GameManager.instance.SetGameMode(0);GameManager.instance.localTest=true;
            RunManager.instance.ResetProgress();StatsManager.instance.SaveFileCreate("NATIVE_VIEW",true);
            CabaretLevel.Register(RunManager.instance);RunManager.instance.levelCurrent=RunManager.instance.levels.First(l=>l&&l.name=="Level - Starlight Cabaret");
            viewing=true;status=L.T("Загрузка мира…");LoadTrace.Phase("reload");SceneManager.LoadSceneAsync("Reload");
        }
        internal static bool LeaveRequested(){if(!Instance||!Instance.requested)return false;Instance.StartCoroutine(Instance.Leave(null));return true;}
        /// head: the join window's headline for a failure before the hall (null: «could not get in»).
        void Fail(string error,string head=null){if(returning)return;LoadTrace.Abort("fail");StaticGltf.ForgetAhead();HallPictures.Forget();HallPixels.Forget();PlacePages.Forget();EventFoley.ForgetAudio();status=error;Debug.LogWarning("[Native Cabaret] "+error);StartCoroutine(Leave(error,head));}
        IEnumerator Leave(string error,string head=null)
        {
            if(returning)yield break;
            // (2.30) Not yet past the main menu: nothing to reload; the join window says why and offers Retry.
            bool inMenu=!viewing&&SemiFunc.IsMainMenu();
            if(inMenu&&error!=null)failure=(head??L.T("Не удалось войти"),error);else CabaretJoinOverlay.CloseIfOpen();
            PacketLoss.Reset();NativePresence.Clear();returning=true;HallWork.Quiet(false);WorkerTexture.Forget();HallPictures.Forget();HallPixels.Forget();PlacePages.Forget();passwordRetry=null;passwordEnter=null;joinPassword=null;joinRoom=null;RoomPasswordPrompt.CloseIfOpen();foreach(var b in blockedButtons)if(b)b.interactable=true;blockedButtons.Clear();foreach(var e in blockedOptions)if(e)e.interactable=true;blockedOptions.Clear();generation++;active=false;requested=false;viewing=false;picking=repick=joiningPhase=false;rooms.Clear();roomOrder.Clear();
            if (checkingButton) checkingButton.SetChecking(false);
            checkingButton = null;
            if(voice){voice.Close();voice=null;}
            StopKeepAlive();
            transportSettings=null;handshake=null;resumeJoin=false;
            if(backgroundOwned){Application.runInBackground=previousBackground;backgroundOwned=false;}
            // The client is let go of now and closed a frame later. A refusal (a full room) arrives inside Photon's walk over
            // its callback targets; servicing the client from there (the Disconnect below dispatches) applied the queued
            // removal of this target to the list being walked: InvalidOperationException in MatchMakingCallbacksContainer.
            ComebackReset();var closing=client;client=null;if(closing is EveningClient letting)letting.Letting=true;
            ClearJoinProperties(closing);
            foreach(var guest in guests.Values)if(guest)Object.Destroy(guest.gameObject);guests.Clear();ReleaseBody();state=null;ResetFrame();
            playersByActor.Clear();direct=false;Array.Clear(recentActions,0,recentActions.Length);
            ScoreLedger.Pull();
            if(StatsManager.instance&&oldSave!=null)AccessTools.Field(typeof(StatsManager),"saveFileCurrent").SetValue(StatsManager.instance,oldSave);
            yield return null;
            if(closing!=null)
            {
                closing.RemoveCallbackTarget(this);
                yield return CloseRoom(closing);
            }
            if(inMenu)yield break;
            if(RunManager.instance){GameManager.instance.SetGameMode(0);RunManager.instance.levelCurrent=RunManager.instance.levelMainMenu;if(error!=null)MenuManager.instance.PagePopUpScheduled(server?.Name??"Event server",Color.red,error,"OK",false);SceneManager.LoadSceneAsync("Reload");}
        }
        // A bare UDP disconnect can be lost. Let Photon deliver its reliable
        // room leave before closing, with a short bound for a dead connection.
        static IEnumerator CloseRoom(LoadBalancingClient closing)
        {
            if(closing.InRoom&&closing.OpLeaveRoom(false))
            {
                float until=Time.realtimeSinceStartup+1.5f;
                while(closing.State==ClientState.Leaving&&Time.realtimeSinceStartup<until)
                {
                    closing.Service();
                    yield return null;
                }
            }
            closing.Disconnect();closing.Service();closing.LoadBalancingPeer.StopThread();
        }
        void OnApplicationQuit()
        {
            returning=true;
            if(keepAlive)keepAlive.StopFallbackSendAckThread();
            if(client?.InRoom==true&&client.OpLeaveRoom(false))client.LoadBalancingPeer.SendOutgoingCommands();
            client?.Disconnect();client?.Service();
        }
        void OnGUI(){if(!requested||!enabledSetting.Value)return;
            // Only while the world loads (before that the join window speaks): once in the room this box stood over the game's
            // own top left all evening (the players and their count are on the pause menu's «Игроки» page).
            if(!Active&&viewing)GUI.Box(new Rect(12,12,Mathf.Min(Screen.width-24,580),48),L.T("СЕРВЕР СОБЫТИЙ")+(server!=null?" · "+server.Name:"")+" • "+status);
        }
        public void OnConnected(){}
        public void OnConnectedToMaster()
        {
            if(resumeJoin)
            {
                joiningPhase=true;
                resumeJoin=false;
                EnterRoom(joinRoom,joinPassword,joinKeep,true);
                return;
            }
            // Back from a GameServer refusal (Photon returns to the master by itself): a typed password goes straight in.
            if(passwordEnter.HasValue){var e=passwordEnter.Value;passwordEnter=null;EnterRoom(e.room,e.password,e.keep);return;}
            // (2.30) Into the lobby only to read which rooms are open; the first one with places is entered by itself (PickRoom).
            // Back here after a GameServer refusal (full, closed): the list is read afresh, the refused rooms are skipped.
            status=L.T("Входим в зал…");joiningPhase=true;CabaretJoinOverlay.Joining();rooms.Clear();roomOrder.Clear();repick=false;
            picking=!PasswordPending;listBy=Time.unscaledTime+ListWait;if(!client.OpJoinLobby(TypedLobby.Default))Fail("Could not load native room list");
        }
        /// How long the lobby may take to send its room list; an empty server may send none at all.
        const float ListWait=3f;
        static bool HasPlaces(RoomInfo r)=>r.IsOpen&&(r.MaxPlayers==0||r.PlayerCount<r.MaxPlayers);
        /// The first room that is open and not full, in the server's order; the config's [Native server] Room first if it is.
        void PickRoom()
        {
            picking=false;repick=false;
            string chosen=null;
            if(!string.IsNullOrWhiteSpace(server?.Room)&&!refused.Contains(server.Room)&&rooms.TryGetValue(server.Room,out var own)&&HasPlaces(own))chosen=own.Name;
            if(chosen==null)foreach(var name in roomOrder)if(!refused.Contains(name)&&HasPlaces(rooms[name])){chosen=name;break;}
            if(chosen==null)
            {
                bool anyOpen=roomOrder.Any(n=>rooms[n].IsOpen);
                Debug.Log("[Native Cabaret] no room to enter: "+roomOrder.Count+" listed, "+(anyOpen?"all open ones full":"none open")+", "+refused.Count+" refused");
                Fail(anyOpen||refused.Count>0?L.T("Все места в зале заняты."):L.T("Зал ещё не открыт — вход открывает администратор."),L.T("Мест нет — попробуйте позже"));
                return;
            }
            Debug.Log("[Native Cabaret] entering room «"+chosen+"» ("+roomOrder.Count+" listed)");
            JoinNativeRoom(chosen);
        }
        /// The join window, the password window and a failure take turns on the one pop-up (each waits for the last to go).
        void JoinWindow()
        {
            bool settled=RoomPasswordPrompt.Settled&&CabaretJoinOverlay.Settled;
            if(passwordRetry.HasValue&&!RoomPasswordPrompt.IsOpen&&!returning)
            {
                CabaretJoinOverlay.CloseIfOpen();
                if(settled&&CabaretJoinOverlay.Settled){var r=passwordRetry.Value;passwordRetry=null;AskPassword(r.room,r.code,r.message);}
                return;
            }
            if(requested&&(active||viewing)){CabaretJoinOverlay.CloseIfOpen();return;}
            if(requested&&!returning&&!PasswordPending&&!CabaretJoinOverlay.IsOpen&&settled)
            {
                CabaretJoinOverlay.Open(server?.Name??"",server?.Address??"",()=>{if(requested&&!returning)StartCoroutine(Leave(null));});
                if(joiningPhase)CabaretJoinOverlay.Joining();
            }
            if(failure.HasValue&&!requested&&settled&&!RoomPasswordPrompt.IsOpen&&SemiFunc.IsMainMenu())
            {
                var f=failure.Value;failure=null;
                if(!CabaretJoinOverlay.IsOpen)CabaretJoinOverlay.Open(server?.Name??"",server?.Address??"",null);
                CabaretJoinOverlay.Error(f.head,f.why,()=>StartCoroutine(Again()),null);
            }
            if(requested&&picking&&client!=null&&Time.unscaledTime>listBy)PickRoom();
            if(requested&&repick&&client!=null&&client.State==ClientState.JoinedLobby)PickRoom();
        }
        /// Retry: once the window has gone, the same button again.
        IEnumerator Again()
        {
            float until=Time.unscaledTime+3;
            while(!(RoomPasswordPrompt.Settled&&CabaretJoinOverlay.Settled)&&Time.unscaledTime<until)yield return null;
            if(lastButton&&!requested)BeginJoin(lastButton,true);
        }
        // ---- room passwords (RoomPassword.cs): asked only for a room the server marks native_locked, or that refused us
        (string room,short code,string message)? passwordRetry;(string room,string password,bool keep)? passwordEnter;string joinRoom,joinPassword;bool joinKeep;
        bool PasswordPending=>RoomPasswordPrompt.IsOpen||passwordRetry.HasValue||passwordEnter.HasValue;
        string ServerKey=>server!=null?server.Address:"";
        /// (2.30) This server and room, for the kick's short block (PlayerList).
        internal static string RoomKey=>Instance?Instance.ServerKey+"\n"+(Instance.client?.CurrentRoom?.Name??""):"";
        bool Locked(string name)=>rooms.TryGetValue(name,out var info)&&info.CustomProperties["native_locked"] is bool locked&&locked;
        void JoinNativeRoom(string name)
        {
            if(!Locked(name)){EnterRoom(name,null,false);return;}
            var kept=RoomPasswords.Recall(ServerKey,name);
            // No list behind it: the password window comes straight up once the join window has gone (JoinWindow).
            if(kept!=null)EnterRoom(name,kept,true);else{passwordRetry=(name,0,null);status=L.T("Пароль комнаты…");}
        }
        void AskPassword(string name,short code,string message)
        {
            status=L.T("Пароль комнаты…");var kept=RoomPasswords.Recall(ServerKey,name);
            RoomPasswordPrompt.Open(name,server!=null?(string.IsNullOrEmpty(server.Name)?server.Address:server.Name):"",RoomPasswords.Reason(code,message),code==RoomPasswords.Wrong||code==RoomPasswords.Throttled,
                code==RoomPasswords.Wrong?"":kept,kept!=null,
                (password,keep)=>{if(client==null||returning)return;
                    if(client.State==ClientState.ConnectedToMasterServer||client.State==ClientState.JoinedLobby)EnterRoom(name,password,keep);
                    else{passwordEnter=(name,password,keep);status=L.T("Вход в комнату…");deadline=Time.unscaledTime+20;}},
                ()=>{if(!returning)StartCoroutine(Leave(null));});
        }
        const string AdmissionKey = "native_admission";
        static void ClearJoinProperties(LoadBalancingClient connection)
        {
            var props=connection?.LocalPlayer?.CustomProperties;
            props?.Remove(RoomPasswords.Key);
            props?.Remove(AdmissionKey);
            props?.Remove(ComebackDoor.Key);
        }

        // Photon rebuilds the GameServer request from the local player.
        // Keep these properties only until the join succeeds or fails.
        internal static async System.Threading.Tasks.Task<bool> RequestRoom(
            LoadBalancingClient connection, string room, string password, Func<bool> current, string back=null)
        {
            if(!current())return false;
            ClearJoinProperties(connection);
            string token=connection.AuthValues?.Token as string;
            string admission=null;
            WardrobeProfile.Say=text=>Debug.Log("[Native Cabaret] "+text);
            try
            {
                admission=await System.Threading.Tasks.Task.Run(()=>WardrobeProfile.Admission(room,token));
            }
            catch(Exception e)
            {
                // Nobody stays outside because of a file. (Who has signed once in this game always can again: WardrobeProfile
                // keeps the key open, so a visit that began with a profile never comes back without it.)
                Debug.LogWarning("[Native Cabaret] Could not sign room admission ("+e.GetType().Name+"). Joining without a profile proof.");
            }
            // Back on Unity's thread. Cancellation, timeout, another invitation
            // or a different connection invalidates the finished signature.
            if(!current() || (connection.AuthValues?.Token as string)!=token ||
               (connection.State!=ClientState.ConnectedToMasterServer && connection.State!=ClientState.JoinedLobby))
                return false;
            var props=new Props{{(byte)255,connection.NickName}};
            void Add(string key,string value)
            {
                if(string.IsNullOrEmpty(value))return;
                props[key]=value;
                connection.LocalPlayer.CustomProperties[key]=value;
            }
            bool sent=false;
            try
            {
                Add(RoomPasswords.Key,password);
                Add(AdmissionKey,admission);
                Add(ComebackDoor.Key,back);
                sent=connection.OpJoinRoom(new EnterRoomParams{RoomName=room,PlayerProperties=props});
                return sent;
            }
            finally { if(!sent)ClearJoinProperties(connection); }
        }

        int joinAttempt;
        async void EnterRoom(string name,string password,bool keep,bool resuming=false)
        {
            picking=false;
            if(!resuming)deadline=Time.unscaledTime+20;
            status=L.T("Входим в зал…");joinRoom=name;joinPassword=password;joinKeep=keep;
            var connection=client;
            int attempt=++joinAttempt;
            bool Current()=>this && requested && !returning && client==connection && attempt==joinAttempt && Time.unscaledTime<=deadline;
            try
            {
                if(await RequestRoom(connection,name,password,Current))
                {
                    if(Current())connection.LoadBalancingPeer.SendOutgoingCommands();
                    return;
                }
            }
            catch(Exception e){Debug.LogWarning("[Native Cabaret] Room request failed ("+e.GetType().Name+").");}
            if(Current())Fail("Could not request native room");
        }
        public void OnJoinedLobby(){}
        public void OnLeftLobby(){}
        public void OnLobbyStatisticsUpdate(List<TypedLobbyInfo> stats){}
        public void OnRoomListUpdate(List<RoomInfo> updates)
        {
            foreach(var room in updates)
            {
                if(room.RemovedFromList){rooms.Remove(room.Name);roomOrder.Remove(room.Name);}
                else if(room.CustomProperties["native_protocol"] is int p&&p==1){if(!rooms.ContainsKey(room.Name))roomOrder.Add(room.Name);rooms[room.Name]=room;}
            }
            if(picking)PickRoom();
        }

        public void OnJoinedRoom()
        {
            PacketLoss.Reset();
            wardrobeAttempted=false;
            // A reconnect may be assigned the same actor number as the last visit.
            Finery.BeginVisit();
            FineryKin.BeginVisit();
            ClearJoinProperties(client);
            NativePresence.Clear();
            var p=client.CurrentRoom.CustomProperties;
            if(!(p["native_protocol"] is int protocol)||protocol!=1||(p["native_map_sha256"] as string)!=mapHash){Fail("Native protocol/map mismatch; no fallback to client-hosted play");return;}
            if(!(p["native_tick_hz"] is int hz)||hz!=(int)PhysicsTickHz||!(p["native_motor"] is int version)||version!=MotorProfile)
            {Fail(L.T("Несовместимая физика сервера: нужен профиль PhysX 50 Гц версии 2.20 или новее. Обновите мод и сервер вместе."));return;}
            TickHz=PhysicsTickHz;
            predictionSupported=p["native_motion_ack"] is bool supported&&supported;
            prediction.StockMotor=false;prediction.Stock2=true;prediction.Ice=world=>Implements("ice")&&CabaretPlugin.Active&&CabaretPlugin.Active.Icy(world);
            prediction.DeckBody=ExcursionTrain.DeckBody;prediction.DeckIndex=ExcursionTrain.DeckIndex;prediction.DeckPace=ExcursionTrain.DeckPace;lastMotorTick=0;
            cameraPoseSupported=p["native_camera_pose"] is bool pose&&pose;
            // Profile 3 explicitly negotiates the fixed-step PhysX predictor; profile 2 did not distinguish the old 30 Hz authority from PhysX.
            NativeProps.ClockReset();motionTick=0;motionHasPitch=false;sweepClock=default;
            var hello=new JObject{{"op","hello"},{"protocol",1},{"map_sha256",mapHash},{"motion_ack",predictionSupported},{"motor",MotorProfile}};
            if(cameraPoseSupported)hello["camera_pose"]=true;
            propsSupported=p["native_props"] is bool props&&props;
            if(propsSupported)hello["props"]=true;
            // A room of sixty: positions come packed (event 185 "NC03") and state as patches (event 189).
            compactMotion=p["native_motion"] is int motionVersion&&motionVersion>=3;if(compactMotion)hello["motion"]=3;
            patched=p["native_patch"] is bool patches&&patches;
            if(patched){hello["patch"]=true;hello["sparse"]=true;}
            direct=patched&&p["native_direct"] is bool supportedDirect&&supportedDirect;windowMoves=p["native_window"] is int;
            hello["back"]=true;
            Send(hello);
            client.LoadBalancingPeer.SendOutgoingCommands();
        }
        // Initial key creation can take seconds. Keep servicing Photon while the
        // worker signs, then send on Unity's thread only for the same room visit.
        async void AnswerWardrobe(JToken own)
        {
            if(wardrobeAttempted || client?.InRoom!=true ||
               !(own?["wardrobe_challenge"] is JValue { Value: string challenge }) ||
               !WardrobeProfile.ValidChallenge(challenge))return;
            wardrobeAttempted=true;
            try
            {
                var connection=client;
                var visit=connection.CurrentRoom;
                var answer=await System.Threading.Tasks.Task.Run(()=>WardrobeProfile.Answer(challenge));
                if(!this || client!=connection || !connection.InRoom || connection.CurrentRoom!=visit ||
                   (string)PlayerFor(connection.LocalPlayer.ActorNumber)?["wardrobe_challenge"]!=challenge)return;
                var proof=visit.CustomProperties["native_wardrobe_compact"] is true
                    ? new JObject{{"compact",answer.Compact()}}
                    : new JObject{{"key",answer.Key},{"proof",answer.Proof}};
                Transmit(new JObject{{"op","action"},{"value",new JObject{
                    {"action","property"},{"key","StarlightCabaret.wardrobe"},
                    {"expected",JValue.CreateNull()},{"value",proof}
                }}},true);
                // The proof finishes asynchronously after ordinary gameplay
                // timing has resumed. Flush it immediately at the entry rate.
                var peer=connection.LoadBalancingPeer;
                int previous=peer.InitialResendTimeMax;
                try
                {
                    peer.InitialResendTimeMax=HandshakeRetry.ResendLimit(previous,peer.LastRoundTripTime);
                    peer.SendOutgoingCommands();
                }
                finally { peer.InitialResendTimeMax=previous; }
            }
            catch(Exception e)
            {
                Debug.LogWarning("[Native Cabaret] Could not identify this wardrobe profile ("+e.GetType().Name+").");
            }
        }
        public void OnEvent(EventData data)
        {
            if(data.Sender!=0)return;
            if(data.Code==191){if(active&&data.CustomData is string presence)NativePresence.Observe(presence,client.LocalPlayer.ActorNumber);return;}
            if((data.Code==183||data.Code==185)&&data.CustomData is byte[] motion){ApplyMotion(motion);return;}
            if(data.Code==184&&active&&data.CustomData is string capability){try{var grant=JObject.Parse(capability);if((int)grant["actor"]!=client.LocalPlayer.ActorNumber||(string)grant["room"]!=client.CurrentRoom.Name+"_voice_")return;if(voice)voice.Close();voice=NativeCabaretVoice.Connect(gameObject,server.Host,server.Port,(string)grant["room"],(string)grant["ticket"]);}catch(Exception e){Debug.LogWarning("[Native Cabaret] Voice setup failed: "+e.GetType().Name);}return;}
            if(data.Code==192){if(data.CustomData is string secret)ComebackSecret(secret);return;}
            if(data.Code==188){if(active&&data.CustomData is byte[] props)NativeProps.Observe(props,epoch);return;}
            if((data.Code==189||data.Code==190)&&data.CustomData is byte[] packed)
            {
                if(packed.Length>1048576)return;string json=System.Text.Encoding.UTF8.GetString(packed);
                if(data.Code==190)ApplyWhole(json);
                else if(active)try{ApplyPatch(JObject.Parse(json));}catch(Exception e){Debug.LogWarning("[Native Cabaret] Invalid state patch: "+e.GetType().Name);}
                return;
            }
            if(!(data.CustomData is string text)||text.Length>262144)return;
            if(data.Code==181){try{var reply=JObject.Parse(text);Confirm(reply);if(Prison.SlateTold((string)reply["error"]))return;status=(string)reply["error"];LastError=status;LastErrorAt=Time.unscaledTime;PlayerList.Refused(status);}catch{}return;}
            if(data.Code==186&&active&&(prediction.StockMotor||prediction.Stock2)){
                try{var packet=JObject.Parse(text);ulong tick=(ulong)packet["tick"];var own=packet["player"];
                    if((ulong)packet["epoch"]!=epoch||(int)own["actor"]!=client.LocalPlayer.ActorNumber)return;
                    // Reordered frames still count as received even when the motor
                    // has already applied a newer pose. Older adapters omit seq.
                    if(packet["seq"] is JValue { Value: long seq } && seq>=0 && seq<=uint.MaxValue)
                        PacketLoss.Observe((uint)seq);
                    if(tick<=lastMotorTick)return;
                    var motor=own["motor"].ToObject<float[]>();
                    // (2.36, Server/src/passives.rs) Two more at the very end when this client asked for them: the light step on, and what is left of it.
                    float[] step=null;if(prediction.Stock2&&(motor.Length==NativeMotionPrediction.Wire+4||motor.Length==NativeMotionPrediction.Wire+12)){step=new[]{motor[motor.Length-2],motor[motor.Length-1]};Array.Resize(ref motor,motor.Length-2);if(!(step[1]>=0&&step[1]<=1))return;}
                   var pos=V(own["position"]);var vel=V(own["velocity"]);
                    if(motor.Length!=(prediction.Stock2?NativeMotionPrediction.Wire:9)&&!(prediction.Stock2&&(motor.Length==NativeMotionPrediction.Wire+2||motor.Length==NativeMotionPrediction.Wire+10))||motor[7]<0||motor[7]>=.02f||motor[6]<0||motor[6]>1||motor.Any(x=>float.IsNaN(x)||float.IsInfinity(x))||new[]{pos.x,pos.y,pos.z,vel.x,vel.y,vel.z}.Any(x=>float.IsNaN(x)||float.IsInfinity(x)))return;
                    StageRoles.ObserveOwn(own as JObject);
                    // A server teleport (into a quest room, back to the hall, an operator's jump): start prediction afresh there instead of gliding across the map.
                    uint warp=(uint?)own["warp"]??0;
                    if(ownWarpKnown&&warp!=ownWarp){prediction.Reset();doorHistory=default;}
                    ownWarp=warp;ownWarpKnown=true;
                    FlightBounds(own,state?["map"]);
                    ownTumbling=(bool?)own["tumbling"]==true;
                    if(ownTumbling&&TrySpin(own["spin"] as JArray,out var spin))tumbleTurn=spin;
                    NativeProps.OwnerFrame(tick,(uint)own["ack"],own["hand_prop"]);lastMotorTick=tick;ObserveSweep(tick);predictionFrozen=own["seat"].Type!=JTokenType.Null||(bool?)own["riding"]==true||ownTumbling;
                    float[] deck=null;if(motor.Length==NativeMotionPrediction.Wire+10){deck=motor.Skip(NativeMotionPrediction.Wire+2).ToArray();motor=motor.Take(NativeMotionPrediction.Wire+2).ToArray();}
                    else if(own["deck"] is JArray d&&d.Count==8){deck=d.ToObject<float[]>();if(deck.Any(x=>float.IsNaN(x)||float.IsInfinity(x)))deck=null;}
                    predictionFrozen|=PartyGame.Blocked;
                    // Older adapters omit the space from compact motor frames. The world's
                    // full player row and reliable patches still carry both entry and exit.
                    // A value on the motor frame belongs to this tick and always wins.
                    int actor=client.LocalPlayer.ActorNumber;
                    bool crouched=(bool)own["crouched"];
                    bool? doorway=doorHistory.Resolve((bool?)own["doorway"],(bool?)PlayerFor(actor)?["doorway"],
                        tick,lastFullTick,pos,crouched,!predictionFrozen&&!StageRoles.Flying);
                    prediction.Authoritative(actor,pos,vel,crouched,(ushort)((uint)own["ack"]&0xffff),predictionFrozen,tick,motor,deck,(bool?)own["launch"]??true,doorway,step);
                }catch(Exception e){Debug.LogWarning("[Native Cabaret] Invalid motor frame: "+e.GetType().Name);}return;
            }
            if(data.Code==187){
                // Operator camera pitch/FOV between full snapshots; position and yaw arrive with motion.
                if(!active)return;
                try{var packet=JObject.Parse(text);if((ulong)packet["epoch"]!=epoch)return;float pitch=(float)packet["pitch"],fov=(float)packet["fov"];
                    if(float.IsNaN(pitch)||float.IsInfinity(pitch)||float.IsNaN(fov)||float.IsInfinity(fov))return;
                    StageRoles.ObservePose((int)packet["actor"],Mathf.Clamp(pitch,-90,90),fov>0?Mathf.Clamp(fov,30,140):75,(ulong)packet["tick"]);
                }catch(Exception e){Debug.LogWarning("[Native Cabaret] Invalid camera pose: "+e.GetType().Name);}return;
            }
            if(data.Code!=182)return;
            ApplyWhole(text);
        }
        // Where an operator's flight is predicted to stay: the wing while the server has them in a quest room, the estate
        // otherwise. A whole snapshot (one every twenty seconds) used to set the estate's whatever the wing said, and an
        // operator up in a room saw the estate's edge until the next own frame put the wing back.
        void FlightBounds(JToken own,JToken map)
        {
            if(own?["wing"]!=null&&own["wing"].Type==JTokenType.Integer&&QuestDefs?["bounds"] is JArray wing){prediction.FlightMin=new Vector3((float)wing[0]+.3f,.9f,(float)wing[1]+.3f);prediction.FlightMax=new Vector3((float)wing[2]-.3f,65,(float)wing[3]-.3f);}
            else if(map?["bounds"] is JArray estate&&map["origin"] is JArray mo){var o=V(mo);prediction.FlightMin=o+new Vector3((float)estate[0]+.3f,.9f,(float)estate[1]+.3f);prediction.FlightMax=o+new Vector3((float)estate[2]-.3f,65,(float)estate[3]-.3f);}
        }
        // The world rounds spin components independently. Restore unit length
        // before interpolation and reject invalid samples for both kinds of avatar.
        // (2.34.19) Where another player looks up or down. The transport keeps camera pitch out of state patches, so
        // the row's "pitch" is only as new as the last whole state (up to twenty seconds): a head left looking down
        // stayed so. A world that publishes "look" (whole degrees, five times a second) is believed; a transport
        // that packs pitch into the motion frame is newer still; with neither, a guest looks level, not stale.
        internal static float LookOf(JObject row)
        {
            // (2.34.24) An adapter that packs pitch into the motion frame gives it at motion rate in 6-degree steps; the
            // world's "look" (once a second) is finer. The finer one is believed while the two agree within a step, so a
            // head at rest sits where the stock game would put it, and a moving one follows the motion frames.
            var look = row["look"];
            bool known = look != null && (look.Type == JTokenType.Integer || look.Type == JTokenType.Float);
            float fine = known ? (float)look : 0;
            if (Active && Instance.motionHasPitch)
            {
                float fast = (float?)row["pitch"] ?? 0;
                return known && Mathf.Abs(fine - fast) <= 3.01f ? fine : fast;
            }
            return fine;
        }

        internal static bool TrySpin(JArray spin, out Quaternion rotation)
        {
            rotation = Quaternion.identity;
            if (spin == null || spin.Count != 4) return false;
            var q = new Quaternion((float)spin[0], (float)spin[1], (float)spin[2], (float)spin[3]);
            float norm = Quaternion.Dot(q, q);
            if (!(norm > .25f && norm < 4)) return false;
            rotation = q.normalized;
            return true;
        }

        // A reliable update can arrive after a newer motion frame. Preserve the
        // rider flags with the pose they describe, including on a seat change.
        // Older protocols carry fewer fields in motion and need the reliable copy.
        bool FromMotion(string key) => key=="position"||key=="velocity"||key=="yaw"||key=="seat"||
            ((compactMotion||predictionSupported)&&(key=="crouched"||key=="riding"))||
            (compactMotion&&key=="tumbling")||(motionHasPitch&&key=="pitch");

        // The whole state of the room: event 182 as text from a server of the first protocol, event 190 as bytes
        // from one that also sends patches (a Photon string ends at 32767 bytes; a full room is longer).
        void ApplyWhole(string text)
        {
            try
            {
                var next=JObject.Parse(text);if((int)next["protocol"]!=1||(string)next["authority"]!="native_server"||(string)next["map"]["sha256"]!=mapHash)throw new InvalidOperationException("Invalid native snapshot");
                if(ModVersion.TooOld(next)is (string head,string words)){Fail(words,head);return;}
                ulong nextEpoch=(ulong)next["epoch"],tick=(ulong)next["tick"];
                if(nextEpoch!=epoch)
                {
                    PacketLoss.Reset();
                    // The server was started anew while we were away: another world, and the hall is built for it, without the menu.
                    if(active&&wholeBy>0){Rebuild(text);return;}
                    if(active)throw new InvalidOperationException("Native world epoch changed; reconnect required");
                }
                if(active&&tick<lastFullTick)return;
                var own=next["players"].FirstOrDefault(p=>(int)p["actor"]==client.LocalPlayer.ActorNumber);
                if(own==null)return;
                lastFullTick=tick;
                if(!active)sweepClock=default;
                ObserveSweep(tick);
                // (The props in it are as of this tick, whatever patches do to the room's tick afterwards: NativeProps.)
                next["props_tick"]=tick;
                if(active&&tick<motionTick)foreach(JObject player in next["players"])
                {
                    var current=PlayerFor((int)player["actor"]);
                    if(current==null)continue;
                    foreach(var field in current)if(FromMotion(field.Key))player[field.Key]=field.Value.DeepClone();
                }
                if(active)CabaretDrinks.Receive(state["drinks"] as JArray,next["drinks"] as JArray,tick);
                if(active)StallDressing.ReceiveCat(next["festive"],tick);
                if(!active||tick>=motionTick)motionTick=tick;
                playersByActor.Clear();
                foreach(JObject player in next["players"])playersByActor[(int)player["actor"]]=player;
                if(!active||tick>serverTick)received=Time.unscaledTime;state=next;serverTick=Math.Max(serverTick,tick);epoch=nextEpoch;ApplyProperties(state);status=L.T("Звёздное кабаре • миром управляет сервер");
                AnswerWardrobe(own);
                // (Not from a snapshot older than the newest own frame: that one knows better where the operator is.)
                if(lastMotorTick==0||tick>=lastMotorTick)FlightBounds(own,next["map"]);
                if(!active)
                {
                    // A silent provisional socket may have needed a new
                    // invitation to the same password-protected room.
                    if(joinPassword!=null)
                    {
                        if(joinKeep)RoomPasswords.Remember(ServerKey,joinRoom,joinPassword);
                        else RoomPasswords.Forget(ServerKey,joinRoom);
                        roomPassword=joinPassword;
                        joinPassword=null;
                    }
                    var peer=client.LoadBalancingPeer;
                    active=true;quietSince=-1;doorHistory=default;
                    // Request both saved outfit sets as soon as our own row
                    // exists. Send them together while the entry retry settings
                    // still apply. The regular wardrobe ticks share these guards.
                    try
                    {
                        Finery.RequestRestore();
                        FineryKin.Tick();
                        peer.SendOutgoingCommands();
                    }
                    finally
                    {
                        peer.InitialResendTimeMax=normalResendTime;
                        peer.QuickResendAttempts=normalQuickResends;
                        peer.SentCountAllowance=normalSendLimit;
                    }
                    if(predictionSupported)prediction.Authoritative(client.LocalPlayer.ActorNumber,V(own["position"]),V(own["velocity"]),
                        (bool?)own["crouched"]==true,(ushort)((uint)own["ack"]&0xffff),own["seat"].Type!=JTokenType.Null,
                        doorway:(bool?)own["doorway"]);
                    StartCoroutine(Boot(generation));
                }
                if(state["ledger"]!=null)ScoreLedger.Pull();
                if(wholeBy>0)ComebackDone((string)next["returned"]);
            }
            catch(Exception e){Fail(e.Message);}
        }
        void Rebuild(string text)
        {
            ComebackDone("rebuilt");
            foreach(var guest in guests.Values)if(guest)Object.Destroy(guest.gameObject);guests.Clear();ReleaseBody();ResetFrame();
            playersByActor.Clear();state=null;active=false;arrivedAt=-1;epoch=serverTick=lastFullTick=0;motionTick=0;lastMotorTick=0;hitsKnown=false;hitsSeen=0;
            sprintPresentationUntil=0;crouchToggle=sprintToggle=false;Array.Clear(recentActions,0,recentActions.Length);NativePresence.Clear();if(voice){voice.Close();voice=null;}
            generation++;LoadTrace.Begin("rebuild");LoadGc.Begin();StartCoroutine(PrepareHall(generation));
            ApplyWhole(text);
        }
        // What changed in the room since the last patch or whole snapshot (event 189). Every value is the new value
        // itself, so a patch that repeats what a whole snapshot already said does no harm. Positions, velocity and yaw
        // are never here: they come with motion.
        void ApplyPatch(JObject patch)
        {
            if((ulong)patch["epoch"]!=epoch||!(state?["players"] is JArray players))return;
            Confirm(patch);
            var set=patch["set"] as JObject;
            var merge=patch["merge"] as JObject;
            var roomUpdates=patch["quest_rooms"] as JArray;
            // An acknowledgement can arrive ahead of the next room update. It
            // carries no new state and must leave both clocks and revision alone.
            if(patch["receipt"]!=null&&set==null&&merge==null&&roomUpdates==null&&patch["left"]==null&&patch["players"]==null)return;
            ulong tick=(ulong)patch["tick"];if(tick<lastFullTick)return;lastFullTick=tick;
            if(set!=null)
            {
                if(set["drinks"] is JArray drinks)CabaretDrinks.Receive(state["drinks"] as JArray,drinks,tick);
                // Reliable changes can arrive together between render frames.
                StallDressing.ReceiveCat(set["festive"],tick);
                foreach(var pair in set)state[pair.Key]=pair.Value;
                // A second page or a fresh tail may replace this one before the UI updates.
                if(set["ledger"]!=null)ScoreLedger.Pull();
            }
            // Sparse fields are absolute replacements, including arrays and explicit nulls.
            if(merge!=null)foreach(var group in merge)
            {
                if(group.Key!="quest"&&group.Key!="screen"&&group.Key!="properties")continue;
                if(state[group.Key] is JObject target&&group.Value is JObject fields)
                    foreach(var field in fields)target[field.Key]=field.Value;
            }
            if(roomUpdates!=null&&state["quest"]?["rooms"] is JArray questRooms)
                foreach(var item in roomUpdates)
                {
                    if(!(item is JArray pair)||pair.Count!=2||!(pair[1] is JObject room))continue;
                    int index=(int)pair[0];
                    if(index>=0&&index<questRooms.Count&&JToken.DeepEquals(questRooms[index]["id"],room["id"]))questRooms[index]=room;
                }
            if(patch["left"] is JArray left)foreach(var gone in left)
            {
                int actor=(int)gone;
                if(!playersByActor.TryGetValue(actor,out var player))continue;
                playersByActor.Remove(actor);player.Remove();
            }
            if(patch["players"] is JArray changed)foreach(var item in changed)
            {
                if(!(item is JObject delta))continue;int actor=(int)delta["actor"];
                if(!playersByActor.TryGetValue(actor,out var player))
                {
                    if(delta["position"]==null||delta["name"]==null)continue;
                    players.Add(delta);
                    // Adding a token with an existing parent clones it in Newtonsoft.Json.
                    playersByActor[actor]=(JObject)players.Last;
                    continue;
                }
                foreach(var field in delta)
                    if(field.Key!="actor" && (tick>=motionTick||!FromMotion(field.Key)))player[field.Key]=field.Value;
            }
            state["tick"]=Math.Max(tick,serverTick);state["revision"]=patch["revision"];
            ObserveSweep(tick);
            if(tick>serverTick){received=Time.unscaledTime;serverTick=tick;}
            var properties=merge?["properties"] as JObject;
            if(properties!=null||set?["properties"]!=null||set?["seats"]!=null||set?["stamp"]!=null)
                ApplyProperties(set,properties);
            if(!wardrobeAttempted)AnswerWardrobe(PlayerFor(client.LocalPlayer.ActorNumber));
        }
        // Event 185 "NC03": the NC02 header, then 15 bytes a player (see the adapter): actor u16, position in
        // centimetres from the map origin, velocity in quarter metres a second, yaw in 65536ths of a turn (the
        // operator's picture on the stage screen pans by it), seat, flags.
        void ApplyCompactMotion(byte[] frame)
        {
            ulong packetEpoch=BitConverter.ToUInt64(frame,4),tick=BitConverter.ToUInt64(frame,12);int count=frame[36];
            if(packetEpoch!=epoch||tick<serverTick||count>76||frame.Length!=37+count*15||!(state?["map"]?["origin"] is JArray mo))return;
            NativeProps.Clock(tick);motionTick=tick;
            var origin=V(mo);
            for(int i=0,offset=37;i<count;i++,offset+=15)
            {
                int actor=BitConverter.ToUInt16(frame,offset);if(actor<=0)continue;
                if(!playersByActor.TryGetValue(actor,out var player))continue;
                Put(player,"position",origin.x+BitConverter.ToInt16(frame,offset+2)*.01f,origin.y+BitConverter.ToInt16(frame,offset+4)*.01f,origin.z+BitConverter.ToInt16(frame,offset+6)*.01f);
                Put(player,"velocity",(sbyte)frame[offset+8]*.25f,(sbyte)frame[offset+9]*.25f,(sbyte)frame[offset+10]*.25f);
                player["yaw"]=BitConverter.ToUInt16(frame,offset+11)*(360f/65536f);
                int seat=frame[offset+13],flags=frame[offset+14];
                // NC03 kept its length. Older senders leave these five bits zero.
                if((flags>>3)!=0)
                {
                    motionHasPitch=true;
                    player["pitch"]=((flags>>3)-16)*6;
                }
                player["seat"]=seat==255?JValue.CreateNull():new JValue(seat);
                player["crouched"]=(flags&1)!=0;player["riding"]=(flags&2)!=0;player["tumbling"]=(flags&4)!=0;
            }
            client.CurrentRoom.CustomProperties["StarlightCabaret.loop.motion"]=new[]{BitConverter.ToInt32(frame,20),BitConverter.ToInt32(frame,24),BitConverter.ToInt32(frame,28),BitConverter.ToInt32(frame,32)};
            ObserveSweep(tick);
            if(tick>serverTick)received=Time.unscaledTime;serverTick=tick;
        }
        // Twenty samples a second for sixty people: the three numbers are written into the array that is there.
        static void Put(JObject player,string field,float x,float y,float z)
        {
            if(player[field] is JArray a&&a.Count==3&&a[0] is JValue vx&&a[1] is JValue vy&&a[2] is JValue vz){vx.Value=x;vy.Value=y;vz.Value=z;}
            else player[field]=new JArray(x,y,z);
        }
        void ApplyMotion(byte[] frame)
        {
            if(active&&frame.Length>=37&&BitConverter.ToUInt32(frame,0)==0x3330434e){ApplyCompactMotion(frame);return;}
            if(!active||frame.Length<37||(BitConverter.ToUInt32(frame,0)!=0x3130434e&&BitConverter.ToUInt32(frame,0)!=0x3230434e))return;
            bool acknowledged=BitConverter.ToUInt32(frame,0)==0x3230434e;
            ulong packetEpoch=BitConverter.ToUInt64(frame,4),tick=BitConverter.ToUInt64(frame,12);int count=frame[36];
            if(packetEpoch!=epoch||tick<serverTick||count>30||frame.Length!=37+count*36)return;
            // Validate every value before changing the live presentation state.
            var updates=new List<JObject>();
            for(int i=0,offset=37;i<count;i++,offset+=36)
            {
                int actor=BitConverter.ToInt32(frame,offset);float[] fields=new float[7];
                for(int j=0;j<7;j++){fields[j]=BitConverter.ToSingle(frame,offset+4+j*4);if(float.IsNaN(fields[j])||float.IsInfinity(fields[j]))return;}
                if(actor<=0)return;int seat=acknowledged?(frame[offset+32]==255?-1:frame[offset+32]):BitConverter.ToInt32(frame,offset+32);
                bool crouched=acknowledged&&(frame[offset+33]&1)!=0;ushort ack=acknowledged?BitConverter.ToUInt16(frame,offset+34):(ushort)0;
                if(acknowledged&&!prediction.StockMotor&&actor==client.LocalPlayer.ActorNumber){predictionFrozen=seat>=0||(frame[offset+33]&2)!=0;prediction.Authoritative(actor,new Vector3(fields[0],fields[1],fields[2]),new Vector3(fields[3],fields[4],fields[5]),crouched,ack,predictionFrozen,tick);}
                updates.Add(new JObject{{"actor",actor},{"position",new JArray(fields[0],fields[1],fields[2])},{"velocity",new JArray(fields[3],fields[4],fields[5])},{"yaw",fields[6]},{"seat",seat<0?JValue.CreateNull():new JValue(seat)},{"crouched",crouched}});
                if(acknowledged)updates[i]["riding"]=(frame[offset+33]&2)!=0;
            }
            foreach(var update in updates)
            {
                var player=PlayerFor((int)update["actor"]);
                if(player!=null)foreach(var field in update)if(field.Key!="actor")player[field.Key]=field.Value;
            }
            NativeProps.Clock(tick);motionTick=tick;
            client.CurrentRoom.CustomProperties["StarlightCabaret.loop.motion"]=new[]{BitConverter.ToInt32(frame,20),BitConverter.ToInt32(frame,24),BitConverter.ToInt32(frame,28),BitConverter.ToInt32(frame,32)};
            ObserveSweep(tick);
            if(tick>serverTick)received=Time.unscaledTime;serverTick=tick;
        }
        public void OnDisconnected(DisconnectCause cause)
        {
            if(!requested||returning)return;
            var kicked=PlayerList.KickMessage(!active);var unreachable=kicked!=null||active?null:CabaretServerConfig.Unreachable(cause,server);
            Fail(kicked??unreachable??"Native transport disconnected: "+cause,unreachable==null?null:cause==DisconnectCause.DnsExceptionOnConnect?L.T("Сервер не найден"):L.T("Сервер не отвечает"));
        }
        public void OnJoinRoomFailed(short code,string error)
        {
            ClearJoinProperties(client);
            if(error=="Profile already connected"){Fail(L.T("Профиль занят • Завершите другую сессию и войдите снова"));return;}
            // A password room: ask (again) once Photon is back at the master, instead of leaving. Not from inside this callback.
            if(RoomPasswords.IsRefusal(code)&&joinRoom!=null){passwordRetry=(joinRoom,code,error);status=L.T("Пароль комнаты…");return;}
            // Filled or closed since the list was read: the next one (PickRoom, once Photon is back in the lobby).
            if((code==ErrorCode.GameFull||code==ErrorCode.GameClosed||code==ErrorCode.GameDoesNotExist)&&joinRoom!=null){Debug.Log("[Native Cabaret] room «"+joinRoom+"» refused ("+code+"): "+error);refused.Add(joinRoom);joinRoom=null;repick=true;deadline=Time.unscaledTime+20;return;}
            Fail("Native join failed: "+error);
        }
        public void OnCreateRoomFailed(short code,string error)=>Fail(error);
        public void OnJoinRandomFailed(short code,string error)=>Fail(error);
        public void OnCreatedRoom()=>Fail("Unexpected client-created room");
        public void OnLeftRoom(){}
        public void OnFriendListUpdate(List<FriendInfo> friends){}
        public void OnRegionListReceived(RegionHandler handler){}
        public void OnCustomAuthenticationResponse(Dictionary<string,object> response){}
        public void OnCustomAuthenticationFailed(string error)=>Fail(error);
    }
    internal sealed class NativeGuestView : MonoBehaviour
    {
        Vector3 target;Quaternion rotation;Animator[] animators;Transform talkHead;float talkAngle=45,talkLevel,talkUntil;NativeGuestExpression expression;
        internal void Expression(JArray weights){expression?.Set(weights);}
        // A player's colours, as the game tints its own avatars (PlayerMaterial.ColorSet): each part in the palette colour
        // the player chose for it (two hex digits a part, SemiFunc.CosmeticType order; two digits alone for all of it).
        // Nothing said (a 2.17 client) is the game's own default, the first colour, as the stock game gives one who has none.
        sealed class Tint{internal Renderer renderer;internal int part;internal PlayerMaterial.TintType type;internal bool fresnel;internal Material own;}
        Tint[] tints=Array.Empty<Tint>();string colours;bool paintedGreen;Color? painted;static int tintsReported;
        static readonly int AlbedoId=Shader.PropertyToID("_AlbedoColor"),EmissionId=Shader.PropertyToID("_EmissionColor"),FresnelId=Shader.PropertyToID("_FresnelColor");
        static readonly AccessTools.FieldRef<MetaManager,int[]> Equipped=AccessTools.FieldRefAccess<MetaManager,int[]>("colorsEquipped");
        internal static string ColourCode()
        {
            try
            {
                var meta=MetaManager.instance;var chosen=meta?Equipped(meta):null;int count=meta&&meta.colors!=null?meta.colors.Count:0;
                if(chosen==null||chosen.Length==0||count==0)return null;
                int Index(int i)=>i<0||i>=count||i>255?0:i;
                bool same=chosen.All(c=>Index(c)==Index(chosen[0]));
                var code=new System.Text.StringBuilder();foreach(var c in same?chosen.Take(1):chosen)code.Append(Index(c).ToString("x2"));
                return code.ToString();
            }
            catch(Exception){return null;}
        }
        internal void Colours(string code)
        {
            // Guests and their batched copies share these private materials. A
            // costume change must repaint even if the palette code stayed the same.
            bool green = preset == GrinchPaint.Preset && outfit.Length != 0;
            code ??= "";
            // (Дед Мороз and Снегурочка are white under their clothes, whatever colour their wearer has.)
            Color? paint = green ? GrinchPaint.Green : HostSuits.Guests(preset) && outfit.Length != 0 ? HostFrost.Enamel : (Color?)null;
            if (paintedGreen == green && painted == paint && code == colours) return;
            var palette = MetaManager.instance ? MetaManager.instance.colors : null;
            if (paint == null && (palette == null || palette.Count == 0)) return;
            colours = code;
            paintedGreen = green; painted = paint;
            int Index(int part){try{int at=code.Length==2?0:part*2;if(at+2>code.Length)return 0;int i=Convert.ToInt32(code.Substring(at,2),16);return i<palette.Count?i:0;}catch(Exception){return 0;}}
            foreach(var t in tints)
            {
                if (!t.renderer || !t.renderer.sharedMaterial) continue;
                var c = paint ?? default;
                if (paint == null)
                {
                    var semi = palette[Index(t.part)];
                    if (!semi) continue;
                    c = semi.color;
                }
                if (!t.own) t.own = new Material(t.renderer.sharedMaterial);
                if (t.renderer.sharedMaterial != t.own) t.renderer.sharedMaterial = t.own;
                if(t.type!=PlayerMaterial.TintType.Emission)t.own.SetColor(AlbedoId,new Color(c.r,c.g,c.b,t.own.GetColor(AlbedoId).a));
                if(t.type!=PlayerMaterial.TintType.Albedo)t.own.SetColor(EmissionId,new Color(c.r,c.g,c.b,t.own.GetColor(EmissionId).a));
                if(t.fresnel)t.own.SetColor(FresnelId,c);
            }
        }
        void OnDestroy(){grabber?.Dispose();foreach(var t in tints)if(t.own)Destroy(t.own);}
        internal bool Valid=>this&&rig;
        /// The mouth open for a moment without a word (a drink poured into it).
        internal void Gape(float seconds){gapeUntil=Time.unscaledTime+seconds;}float gapeUntil;
        /// Where the mouth is: under the eyes, on the front of the head, whichever way that is held.
        internal Vector3 Mouth{get{var f=Quaternion.Euler(Mathf.Clamp(shownPitch*.8f,-75,60),viewYaw,0)*Vector3.forward;return pose.Head-transform.up*.10f+f*.15f;}}
        /// How far down this guest looks, as it is drawn (degrees).
        internal float LookPitch=>shownPitch;
        internal void Talk(float level){talkLevel=level;talkUntil=Time.unscaledTime+.25f;}
        // A remote speaker can report zero between packets. Keep a small
        // opening through brief gaps without extending the speaking indicator.
        const float JawFade = .36f;
        float jawRemaining, jawSampleTime, jawDeadline, jawPeak;
        // Only a sustained voice earns a longer release. Keep the lips just
        // apart through a missing burst without holding the last vowel pose.
        const float SpeechGapLimit = 1.6f;
        float lastVoiced, voicedTime, gapOpening, gapUntil;
        internal void RemoteSpeech(float level,bool muted)
        {
            Talk(muted?0:level);
            if(muted) { jawRemaining=jawPeak=voicedTime=gapOpening=gapUntil=0; return; }
            if(level<=.005f)return;
            float now=Time.unscaledTime;
            float interval=now-lastVoiced;
            voicedTime=interval>.18f?0:Mathf.Min(.2f,voicedTime+Mathf.Min(interval,.05f));
            if(voicedTime>=.2f)
            {
                gapOpening=Mathf.Min(.028f,Mathf.Max(level,now<gapUntil?gapOpening:0));
                gapUntil=now+SpeechGapLimit;
            }
            lastVoiced=now;
            jawPeak=Mathf.Min(.08f,Mathf.Max(level,JawTail(now)-.32f*Time.unscaledDeltaTime));
            jawRemaining=JawFade;
            jawSampleTime=now;
            jawDeadline=now+.75f;
        }
        float JawTail(float now)
        {
            if(jawRemaining<=0 || now>=jawDeadline)return 0;
            // A stalled frame is not a sequence of silent voice samples.
            // Limit its contribution, but bound the total hold in real time.
            jawRemaining=Mathf.Max(0,jawRemaining-Mathf.Clamp(now-jawSampleTime,0,.05f));
            jawSampleTime=now;
            return jawPeak*Mathf.Clamp01(jawRemaining/.20f);
        }
        float JawLevel()
        {
            float now=Time.unscaledTime;
            float gap=gapOpening*Mathf.Clamp01((gapUntil-now)/.35f);
            return Mathf.Max(gap,Mathf.Max(JawTail(now),now<talkUntil?talkLevel:0));
        }
        // What a guest is drawn from: the game's own avatar as it ships (Resources "PlayerAvatar"), not this player's own
        // avatar as it is now. The own one carries whatever has been done to it here: the stock game draws it for
        // shadows only on a layer of its own, cosmetics scale parts of it to nothing, other mods hide its meshes; a
        // guest copied from it at the wrong moment could be drawn as nothing at all. The own avatar is the fallback.
        static GameObject template;static bool templateTried;
        internal static GameObject Template()
        {
            if(template)return template;
            if(!templateTried)
            {
                templateTried=true;
                try
                {
                    var prefab=Resources.Load<GameObject>("PlayerAvatar");var visuals=prefab?prefab.GetComponentInChildren<PlayerAvatarVisuals>(true):null;
                    if(visuals){template=visuals.gameObject;Debug.Log("[Native Cabaret] guests are drawn from the game's own avatar «"+prefab.name+"/"+visuals.name+"»: "+visuals.GetComponentsInChildren<Renderer>(true).Length+" renderers");}
                    else Debug.LogWarning("[Native Cabaret] the game's own avatar was not found ("+(prefab?"no visuals in it":"no Resources PlayerAvatar")+"); guests are drawn from the player's own");
                }
                catch(Exception e){Debug.LogWarning("[Native Cabaret] the game's own avatar could not be read: "+e.Message);}
                if(template)return template;
            }
            return PlayerAvatar.instance&&PlayerAvatar.instance.playerAvatarVisuals?PlayerAvatar.instance.playerAvatarVisuals.gameObject:null;
        }
        internal static NativeGuestView Create(GameObject template)
        {
            var root=new GameObject("Native guest view");root.SetActive(false);
            // Keep the network transform in metres and the animated prefab at its
            // authored scale. Its eyes, wardrobe sockets and grabber all move together.
            var pivot=new GameObject("Guest feet").transform;
            pivot.SetParent(root.transform,false);
            var visual=Object.Instantiate(template,pivot,false);
            // The copy stands on the guest's own spot. Whatever place the original had under its parent came along with it:
            // the stock avatar's picture is put in the world by its own script every frame (just after a level loads it is
            // still at the world's middle, metres from the player it belongs to), and the game's own prefab keeps the place
            // it was made at. Every guest drawn from such a copy stood that far off its spot for as long as it was drawn.
            var off=visual.transform.localPosition;visual.transform.localPosition=Vector3.zero;visual.transform.localRotation=Quaternion.identity;
            if(off.sqrMagnitude>.04f&&reported++<5)Debug.Log("[Native Cabaret] a guest's picture would have stood "+off.magnitude.ToString("F2")+" m off its spot");
            var talk=visual.GetComponent<PlayerAvatarTalkAnimation>();var mouth=talk&&talk.objectToRotate?talk.objectToRotate.transform:null;float angle=talk?talk.rotationMaxAngle:45;
            var face=NativeGuestExpression.Capture(visual.GetComponent<PlayerExpression>());
            // The stock avatar's arms are posed by two of its scripts, which go with the rest below. Left as the copy
            // found them, the left arm stays out in front holding a flashlight that is not there: both arms are put at
            // the stock rest, and the right one is raised as the stock one is while its owner holds something.
            var leftScript=visual.GetComponentInChildren<PlayerAvatarLeftArm>(true);var rightScript=visual.GetComponentInChildren<PlayerAvatarRightArm>(true);
            Transform leftArm=leftScript?leftScript.leftArmTransform:null,rightArm=rightScript?rightScript.rightArmTransform:null;
            if(leftArm)leftArm.localEulerAngles=leftScript.basePose;
            var pose=new NativeGuestPose(visual.GetComponent<PlayerAvatarVisuals>());
            var grabber=new NativeGuestGrabber(visual.transform,rightScript);
            // The parts the game tints with a player's colours (PlayerMaterial: which colour part, albedo or glow, the rim),
            // read before the stock scripts go below.
            var tints=visual.GetComponentsInChildren<PlayerMaterial>(true).Where(m=>m.tintable&&m.GetComponent<Renderer>()).Select(m=>new Tint{renderer=m.GetComponent<Renderer>(),part=(int)m.cosmeticType,type=m.tintType,fresnel=m.tintFresnel}).ToArray();
            if(tintsReported++==0)Debug.Log("[Native Cabaret] a guest takes its colours on "+tints.Length+" parts");
            var arms=AvatarArms.Read(visual);
            PrepareVisual(visual);AvatarArms.Keep(visual,arms);
            var view=root.AddComponent<NativeGuestView>();view.device=EveningDeviceGuest.For(template,visual.transform);view.tints=tints;view.expression=face;view.talkHead=mouth;view.talkAngle=angle;view.rig=visual.transform;view.animators=visual.GetComponentsInChildren<Animator>(true);
            // An operator out of sight is switched off. Switched on again, an animator takes the pose it finds for the normal one:
            // whoever had vanished crouching or falling came back without a waist and with a flat chest, and stayed so.
            foreach(var a in view.animators){a.enabled=true;a.fireEvents=false;a.keepAnimatorStateOnDisable=true;}
            view.pose=pose;view.grabber=grabber;view.pivot=pivot;
            view.ArmsAtRest=leftArm&&rightArm;
            view.leftArm=leftArm;view.leftRest=leftArm?leftArm.localRotation:Quaternion.identity;
            // (2.30) For the seated pose: the part that rests on a seat (the stock rig's own name).
            view.sitParts=visual.GetComponentsInChildren<Renderer>(true).Where(r=>r.name=="mesh_body_bot").ToArray();
            visual.SetActive(true);root.SetActive(true);
            var shown=visual.GetComponentsInChildren<Renderer>(false);if(shown.Length<5&&reported++<5)Debug.LogWarning("[Native Cabaret] a guest drawn from «"+template.name+"» shows only "+shown.Length+" renderers");
            return view;
        }
        // Both the network guest and the isolated fitting room clone a stock visual under an inactive parent.
        internal static void PrepareVisual(GameObject visual)
        {
            foreach(var m in visual.GetComponentsInChildren<MonoBehaviour>(true))Object.DestroyImmediate(m);
            foreach(var j in visual.GetComponentsInChildren<Joint>(true))Object.DestroyImmediate(j);
            foreach(var c in visual.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);
            foreach(var r in visual.GetComponentsInChildren<Rigidbody>(true))Object.DestroyImmediate(r);
            foreach(var r in visual.GetComponentsInChildren<Renderer>(true)){r.enabled=r is not LineRenderer;r.forceRenderingOff=false;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;r.gameObject.layer=0;}
            foreach(var t in visual.GetComponentsInChildren<Transform>(true))if(t.name.StartsWith("Christmas wardrobe • ")){t.gameObject.SetActive(false);Object.Destroy(t.gameObject);}
        }
        static int reported;bool placed;
        internal DjBeat MusicBeat;
        Transform rig;int preset=-1;float outfitRetry;GameObject[] outfit=Array.Empty<GameObject>();
        Transform pivot;
        internal Transform DoorVisual => pivot;
        bool shownInside;
        /// Inside the library, as last drawn (Places.DoorGuests asks it every frame somebody looks).
        internal bool InsideNow => shownInside;
        /// The frame they were last drawn in small (MiniatureGuests.cs): what stops when nobody looks goes on for that.
        internal int SmallAt=-9;
        static int bodyPart=-1,headPart=-1;
        /// The palette colour of a guest's body or head, out of the colours their client said.
        internal static int ColourAt(string code,bool head)
        {
            if(string.IsNullOrEmpty(code)||code.Length<2)return 0;
            if(bodyPart<0&&Guest(out var any))
                foreach(var t in any.tints)if(t.renderer){if(headPart<0&&t.renderer.name.IndexOf("head",StringComparison.OrdinalIgnoreCase)>=0)headPart=t.part;if(bodyPart<0&&t.renderer.name.IndexOf("body",StringComparison.OrdinalIgnoreCase)>=0)bodyPart=t.part;}
            int at=code.Length==2?0:2*Mathf.Max(0,head?headPart:bodyPart);if(at+2>code.Length)at=0;
            return int.TryParse(code.Substring(at,2),System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out int i)?i:0;
        }
        static bool Guest(out NativeGuestView any){any=null;var all=NativeCabaretClient.Guests;if(all!=null)foreach(var g in all.Values)if(g&&g.tints.Length>0){any=g;return true;}return false;}

        // The displayed feet can lead or trail a snapshot. Resolve the short
        // stride at the sill in both directions, including extrapolated entry.
        internal bool ShownInside(bool inside, Vector3 sill)
        {
            var p=transform.position-sill;
            if(Mathf.Abs(p.x)<=MoonDoor.Width&&Mathf.Abs(p.z)<.6f&&Mathf.Abs(p.y)<1)
            {
                // Set's target can already include extrapolation. Afoot
                // retains the original sample that carried the room flag.
                var sample=afoot&&motion.Deck<0?motion.Sent:target;
                if(p.z<0)inside=false;
                else if(sample.z<sill.z && (shownInside || pace.z>0 && MoonDoor.Enters(sample,transform.position,sill)))
                    inside=true;
            }
            return shownInside=inside;
        }
        internal float VisualScale => pivot.localScale.y;
        NativeGuestPose pose;
        NativeGuestGrabber grabber;
        EveningDeviceGuest device;
        NativeAttention attention;
        int actor,prop=-1;
        float viewYaw,viewPitch,shownPitch;bool pitchShown;
        Vector3 pace;
        bool lowPose,flying;
        /// Sitting, riding or fallen: what hangs loose is gathered in.
        internal bool Gathered{get;private set;}
        internal int Actor=>actor;
        internal int Preset=>preset;
        /// Something in the right hand, or held by its beam (HostFrost.cs: the staff and the muff give way to it).
        internal bool HandBusy=>handBusy||Time.frameCount-festiveGripFrame<=2;bool handBusy;
        // (2.30) Seated on a chair, a bench or a log: the stock crouch the seated were drawn in hung 0.36 m over the seat (the
        // body's bottom 0.28 m up, the legs down behind it). Now the body is set down until its bottom (mesh_body_bot) is
        // on the seat's surface, measured from the furniture's meshes (VenueModel.SeatSurface); the short legs go under it.
        // It sits a little forward of the seat's mark, clear of the backrest, turned the way the seat faces whatever way
        // the sitter looks, and eases in and out in a quarter of a second. (Folding the legs forward was tried: the stock
        // rig's leg meshes do not follow its hip bones' turn.)
        internal Renderer[] sitParts;bool sitting;Vector3 sitAt;Quaternion sitFacing;float sitSurface,sitBlend;
        internal void Seat(bool on,Vector3 at=default,Quaternion facing=default,float surface=0){sitting=on&&sitParts!=null&&sitParts.Length>0;if(on){sitAt=at;sitFacing=facing;sitSurface=surface;}}
        /// How far the seated pose lowers the body below the stock crouch (measured on the last seated guest; 0 until then).
        internal static float SeatedDrop;
        /// The same for the sitter's own view: their eye comes down with the body the others see (0.36 m, measured on the
        /// stand: the crouched root 0.095 m over a chair's seat, set down to 0.262 m under it).
        internal const float OwnSeatedDrop=.357f;
        internal bool ArmsAtRest{get;private set;}
        Transform leftArm;Quaternion leftRest;
        /// The left arm raised with something in it (a call's bell, CallSignal): 0 it hangs, 1 it is up; `wag`: degrees to and fro. Where the
        /// hand is then and which way its thing points (up: away from the shoulder). No stock pose uses this arm, so nothing else turns it.
        internal bool RaiseLeft(float up,float wag,out Vector3 hand,out Quaternion turn)
        {
            hand=transform.position;turn=transform.rotation;if(!leftArm||!leftArm.parent)return false;
            var body=transform.rotation;leftArm.rotation=body*Quaternion.Euler(-150*up+wag*Mathf.Min(1,up*2),0,-13*up)*Quaternion.Inverse(body)*(leftArm.parent.rotation*leftRest);
            // (the bone lies along the arm, its own +z, half a metre long; measured in the game, the mesh under it is turned)
            hand=leftArm.TransformPoint(0,0,.505f);turn=Quaternion.LookRotation(transform.forward,leftArm.forward);if(up<=0)leftArm.localRotation=leftRest;return true;
        }
        internal void Look(int id,JObject row,NativeAttention nearby,ulong tick)
        {
            actor=id;
            attention=nearby;
            flying=(bool?)row["role"]?["flying"]==true;
            viewPitch=Mathf.Clamp(NativeCabaretClient.LookOf(row),-90,90);
            prop=(int?)row["grab"]??-1;
            Gear((bool?)row["brass_gear"]==true&&PrisonRobe.On(row)==0);
            pose.Hop((ulong?)row["crawl_impulse"]??0,tick);
        }
        bool geared;int gearedOver=-2;Transform hip;
        void Gear(bool has){if(has==geared&&(!has||preset==gearedOver)||!rig)return;geared=has;gearedOver=preset;if(!hip)hip=rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==HourGear.Socket);HourGear.Wear(hip,has,CabaretPlugin.Active?.Wardrobe?.Hip(preset)??HourGear.Bare,false);}
        internal bool TryGrip(out Vector3 grip)=>NativeProps.TryGrip(actor,prop,out grip);
        /// The eyes shut for a moment at a bang near by.
        internal void Blink(float seconds)=>expression?.Flinch(Time.unscaledTime+seconds);
        internal bool Speaking=>Time.unscaledTime<talkUntil&&talkLevel>.005f;
        internal Vector3 Head=>pose.Head;
        internal Vector3 HeadPivot=>pose.HeadPivot;
        /// The way up for this guest's body (the library has two).
        internal Vector3 BodyUp=>flying||sitting||fallen?Vector3.up:LibraryGravity.Frame(transform.position)*Vector3.up;
        readonly GuestCrown crown=new GuestCrown();
        /// Over the top of the costume, steady over the body (GuestCrown.cs): where the name stands.
        internal Vector3 Crown=>crown.Over(new GuestCrown.Body{rig=rig,pose=pose,jaw=talkHead,hat=Headwear,costume=preset,dressed=preset<=0||outfit.Length>0,scale=VisualScale,
            stance=fallen?3:crawl?2:lowPose?1:0,feet=fallen?middleShown+Vector3.up*followAt.y:transform.position,up=BodyUp});
        int festiveGripFrame=-10;
        /// Where the right hand is, whatever it does.
        internal Vector3 GripAt=>grabber.Grip;
        /// The same for somebody who holds a thing there: the arm comes up for it, and the hand counts as busy.
        internal Vector3 FestiveGrip()
        {
            festiveGripFrame=Time.frameCount;
            return grabber.Grip;
        }
        internal readonly List<MeshRenderer> Headwear = new();
        internal void Costume(int selected)
        {
            selected = ChristmasWardrobe.GuestPreset(selected);
            if (selected == preset && (selected == 0 || outfit.Length > 0 || Time.unscaledTime < outfitRetry)) return;
            outfitRetry = Time.unscaledTime + 1;
            foreach (var part in outfit) if (part) { part.SetActive(false); Object.Destroy(part); }
            outfit = Array.Empty<GameObject>();
            Headwear.Clear();
            preset = selected;
            if (selected != 0)
                outfit = CabaretPlugin.Active?.Wardrobe?.AttachGuest(selected, rig) ?? Array.Empty<GameObject>();
            // The wardrobe quest also photographs guests without a network row.
            if (painted != null || selected == GrinchPaint.Preset || HostSuits.Guests(selected)) Colours(colours);
            if (selected == 0) return;
            // Cache the hat and its moving details once per costume change.
            foreach (var part in outfit)
                if (part.transform.parent.name == "Cosmetic Parent - Head Top")
                    part.GetComponentsInChildren(true, Headwear);
            FineryKin.Hats(outfit, Headwear);
        }
        bool wasFallen,wasAir,wasSliding,animSprinting,animTumbling,fallen,serverTurn,predicted,turnsSent;float roll,turnedAt=-1,fallenAt,followLerp,stillUntil;Vector3 rollAxis=Vector3.right,whirl,middle,middleShown;
        Quaternion turned=Quaternion.identity,turn=Quaternion.identity,body=Quaternion.identity;
        // A player who is down is drawn as the stock game draws one (PlayerAvatarVisuals while PlayerTumble is down): the
        // picture stands at the tumbling body's follow point and is turned with the body. A server that says how the body
        // is turned (spin) and how fast it turns (whirl, five times a second) has it turned as it is there, carried on
        // between the two by the turning; the picture used to be turned about its feet and rolled through the floor.
        // The follow point is read off the stock tumble of the player's own avatar (the game's "Player Tumble", a prefab of
        // its own: the Resources avatar has none); 0.45 m below the middle of the body, unturned, as the game ships it.
        static Vector3 followAt=new Vector3(0,-.45f,0);static Quaternion followTurn=Quaternion.identity;static bool followRead;
        static Vector3 FollowAt{get{Follow();return followAt;}}static Quaternion FollowTurn{get{Follow();return followTurn;}}
        static void Follow()
        {
            if(followRead||!PlayerAvatar.instance)return;followRead=true;
            try{var tumble=AccessTools.Field(typeof(PlayerAvatar),"tumble").GetValue(PlayerAvatar.instance) as PlayerTumble;if(tumble&&tumble.followPosition){var body=tumble.transform;followAt=Quaternion.Inverse(body.rotation)*(tumble.followPosition.position-body.position);followTurn=Quaternion.Inverse(body.rotation)*tumble.followPosition.rotation;Debug.Log("[Native Cabaret] a guest who is down is drawn at the stock tumble's follow point "+followAt.ToString("F3")+", turned "+followTurn.eulerAngles.ToString("F1"));}}
            catch(Exception e){Debug.LogWarning("[Native Cabaret] the stock tumble's follow point could not be read: "+e.Message);}
        }
        internal void Turned(JArray spin,JArray turning,bool sent)
        {
            // (From a server that sends them they come with the state, up to a fifth of a second after the fall itself.)
            turnsSent=sent;
            if(spin==null||turning==null||turning.Count!=3){if(!sent)serverTurn=false;return;}
            var w=new Vector3((float)turning[0],(float)turning[1],(float)turning[2]);
            if(!NativeCabaretClient.TrySpin(spin,out var q)||float.IsNaN(w.x+w.y+w.z)||float.IsInfinity(w.x+w.y+w.z)){serverTurn=false;return;}
            // A new word from the server (the same one stays in the state until the next).
            if(!serverTurn||predicted||turnedAt<0||Quaternion.Dot(q,turned)<.999999f||w!=whirl){turned=q;whirl=w;turnedAt=Time.unscaledTime;}
            serverTurn=true;predicted=false;
        }
        // The stock impact holds both players' pictures still for a moment (their animators stop: hurtFreeze).
        internal void Freeze(float time){stillUntil=Time.unscaledTime+time;}
        internal void Set(Vector3 pos,float yaw,Vector3 velocity,string name,bool seated,bool down=false,bool carried=false,bool anchored=false)
        {
            var axes=down||flying||carried?Quaternion.identity:LibraryGravity.Frame(pos);
            gameObject.name="Native guest • "+name;fallen=down;target=pos;rotation=axes*Quaternion.Euler(0,yaw,0);
            viewYaw=yaw;lowPose=seated;Gathered=down||carried;this.pace=carried?Vector3.zero:velocity;
            if(anchored)transform.position=target;
            // A guest just come in, or put somewhere else by the server (a quest room, the hall, the train), is there at
            // once. Eased there (LateUpdate) it flew in from the world's middle, where its picture is made, or streaked
            // across the estate from where it was: a fifth of a second, seen by everybody at every arrival.
            if(!placed||(transform.position-pos).sqrMagnitude>9f){transform.position=pos;transform.rotation=rotation;placed=true;middleShown=pos;}
            velocity=Quaternion.Inverse(axes)*velocity;
            float pace=carried?0:new Vector2(velocity.x,velocity.z).magnitude;bool air=!carried&&!seated&&!fallen&&InAir(velocity.y),sliding=seated&&!carried&&pace>2.6f;
            if(fallen)
            {
                if(!wasFallen)
                {
                    roll=0;rollAxis=Vector3.right;fallenAt=Time.unscaledTime;followLerp=0;body=rotation;middleShown=pos;
                    // Until the server's word comes: the body goes down as the server throws it, upright and facing the way
                    // the player looked, turning over the way it goes at twice its pace.
                    if(turnsSent&&!serverTurn){turned=rotation;whirl=Vector3.Cross(Vector3.up,new Vector3(velocity.x,0,velocity.z))*2;turnedAt=Time.unscaledTime;serverTurn=predicted=true;}
                }
                middle=pos;
                if(serverTurn){float age=Mathf.Clamp(Time.unscaledTime-turnedAt,0,.35f),w=whirl.magnitude;turn=w>1e-4f?Quaternion.AngleAxis(w*age*Mathf.Rad2Deg,whirl/w)*turned:turned;}
                else
                {
                    // A server that does not say how the body is turned: it goes over the way it travels, and lies down.
                    if(pace>.3f)rollAxis=Vector3.Cross(Vector3.up,new Vector3(velocity.x,0,velocity.z).normalized);
                    roll=pace>.3f?roll+pace/.25f*Mathf.Rad2Deg*Time.unscaledDeltaTime:Mathf.MoveTowardsAngle(roll,Mathf.Round((roll-90)/360f)*360f+90,360*Time.unscaledDeltaTime);
                    turn=Quaternion.AngleAxis(roll,rollAxis)*rotation;
                }
                target=pos+turn*FollowAt;rotation=turn*FollowTurn;
            }
            // The stock avatar's own animator, set as PlayerAvatarVisuals sets it: a guest runs, slides, jumps, falls and
            // tumbles as a player of the stock game is seen to. Down, the tumble starts once the run is over, and its
            // moving loop plays while the body moves or turns faster than one, at half that speed (from a half to 1.25).
            float spinning=fallen?(serverTurn?whirl.magnitude:pace/.25f):0;bool moving=fallen&&(velocity.magnitude>1f||spinning>1f);
            bool impulse=fallen&&!animSprinting&&!animTumbling;if(impulse)animTumbling=true;if(!fallen)animTumbling=false;
            bool sprinting=pace>3.2f&&!seated&&!fallen&&!carried&&!animTumbling;
            float speed=Time.unscaledTime<stillUntil?0:moving?Mathf.Clamp(Mathf.Max(velocity.magnitude,spinning)*.5f,.5f,1.25f):1;
            foreach(var a in animators)
            {
                if(!a)continue;
                a.SetBool("Grabbing",prop>=0&&!fallen);
                a.SetBool("Turning",!fallen&&!carried&&!air&&pace<=.15f&&Mathf.Abs(Mathf.DeltaAngle((Quaternion.Inverse(axes)*transform.rotation).eulerAngles.y,yaw))>2f);
                if(sprinting&&!animSprinting&&!wasSliding)a.SetTrigger("SprintingImpulse");
                a.SetBool("Moving",pace>.15f&&!fallen&&!air);a.SetBool("Crouching",seated||fallen);a.SetBool("Crawling",fallen||crawl);a.SetBool("Sprinting",sprinting);
                a.SetBool("Sliding",sliding);if(sliding&&!wasSliding)a.SetTrigger("SlidingImpulse");
                a.SetBool("Jumping",air);a.SetBool("Falling",air&&(afoot?motion.Rise<-.5f:velocity.y<-1.2f));if(air&&!wasAir)a.SetTrigger(afoot?motion.Leapt?"JumpingImpulse":"FallingImpulse":velocity.y>0?"JumpingImpulse":"FallingImpulse");
                a.SetBool("Tumbling",fallen);a.SetBool("TumblingMove",moving);if(impulse)a.SetTrigger("TumblingImpulse");
                a.speed=speed;
            }
            wasAir=air;wasSliding=sliding;animSprinting=sprinting;wasFallen=fallen;if(!fallen)serverTurn=predicted=false;
            if(Vector3.Distance(transform.position,target)>2){transform.SetPositionAndRotation(target,rotation);middleShown=middle;body=turn;}
            // Spawns, direct placements and server warps can be seen before LateUpdate.
        }
        void LateUpdate()
        {
            expression?.Apply();if(talkHead)NativeVoicePresentation.Animate(talkHead,talkAngle,Mathf.Max(JawLevel(),Time.unscaledTime<gapeUntil?.085f:0));
            float dt=Time.unscaledDeltaTime;
            MoveRoot(dt);
            if(actor<=0)return; // Static portraits have no player or attention targets.
            bool held=TryGrip(out var grip);
            // (2.34.24) The stock remote camera (PlayerLocalCamera.Update): eased toward each sample at 20 a second.
            if(!pitchShown){shownPitch=viewPitch;pitchShown=true;}else shownPitch=Mathf.Lerp(shownPitch,viewPitch,Mathf.Clamp01(20*dt));
            pose.Apply(actor,viewYaw,shownPitch,pace,lowPose,crawl,fallen,wasAir,held,grip,attention,Time.unscaledTime<stillUntil?0:dt);
            bool device=this.device!=null&&!held&&!crawl&&!fallen&&!Gathered&&EveningDeviceGuest.Holds(actor);grabber.Map=device?shownPitch:(float?)null;handBusy=held||device;
            grabber.Draw(held?prop:-1,grip,Head,LibraryGravity.Frame(transform.position)*Quaternion.Euler(shownPitch,viewYaw,0)*Vector3.forward,Time.frameCount-festiveGripFrame<=1,dt,VisualScale);this.device?.Draw(device,dt);
        }
        void MoveRoot(float dt)
        {
            if(fallen)
            {
                // The body as the server has it, eased over the network's steps; the picture at its follow point, and turned
                // after it as the stock picture is: not at all for the first tenth of a second, then at up to fifty a second,
                // reached in half a second (visualTumbleFollowLerp).
                middleShown=Vector3.Lerp(middleShown,middle,1-Mathf.Exp(-25*dt));body=Quaternion.Slerp(body,turn,1-Mathf.Exp(-25*dt));
                if(Time.unscaledTime-fallenAt>.1f){float rate=Mathf.Lerp(0,50,followLerp);followLerp=Mathf.Clamp01(followLerp+2*dt);transform.rotation=Quaternion.Lerp(transform.rotation,body*FollowTurn,Mathf.Clamp01(rate*dt));}
                transform.position=middleShown+body*FollowAt;
                carried=false;
                return;
            }
            if(afoot)
            {
                var at=World(motion.Deck,motion.Now());
                // Just on their feet (got up, got off): from where they were drawn. Put somewhere by Set (come in, sent elsewhere): there.
                if(!carried)offset=transform.position-at;else if((transform.position-shown).sqrMagnitude>1e-6f)offset=Vector3.zero;
                offset*=Mathf.Exp(-dt/Fade);if(offset.sqrMagnitude>4)offset=Vector3.zero;
                transform.position=shown=at+offset;carried=true;
            }
            else{carried=false;transform.position=Vector3.Lerp(transform.position,target,1-Mathf.Exp(-18*dt));}
            var axes=flying||sitting?Quaternion.identity:LibraryGravity.Frame(transform.position);
            if(axes.x!=0)
            {
                // The view and the soles agree about down even midway
                // through the turn. Only heading is smoothed.
                var local=Quaternion.Inverse(axes)*transform.rotation;
                float yaw=Mathf.LerpAngle(local.eulerAngles.y,viewYaw,1-Mathf.Exp(-18*dt));
                transform.rotation=axes*Quaternion.Euler(0,yaw,0);
            }
            else transform.rotation=Quaternion.Slerp(transform.rotation,sitting?sitFacing:rotation,1-Mathf.Exp(-18*dt));
            // Use the interpolated pose, before measuring the seat or aiming the eyes.
            sitBlend=Mathf.MoveTowards(sitBlend,sitting?1:0,dt*4f);
            if(sitBlend>0)
            {
                float k=Mathf.SmoothStep(0,1,sitBlend);
                if(sitting)
                {
                    float lowest=float.MaxValue;foreach(var r in sitParts)if(r&&r.enabled)lowest=Mathf.Min(lowest,r.bounds.min.y);
                    if(lowest<float.MaxValue)
                    {
                        float drop=lowest-sitSurface;SeatedDrop=drop;
                        var seated=new Vector3(sitAt.x,transform.position.y-drop,sitAt.z);
                        transform.position=Vector3.Lerp(transform.position,seated,k);
                    }
                }
            }
        }
        // On foot (2.18): where and how is NativeGuestMotion's; here the step from where the old word had got to is faded
        // out (60 ms), and the ground is looked for among this client's colliders.
        bool afoot,carried;Vector3 offset,shown;float airFor;
        const float Fade=.06f;
        NativeGuestMotion motionOf;
        NativeGuestMotion motion=>motionOf??=new NativeGuestMotion{Ground=GroundUnder,Age=NativeProps.Age,Frame=LibraryGravity.Frame,TickHz=NativeCabaretClient.TickHz};
        // The stock avatar goes into its jump at the leap, and into its fall a quarter of a second after the ground is gone.
        bool InAir(float rise)
        {
            if(!afoot){airFor=0;return Mathf.Abs(rise)>1.2f;}
            airFor=motion.Air?airFor+Time.unscaledDeltaTime:0;
            return motion.Air&&(motion.Leapt||airFor>.25f);
        }
        static readonly RaycastHit[] under=new RaycastHit[16];
        static bool GroundUnder(int deck,Vector3 from,Vector3 up,float length,out float distance,out Vector3 normal)
        {
            distance=length;normal=up;var rb=deck>=0?ExcursionTrain.DeckBody(deck):null;var turn=rb?rb.transform.rotation:Quaternion.identity;
            if(rb){from=rb.transform.position+turn*from;up=turn*up;}
            int n=Physics.RaycastNonAlloc(from,-up,under,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            var own=PlayerController.instance?PlayerController.instance.transform:null;var avatar=PlayerAvatar.instance?PlayerAvatar.instance.transform:null;bool found=false;
            for(int i=0;i<n;i++)
            {
                if(under[i].distance>=distance)continue;
                var c=under[i].collider;var t=c.transform;
                // Not a player's body, nor a thing in somebody's hands.
                if(own&&t.IsChildOf(own)||avatar&&t.IsChildOf(avatar)||!NativeProps.SupportsJump(c)||c.GetComponentInParent<NativeGuestView>())continue;
                found=true;distance=under[i].distance;normal=under[i].normal;
            }
            if(found&&rb)normal=Quaternion.Inverse(turn)*normal;
            return found;
        }
        // (2.25) The stock check of room to stand (PlayerCollisionStand: a capsule of radius 0.19, 0.10-1.80 m over the feet),
        // made here for somebody else as the stock game makes it for its own player and sends the Crawling it gives; five
        // times a second, as the stock crawl trigger looks.
        bool crawl;float crawlLooked;static readonly Collider[] headroom=new Collider[8];
        internal bool Crawling=>crawl; // (2.41) read by SnowPrints: a crawler leaves knee grooves, not footprints
        internal void Crawl(bool active)=>crawl=active;
        internal void Crawl(bool crouched,Vector3 feet)
        {
            if(!crouched){crawl=false;return;}
            if(Time.unscaledTime-crawlLooked<.2f)return;
            crawlLooked=Time.unscaledTime;crawl=false;
            var up=LibraryGravity.Frame(feet)*Vector3.up;
            int n=Physics.OverlapCapsuleNonAlloc(feet+up*.29f,feet+up*1.61f,.19f,headroom,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            var own=PlayerController.instance?PlayerController.instance.transform:null;
            for(int i=0;i<n;i++){var c=headroom[i];if(!c||c.GetComponentInParent<NativeGuestView>()||own&&c.transform.IsChildOf(own)||PlayerAvatar.instance&&c.transform.IsChildOf(PlayerAvatar.instance.transform))continue;crawl=true;break;}
        }
        internal void Afoot(bool on,Vector3 at,Vector3 speed,ulong tick)
        {
            if(!on){afoot=false;motion.Stop();return;}
            if(!afoot)motion.Stop();
            var was=afoot?World(motion.Deck,motion.Now()):(Vector3?)null;
            // (2.25) In one of the express's carriages: carried on in the carriage's own frame (where in it the world has
            // them, at the express's place in the same word) and drawn on the carriage as drawn. Carried on in the
            // estate's frame they were drawn where the carriage had gone by the word's age, and the carriage as drawn is
            // smoothed on its own clock: a rider standing still slid about in it and stepped at each word.
            int deck=ExcursionTrain.ToDeck(at,speed,out var inDeck,out var overDeck);
            if(deck>=0){at=inDeck;speed=overDeck;}
            if(motion.Word(deck,at,speed,tick)&&was is Vector3 w)offset+=w-World(motion.Deck,motion.Now());
            afoot=true;
        }
        static Vector3 World(int deck,Vector3 p){var rb=deck>=0?ExcursionTrain.DeckBody(deck):null;return rb?rb.transform.position+rb.transform.rotation*p:p;}
    }
    [HarmonyPatch]
    internal static class NativeGameHooks
    {
        [HarmonyPatch(typeof(MenuPageMain),"Start"),HarmonyPostfix]static void Menu(MenuPageMain __instance)=>NativeCabaretClient.AddButton(__instance);
        // A token taken off the game's token stack leaves a little flash on the stack. When the whole stack is
        // taken down (leaving the estate: the coin stack, or the game's own one) every token would hang its flash
        // on a stack that is going, and Unity would complain once a token; a stack being taken down is already dark.
        [HarmonyPatch(typeof(CosmeticTokenUIElement),"OnDestroy"),HarmonyPrefix]
        static bool TokenFlash(CosmeticTokenUIElement __instance){var stack=__instance?__instance.transform.parent:null;return !stack||stack.gameObject.activeInHierarchy;}
        // The game's own mute key (B, or whatever it is bound to in the game's settings) flips DataDirector.toggleMute
        // only in a multiplayer game; the native world runs as a single-player one, where the same Update sets the flag
        // back to false every frame: the key did nothing and nobody could mute themselves. Here it toggles as in a
        // multiplayer game; the voice (NativeCabaretVoice) and the game's own HUD mark (ToggleMuteUI) read that flag.
        [HarmonyPatch(typeof(DataDirector),"Update"),HarmonyPrefix]
        static bool NativeMuteKey(ref bool ___toggleMute)
        {
            if(!NativeCabaretClient.Viewing)return true;
            if(SemiFunc.InputDown(InputKey.ToggleMute)){___toggleMute=!___toggleMute;Debug.Log("[Native Cabaret] microphone "+(___toggleMute?"muted":"unmuted")+" by the game's mute key");}
            return false;
        }
        [HarmonyPatch(typeof(PlayerController), "FixedUpdate"), HarmonyPrefix]
        static bool LocalPhysics(ref float ___InputDisableTimer)
        {
            if (!NativeCabaretClient.Viewing || !LevelGenerator.Instance || !LevelGenerator.Instance.Generated)
                return true;

            // The server owns movement, but the stock grabber still waits for this
            // local input lock to expire after loading or closing a menu.
            if (GameDirector.instance && GameDirector.instance.currentState == GameDirector.gameState.Main && ___InputDisableTimer > 0f)
                ___InputDisableTimer = Mathf.Max(0f, ___InputDisableTimer - Time.fixedDeltaTime);
            return false;
        }
        // The landing is shown by the prediction, at the moment it lands. The stock controller would find one of
        // its own a moment later, from the body being carried down, and the thump would be heard twice.
        [HarmonyPatch(typeof(PlayerController),"Update"),HarmonyPrefix]
        static void OwnLanding(ref float ___landCooldown){if(NativeCabaretClient.Viewing&&NativeCabaretClient.StockMovement)___landCooldown=1f;}
        [HarmonyPatch(typeof(PlayerController),"Update"),HarmonyPostfix]
        static void LocalView(PlayerController __instance){if(NativeCabaretClient.Viewing&&LevelGenerator.Instance&&LevelGenerator.Instance.Generated&&__instance.rb)__instance.Kinematic(.2f);}
        [HarmonyPatch(typeof(PlayerTumble),nameof(PlayerTumble.TumbleRequest)),HarmonyPrefix]static bool NativeTumble()=>!NativeCabaretClient.Viewing;
        [HarmonyPatch(typeof(PlayerHealth),nameof(PlayerHealth.Hurt)),HarmonyPrefix]static bool NativeHurt()=>!NativeCabaretClient.Viewing;
        [HarmonyPatch(typeof(PlayerHealth),nameof(PlayerHealth.Death)),HarmonyPrefix]static bool NativeDeath()=>!NativeCabaretClient.Viewing;
        [HarmonyPatch(typeof(PlayerAvatar),nameof(PlayerAvatar.PlayerDeath)),HarmonyPrefix]static bool NativeAvatarDeath()=>!NativeCabaretClient.Viewing;
        [HarmonyPatch(typeof(StatsManager),nameof(StatsManager.SaveGame)),HarmonyPrefix]static bool Save()=>!NativeCabaretClient.ProtectSaves;
        [HarmonyPatch(typeof(RunManager),nameof(RunManager.LeaveToMainMenu)),HarmonyPrefix]
        static bool Leave(ref IEnumerator __result){if(!NativeCabaretClient.LeaveRequested())return true;__result=Empty();return false;}
        static IEnumerator Empty(){yield break;}
        [HarmonyPatch(typeof(CabaretLevel),"get_Host"),HarmonyPrefix]static bool Host(ref bool __result){if(!NativeCabaretClient.Active)return true;__result=false;return false;}
        [HarmonyPatch(typeof(Room),nameof(Room.SetCustomProperties)),HarmonyPrefix]static bool Properties(Room __instance,Props __0,Props __1,ref bool __result){if(!NativeCabaretClient.Active||!ReferenceEquals(__instance,NativeCabaretClient.Client.CurrentRoom))return true;__result=NativeCabaretClient.Change(__0,__1);return false;}
    }
}
