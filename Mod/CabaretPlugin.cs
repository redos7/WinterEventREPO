using System;
using System.Collections;
using System.Linq;
using BepInEx;
using HarmonyLib;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;
using Properties = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    [BepInPlugin("winterevent.starlightcabaret", "Starlight Cabaret", "2.38.1")]
    public sealed class CabaretPlugin : BaseUnityPlugin
    {
        const string Prefix="StarlightCabaret.v1.";
        internal static readonly Vector3 Origin=new Vector3(0,0,-68);
        internal static CabaretPlugin Active;
        Harmony patches;
        ConfigEntry<KeyCode> use, catPlay, desk;
        internal static bool Inside=>Active!=null&&Active.inside;
        /// The mod's keys count here: in the event, nowhere else in the game.
        internal static bool TakesKeys=>Inside;
        internal static (string use,string play,string desk) KeyNames=>Active==null?("E","H","K"):(Active.use.Value.ToString(),Active.catPlay.Value.ToString(),Active.desk.Value.ToString());
        internal static KeyCode DeskKey=>Active!=null&&Active.desk!=null?Active.desk.Value:KeyCode.K;
        /// What to press, in words, for a line that names the use key.
        internal static string UseName=>Pad.Say(UseKey.ToString(),PadKey.Use);
        internal static KeyCode UseKey=>Active!=null&&Active.use!=null?Active.use.Value:KeyCode.E;
        MidnightPost post;
        EstateLife estate;
        CandlelightEncore encore;
        WinterglassLine line;
        VenueModel hall;
        CabaretSeats chairs;
        ExcursionTrain train;
        internal EventFoley Foley;
        internal ChristmasWardrobe Wardrobe;
        internal bool Seated(PlayerAvatar avatar)
        {
            int id=NativeCabaretClient.Active&&avatar==PlayerAvatar.instance?CabaretNetwork.Actor:Online && avatar.photonView && avatar.photonView.Owner!=null?avatar.photonView.Owner.ActorNumber:1;
            return Places.OnSpecial(id) || chairs!=null && chairs.OccupiedBy(id) || train!=null && train.OccupiedBy(id);
        }
        CabaretDrinks drinks;
        FestiveShop festivities;
        bool inside, failed;

        string hint="";
        float nextAction, arrivalHintUntil;
        readonly int[] soloGifts=new int[4];
        Vector3[] giftHomes;
        Quaternion[] giftRotations;
        bool soloShow=true;
        int soloFestival, lastFestival=-1;
        bool Online => CabaretNetwork.Online;
        int Actor => Online ? CabaretNetwork.Actor : 1;
        void Awake()
        {
            use=Config.Bind("Controls","Interact",KeyCode.E,"Interact with the venue, sit in a chair, or stand up.");
            var interactMigrated=Config.Bind("Migration","E interaction default applied",false,"Records the one-time switch from the old G default.");
            if(!interactMigrated.Value)
            {
                if(use.Value==KeyCode.G)use.Value=KeyCode.E;
                interactMigrated.Value=true;
            }
            catPlay=Config.Bind("Controls","Play with cat",KeyCode.H,"Offer yarn to the stall cat or toss a snowball to the sleigh fox with empty hands.");
            desk=Config.Bind("Controls","Role panel",KeyCode.K,"Open and close the panel of your role: the host's, the operator's or the DJ's desk.");
            L.Bind(Config);
            Active=this;gameObject.AddComponent<Pad>();gameObject.AddComponent<EveningDevice>();gameObject.AddComponent<CallSignal>();gameObject.AddComponent<NewYearNight>();gameObject.AddComponent<PadMenu>();NativeCabaretClient.Install(this);patches=new Harmony("winterevent.starlightcabaret.level");LoadTrace.Install(gameObject,patches);HallStaging.Install(gameObject,patches);patches.PatchAll(typeof(CabaretLevel));patches.PatchAll(typeof(CabaretFootfalls));
            patches.PatchAll(typeof(SnowPrints));
            patches.PatchAll(typeof(LibraryGravity));Prison.CalmThumb(patches);
            patches.PatchAll(typeof(StockLibraryGravity));patches.PatchAll(typeof(EveningLevelCaption));
            if(L.Debug)patches.PatchAll(typeof(LocTextWatch));
            patches.PatchAll(typeof(CabaretServerJoin));patches.PatchAll(typeof(NativePropImpacts));patches.PatchAll(typeof(FestiveStockSlots));patches.PatchAll(typeof(BagBarOccupied));patches.PatchAll(typeof(BagFaces));patches.PatchAll(typeof(CabaretSocialMode));
            patches.PatchAll(typeof(CabaretPauseMenu));patches.PatchAll(typeof(CabaretUiAudio));patches.PatchAll(typeof(NativeVoicePresentation));patches.PatchAll(typeof(NativeExpressionSync));
            patches.PatchAll(typeof(ChristmasWardrobe));patches.PatchAll(typeof(CabaretMenuPointer));patches.PatchAll(typeof(CabaretMenuSliderPointer));patches.PatchAll(typeof(CabaretPlatePointer));
            CabaretLevel.Register(RunManager.instance);
            SceneManager.activeSceneChanged+=SceneChanged;
            if(NativeCabaretClient.Enabled)StartCoroutine(MenuAhead());
            Logger.LogInfo(NativeCabaretClient.Enabled?"Starlight Cabaret ready. Use Join Event Server for the native server.":"Starlight Cabaret ready.");
        }
        /// (2.34.40) What the click on Join would otherwise wait for, made while the main menu is up and quiet, a piece a frame.
        IEnumerator MenuAhead()
        {
            var menu=new WaitForSecondsRealtime(.5f);
            while(!MenuManager.instance||!FindFirstObjectByType<MenuPageMain>()){yield return menu;menu.Reset();}
            yield return new WaitForSecondsRealtime(1f);
            yield return FestiveLettering.WarmUp(Treatment.Painted);
            // (Not sooner: at the start the other plugins are still being loaded and want the cores.)
            NativeCabaretClient.HashAhead();
            yield return FestiveLettering.WarmLetters(Treatment.Painted,FestiveLettering.Cased(Treatment.Painted,L.T("Сервер событий")));
            yield return FestiveLettering.WarmLetters(null,L.T("Подключаемся к {0}…"),L.T("Входим в зал…"),L.T("Отмена"),L.T("Повторить"),L.T("Назад"),"0123456789.:");
        }
        void SceneChanged(Scene oldScene,Scene newScene)
        {
            if(inside && Online)
                for(int i=0;i<4;i++)if(ReadGift(i)==-Actor)WriteGift(i,-Actor,0);
            Clear();
        }
        void Clear()
        {
            drinks?.Dispose();drinks=null;festivities=null;
            Wardrobe?.Dispose();Wardrobe=null;
            train?.Release();train=null;chairs?.Release();chairs=null;
            Foley?.Dispose();Foley=null;hall?.Dispose();hall=null;estate=null;post=null;encore=null;line=null;inside=false;failed=false;hint="";soloShow=true;soloFestival=0;lastFestival=-1;
            Array.Clear(soloGifts,0,soloGifts.Length);
            if(staging){HallStaging.Cancel();WorkerTexture.Forget();HallPictures.Forget();HallPixels.Forget();PlacePages.Forget();staging=false;}
        }
        void OnDestroy()
        {
            SceneManager.activeSceneChanged-=SceneChanged;
            patches?.UnpatchSelf();Active=null;
            Clear();
        }
        /// (2.34.19) The hall is complete (or could not be built, or is not being built): the generator may go on.
        internal bool HallReady=>!staging;
        internal bool BuildBegun=>hall!=null||staging||failed;
        bool staging,prepared;
        /// (2.34.19) The hall, built in steps: behind the loading screen they are spread over frames (HallStaging), in
        /// the order the one-frame build always had. The venue's parts first, on an inactive root.
        IEnumerator PrepareVenue(GameObject root)
        {
                    yield return VenueModel.Build(root,made=>hall=made);
                    yield return null;
                    using(LoadTrace.Mark("build "+"MidnightPost")){post=new MidnightPost(hall);encore=new CandlelightEncore(hall);line=new WinterglassLine(hall);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"ExcursionTrain")){train=new ExcursionTrain(hall,Travel);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"TrainVisuals")){HallStaging.Run(root.AddComponent<TrainVisuals>().Bind(train),"train visuals",HallStaging.Rethrow);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"TrainRoute")){root.AddComponent<TrainRoute>().Bind(train,hall);root.AddComponent<RouteSights>().Bind(train,hall);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"CabaretSeats")){chairs=new CabaretSeats(hall,Travel);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"CabaretDrinks")){var made=new CabaretDrinks(hall);drinks=made;HallStaging.Run(made.Fill(),"drinks",HallStaging.Rethrow);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"DrinkPresentation")){root.AddComponent<DrinkPresentation>().Drinks=drinks;}
                    yield return null;
                    using(LoadTrace.Mark("build "+"FestiveShop")){festivities=root.AddComponent<FestiveShop>();festivities.Bind(hall);root.AddComponent<FestiveStockSlots>();root.AddComponent<GoodsStage>().Bind(hall);root.AddComponent<BagBar>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"StageRoles")){root.AddComponent<StageRoles>().Bind(hall);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"HostHallView")){root.AddComponent<HostHallView>();root.AddComponent<OwnShadow>();root.AddComponent<KaraokeView>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"FestiveLights")){root.AddComponent<FestiveLights>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"ClockTower")){root.AddComponent<ClockTower>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"Signboards")){root.AddComponent<Signboards>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"NightSky")){root.AddComponent<NightSky>().Bind(hall,post);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"MoonLight")){root.AddComponent<MoonLight>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"HallLightScenes")){root.AddComponent<HallLightScenes>().Bind(hall);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"Grounds")){root.AddComponent<Grounds>().Bind(hall);}
                    using(LoadTrace.Mark("build "+"Bar")){root.AddComponent<Bar>().Bind(hall);}
                    using(LoadTrace.Mark("build "+"GreatTree")){root.AddComponent<GreatTree>().Bind(hall);root.AddComponent<GreatTreePresents>().Bind(hall);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"CourtFire")){HallStaging.Run(CourtFire.Build(hall,hall.Owned),"court fire",e=>Debug.LogWarning("[Starlight Cabaret] Courtyard fire place: "+e.GetType().Name+" "+e.Message));}
                    yield return null;
                    using(LoadTrace.Mark("build "+"Places")){root.AddComponent<Places>().Bind(hall);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"Snowfall")){root.AddComponent<Snowfall>();root.AddComponent<Passives>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"NativeProps")){root.AddComponent<NativeProps>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"PropThrow")){root.AddComponent<PropThrow>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"Snowmen")){root.AddComponent<Snowmen>().Bind(hall);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"QuestWing")){root.AddComponent<QuestWing>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"Prison")){root.AddComponent<Prison>();root.AddComponent<PrisonClock>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"QuestRooms")){root.AddComponent<QuestRooms>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"PartyGame")){root.AddComponent<PartyGame>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"GuestNames")){root.AddComponent<GuestNames>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"MapCoins")){root.AddComponent<MapCoins>();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"EstateLife")){estate=root.AddComponent<EstateLife>();estate.Bind(hall,line,post);Fox.Install(estate.transform);}
                    yield return null;
                    using(LoadTrace.Mark("build "+"giftHomes=hall.Gifts")){giftHomes=hall.Gifts.Select(g=>g.localPosition).ToArray();}
                    yield return null;
                    using(LoadTrace.Mark("build "+"giftRotations=hall.G")){giftRotations=hall.Gifts.Select(g=>g.localRotation).ToArray();}
                    yield return null;
                    // Every Awake and OnEnable of the hall's behaviours (Unity's order), each its own step.
                    yield return HallStaging.Activate(root);
                    using(LoadTrace.Mark("build sign"))post.HangSign();
                    hall.SetVisible(false); Physics.SyncTransforms();
        }
        internal void BuildEvent(StartRoom room)
        {
            if(hall!=null||staging)return;
            LoadTrace.Phase("build");
            var root=new GameObject("Starlight Cabaret");root.SetActive(false);root.transform.position=Origin;
            staging=true;prepared=false;
            // Staged only where this machine runs the generator (native view, single player, PUN host): a PUN guest is
            // placed when the host says so, so it builds in one go as before.
            if(SemiFunc.IsMasterClientOrSingleplayer()){HallStaging.Begin(root.transform);PlacePages.PrepareAhead("songbird","winterplaces","moondoor");}
            HallStaging.Run(BuildSteps(root,room),"hall",ex=>
            {
                if(!prepared){Clear();if(root)Destroy(root);failed=true;}
                HallStaging.Cancel();staging=false;Logger.LogError(ex);
            });
            if(!HallStaging.Loading)staging=false;
        }
        IEnumerator BuildSteps(GameObject root,StartRoom room)
        {
            yield return PrepareVenue(root);
            prepared=true;
            if(hall==null||!room){staging=false;yield break;}
            // Keep the level's native truck, network services and item sockets. The
            // generator uses event SpawnPoints for player placement before play opens.
            foreach(var renderer in room.GetComponentsInChildren<Renderer>(true))renderer.forceRenderingOff=true;
            foreach(var light in room.GetComponentsInChildren<Light>(true))light.enabled=false;
            // The truck stays for its services, unseen. Its green screen is a world-space canvas, not a renderer,
            // and the game switches some of its lights and effects back on while it runs: a keeper holds all of it off.
            {var keeper=room.gameObject.GetComponent<StockRoomMute>()??room.gameObject.AddComponent<StockRoomMute>();int extra=keeper.Apply();Logger.LogInfo("Stock start room put out of sight: "+extra+" more thing(s) beyond renderers and lights (its screen canvas among them)");}
            foreach(var floor in room.GetComponentsInChildren<DirtFinderMapFloor>(true))Destroy(floor);
            foreach(var wall in room.GetComponentsInChildren<DirtFinderMapWall>(true))Destroy(wall);
            foreach(var point in room.GetComponentsInChildren<SpawnPoint>(true))Destroy(point);
            foreach(var slot in hall.Arrivals)
            {
                var spawn=new GameObject("Cabaret guest arrival");
                spawn.transform.SetParent(hall.Root.transform,false);spawn.transform.localPosition=slot;
                spawn.AddComponent<SpawnPoint>();
            }
            yield return null;
            using(LoadTrace.Mark("build Wardrobe"))Wardrobe=new ChristmasWardrobe(Config,Logger);
            yield return null;
            try{using(LoadTrace.Mark("build outfit"))Wardrobe.Preload();}catch(System.Exception ex){Logger.LogWarning("Outfit ahead: "+ex.Message);}
            yield return null;
            using(LoadTrace.Mark("build Foley")){Foley=new EventFoley(hall);HallStaging.Run(Foley.Fill(hall),"foley",HallStaging.Rethrow);}
            yield return null;
            using(LoadTrace.Mark("build Cartography"))CabaretCartography.Install(hall,room);
            hall.SetVisible(true);inside=true;lastFestival=-1;
            arrivalHintUntil=Time.unscaledTime+10f;
            Physics.SyncTransforms();
            LoadTrace.Phase("built");
            staging=false;
        }
        void Recover()
        {
            train?.Release();chairs?.Release();
            Travel(Origin+hall.Arrivals[(Actor-1)%hall.Arrivals.Length],Quaternion.identity);
        }
        void Travel(Vector3 to,Quaternion rotation)
        {
            if(NativeCabaretClient.Active)return; // View logic cannot teleport an authoritative body.
            var pc=PlayerController.instance;
            var avatar=PlayerAvatar.instance;
            foreach(var body in new[]{pc.rb,avatar.GetComponent<Rigidbody>()})
            {
                if(!body)continue;
                if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
                body.position=to;body.rotation=rotation;
            }
            pc.transform.SetPositionAndRotation(to,rotation);
            avatar.transform.SetPositionAndRotation(to,rotation);
            pc.OverrideTurnRotation(rotation,.12f);Physics.SyncTransforms();
        }
        void EnsureNetworkDefaults()
        {
            if(NativeCabaretClient.Active || !Online || !PhotonNetwork.IsMasterClient || Time.unscaledTime<nextDefaults)return;
            nextDefaults=Time.unscaledTime+1;
            var room=CabaretNetwork.Room;var p=new Properties();
            for(int i=0;i<4;i++)
            {
                string k=Prefix+"gift"+i;
                if(!room.CustomProperties.ContainsKey(k))p[k]=0;
                else if(room.CustomProperties[k] is int owner && owner<0 && !room.Players.ContainsKey(-owner))
                    room.SetCustomProperties(new Properties{{k,0}},new Properties{{k,owner}});
            }
            if(!room.CustomProperties.ContainsKey(Prefix+"light"))p[Prefix+"light"]=true;
            if(!room.CustomProperties.ContainsKey(Prefix+"festival"))p[Prefix+"festival"]=0;
            if(!room.CustomProperties.ContainsKey(PhotoBooth.Key))p[PhotoBooth.Key]=0;
            ExcursionTrain.Maintain(room,p);
            CabaretSeats.Maintain(room,p);
            EstateLife.ParlourDefaults(p,room.CustomProperties);
            MidnightPost.Defaults(p,room.CustomProperties);
            Places.ValveDefaults(p,room.CustomProperties);
            CandlelightEncore.Defaults(p,room.CustomProperties);
            WinterglassLine.Defaults(p,room.CustomProperties);
            if(p.Count>0)room.SetCustomProperties(p);
        }
        float nextDefaults;
        int ReadGift(int i) => Online ? (CabaretNetwork.Room.CustomProperties[Prefix+"gift"+i] as int? ?? 0) : soloGifts[i];
        void WriteGift(int i,int expected,int value)
        {
            if(Online)CabaretNetwork.Room.SetCustomProperties(new Properties{{Prefix+"gift"+i,value}},new Properties{{Prefix+"gift"+i,expected}});
            else if(soloGifts[i]==expected)soloGifts[i]=value;
        }
        bool Show => Online ? (CabaretNetwork.Room.CustomProperties[Prefix+"light"] as bool? ?? true) : soloShow;
        void Cue()
        {
            bool prev=Show;
            if(Online)CabaretNetwork.Room.SetCustomProperties(new Properties{{Prefix+"light",!prev}},new Properties{{Prefix+"light",prev}});
            else soloShow=!prev;
        }
        void ArrangeGift(int i,int state)
        {
            var g=hall.Gifts[i];
            g.localRotation=giftRotations[i];
            g.localScale=Vector3.one;
            if(state>0 && state<=hall.Tables.Count)
            {
                g.localScale=Vector3.one*.40f;
                g.localPosition=hall.GiftPlaces[state-1,i];return;
            }
            if(state<0)
            {
                if(NativeCabaretClient.Active&&-state!=Actor){var guest=NativeCabaretClient.FindGuest(-state);if(guest){g.position=guest.position+guest.forward*.65f+guest.right*.20f+Vector3.up*.22f;g.rotation=guest.rotation;return;}}
                PlayerAvatar owner=null;
                if(-state==Actor)owner=PlayerAvatar.instance;
                else if(Online && CabaretNetwork.Room.Players.TryGetValue(-state,out var user))owner=SemiFunc.PlayerAvatarGetFromPhotonPlayer(user);
                if(owner){var t=owner.transform;g.position=t.position+t.forward*.65f+t.right*.20f+Vector3.up*.22f;g.rotation=t.rotation;return;}
            }
            g.localPosition=giftHomes[i];
        }
        int Festival => Online ? (CabaretNetwork.Room.CustomProperties[Prefix+"festival"] as int? ?? 0) : soloFestival;
        void ChangeFestival(int from,int to,int bell=-1)
        {
            var edit=new Properties{{Prefix+"festival",to}};
            if(bell>=0)estate.Bells[bell].Mark(edit,EstateCue.Clock);
            else if(to==1)estate.WorkshopCue.Mark(edit,EstateCue.Clock);
            if(Online)CabaretNetwork.Room.SetCustomProperties(edit,new Properties{{Prefix+"festival",from}});
            else if(soloFestival==from)soloFestival=to;
        }
        void ShowFestival(int state)
        {
            if(state==lastFestival)return;
            hall.FestivalStars[0].enabled=state>=1;
            hall.FestivalStars[1].enabled=state>=4;
            hall.FestivalStars[2].enabled=hall.BeaconLight.enabled=state==5;
            if(lastFestival>=0 && state==5)Foley.PlayNote(3,.33f);
            lastFestival=state;
        }
        bool UseFestival(Vector3 pos,bool pressed,int state)
        {
            var stations=hall.FestivalStations;
            if(Vector3.Distance(pos,stations[0])<2f)
            {
                hint=state==0?use.Value+L.T("   Собрать латунную звезду"):state==5?use.Value+L.T("   Начать церемонию фонарей заново"):
                    state<4?L.T("Звезда собрана  •  В звоннице: низкий, высокий, средний"):L.T("Звезда настроена  •  Зажгите маяк во дворе");
                if(pressed && (state==0 || state==5))ChangeFestival(state,state==0?1:0);
                return true;
            }
            int closest=-1;
            float best=1.68f;
            for(int i=0;i<3;i++)
            {
                float distance=Vector3.Distance(pos,stations[1]+Vector3.right*((i-1)*.92f));
                if(distance<best){closest=i;best=distance;}
            }
            if(closest>=0)
            {
                string[] labels={L.T("низкий"),L.T("средний"),L.T("высокий")};
                if(state>=1 && state<=3)
                {
                    int target=state==1?0:state==2?2:1;
                    hint=use.Value+L.T("   Ударить: ")+labels[closest]+L.T("   •   Следующая нота: ")+labels[target];
                    if(pressed)ChangeFestival(state,closest==target?state+1:1,closest);
                }
                else
                {
                    hint=use.Value+L.T("   Колокол: ")+labels[closest]+(state==0?L.T("   •   Начните с упаковочного стола"):"");
                    if(pressed)ChangeFestival(state,state,closest);
                }
                return true;
            }
            if(Vector3.Distance(pos,stations[2])<2.3f)
            {
                hint=state==4?use.Value+L.T("   Зажечь звезду во дворе"):state==5?L.T("Звезда во дворе горит"):
                    state==0?L.T("Звезда не горит  •  Загляните к упаковочному столу"):L.T("Звезда не горит  •  Доиграйте мелодию на колоколах");
                if(pressed && state==4)ChangeFestival(4,5);
                return true;
            }
            return false;
        }
        internal bool Icy(Vector3 world)=>hall!=null&&hall.Icy(world);
        /// (2.30) Where one seated on seat `seat` is drawn sitting (NativeGuestView.Seat): over the seat, a little forward
        /// towards the backrest's clearance, facing the way the seat faces, and the height of what one sits on.
        internal bool SeatPose(int seat,out Vector3 at,out Quaternion facing,out float surface){at=default;facing=default;surface=0;return hall!=null&&hall.SeatPose(seat,out at,out facing,out surface);}
        /// "Chair", "Bench" or "LogSeat"; and the place on the train's bench somebody has (HostFrost.cs, SeatPlace).
        internal string SeatKind(int seat)=>hall!=null&&hall.SeatKinds.TryGetValue(seat,out var kind)?kind:"Chair";
        internal bool TrainBench(int actor,out Transform car,out Vector3 at){car=null;at=default;return train!=null&&train.BenchOf(actor,out car,out at);}
        internal bool NativeRiderCenter(int actor,out Vector3 center){return Prison.Rides(actor,out center) || GreatTree.Rides(actor,out center) || Places.NightCenter(actor,out center) || train!=null&&train.NativeRiderCenter(actor,out center);}
        void FixedUpdate(){if(HallStaging.Waits(typeof(CabaretPlugin)))return;train?.FixedStep();if(inside)Places.CarrySpecial();}
        void Tick()
        {
            if (!inside) return;
            var player = PlayerController.instance;
            hall.RefreshVisibility(player ? player.transform : null, Camera.main);
        }
        void Update()
        {
            if(HallStaging.Waits(typeof(CabaretPlugin)))return;
            MapAudio.RoutePending();
            hint="";var pc=PlayerController.instance;
            if(inside)
            {
                Wardrobe?.Tick();
                CabaretPauseMenu.KeepOwnColours();
                EnsureNetworkDefaults();
                hall.Practicals.Tick(Time.time);
                if(EnvironmentDirector.Instance)
                {
                    // The players' ambient: the sky's out of doors, as it was under a roof and in the wing (NightLevels).
                    EnvironmentDirector.Instance.OverrideAmbientColor(Color.Lerp(HallLightScenes.Indoors(NightLevels.AmbientIndoors),NightLevels.Ambient,MoonLight.Outdoors));
                    EnvironmentDirector.Instance.OverrideFogDistance(new Vector2(VenueSky.FogStart,VenueSky.FogEnd));
                    EnvironmentDirector.Instance.FarClipPlaneOverride(VenueSky.ViewDistance);
                }
            }
            bool local=pc && pc.rb && PlayerAvatar.instance && !failed && !SemiFunc.IsSpectating();
            // Keep the viewfinder independent of interaction priority and of
            // the stock controller handing over to its separate tumble body.
            Vector3 boothPos=default;
            if(local && inside && estate!=null && estate.Booth && LevelGenerator.Instance && LevelGenerator.Instance.Generated){
                boothPos=PhotoBooth.GuestCentre(pc);
                estate.Booth.Tick(boothPos);
            }
            if(!local || !pc.isActiveAndEnabled)
            {
                train?.Release();chairs?.Release();return;
            }
            line?.RefreshGate();
            bool input=WorldKeys.Live;
            if(!inside)return;
            if(!LevelGenerator.Instance || !LevelGenerator.Instance.Generated)return;
            if(hall==null)return;
            var pos=pc.rb.position-Origin;
            bool pressed=input && Pad.KeyDown(use.Value) && Time.unscaledTime>=nextAction;
            if(pressed)nextAction=Time.unscaledTime+.35f;
            if(Places.RideSky(pc,input,pressed,use.Value,Travel,out var flightHint)){hint=flightHint;return;}
            if(Places.InMidnight(pc.rb.position) && NativeCabaretClient.InDoorway)
            {
                if(!Places.UseKin(pressed,use.Value,out hint))Places.UseMidnight(pos,pressed,use.Value,out hint);
                return;
            }
            // Like the other far-west worlds, the garden has its own exits.
            if(Places.InDawn(pc.rb.position) && NativeCabaretClient.InDoorway)
            {
                if(!Places.UseKin(pressed,use.Value,out hint))Places.UseDawn(pos,pressed,use.Value,out hint);
                return;
            }
            // Behind the glass nothing of the hall is within reach; only the room it stands in goes on.
            if(Places.TownBounds(pos))
            {
                hint="";
                line.Tick(PlayMusicNote);
                estate.Tick(Places.GlobeAt,Festival);
                if(!Places.UseKin(pressed,use.Value,out hint))Places.UseTown(pressed,use.Value,out hint);
                return;
            }
            // A reserved costume takes priority over stopping the film.
            if(Places.Filmed)
            {
                if(!Places.UseKin(pressed,use.Value,out hint))Places.UseFilmHold(pressed,use.Value,out hint);
                return;
            }
            // On the high road nothing of the estate is within reach.
            if(Places.OnHigh)
            {
                if(!Places.UseKin(pressed,use.Value,out hint)&&!Places.WeaveStars(pressed,use.Value,out hint))hint=Places.HighHint;
                estate.Tick(pos+Vector3.up*200,Festival);
                return;
            }
            // Under the ice nothing of the estate is within reach either.
            if(Places.WaterBounds(pos))
            {
                hint="";
                estate.Tick(Places.WaterAt+Vector3.up,Festival);
                if(!Places.UseKin(pressed,use.Value,out hint))Places.UseWater(pressed,use.Value,out hint);
                return;
            }
            if(!Places.InArchiveBounds(pos) &&
               (pos.y < Places.RecoveryHeight(pos) || pos.y > 11f || !hall.WalkBounds.Contains(new Vector2(pos.x,pos.z))))
            {
                // The quest wing stands far east of the estate, outside its walk bounds, and is reached only by the server's
                // teleport: there the use key still throws what is in the hand (the range's snowballs could only be dropped).
                if(QuestRooms.InWing(pc.rb.position)){
                    UseInWing(pc,input,pressed);
                    return;
                }
                for(int i=0;i<4;i++)if(ReadGift(i)==-Actor)WriteGift(i,-Actor,0);
                Recover();
                return;
            }
            int carried=-1;
            for(int i=0;i<4;i++){int state=ReadGift(i);ArrangeGift(i,state);if(state==-Actor)carried=i;}
            hall.StageLight.enabled=Show;
            int festival=Festival;
            ShowFestival(festival);
            line.Tick(PlayMusicNote);
            encore.Tick();
            post.Tick(PlayMusicNote);
            estate.Tick(pos,festival);
            if(PartyGame.Use(pressed))return;
            // The server checks the capsule centre. The stock controller pivot is down at the feet.
            var roomPos=pc.col && pc.col.enabled?pc.col.bounds.center-Origin:pos;
            hall.ShowThirdChairs(!NativeCabaretClient.Active||NativeCabaretClient.Implements("third_chairs"));
            hall.ShowCourtLogs(!NativeCabaretClient.Active||NativeCabaretClient.Implements("court_logs"));
            hall.ShowTunnel(!NativeCabaretClient.Active||NativeCabaretClient.Implements("snow_tunnel"));
            if(Places.RideSpecial(pc,pressed,use.Value,Travel,out var specialHint)){hint=specialHint;return;}
            if(input && carried<0 && Places.UseMidnight(pos,pressed,use.Value,out var parcelHint)){hint=parcelHint;return;}
            if(input && carried<0 && Places.UseDawn(pos,pressed,use.Value,out var featherHint)){hint=featherHint;return;}
            if(input && carried<0 && Places.UseRoute(pos,pressed,use.Value,out var routeHint)){hint=routeHint;return;}
            // A seat of the bar one looks at has the key before all that: with a cocktail in the hand one sits down as well (and drinks looking elsewhere, or once one sits).
            if(input&&carried<0&&!chairs.Sitting&&Bar.Seat()&&chairs.Target(pc,pressed,use.Value,out var stoolHint)){hint=stoolHint;return;}
            // The bar: its card, its glasses, the bartender's hands (BarMix.cs).
            if(carried<0&&BarMix.Use(input,use.Value,out var barHint)){if(chairs.Tick(pc,false,use.Value,out _))barHint+=L.T("   •   Прыжок — встать");hint=barHint;return;}
            string drinkHint="";
            if(carried<0&&BarGlasses.Use(input,use.Value,out var glassHint)){if(chairs.Tick(pc,false,use.Value,out _))glassHint+=L.T("   •   Прыжок — встать");hint=glassHint+GoodsStage.AwayGrabbed();return;}
            if(drinks!=null&&drinks.Use(pc,input,pressed,use.Value,out drinkHint)){hint=drinkHint+GoodsStage.AwayGrabbed();return;}
            // With a treat in the hand the stall still sells: whoever looks at it from the counter shops, and eats looking elsewhere.
            if(carried<0&&input&&drinks!=null&&GoodsStage.Mine.Hand!=null&&!GoodsStage.Offering&&drinks.Stall(pc,pressed,use.Value,out var shopHint)){hint=shopHint;return;}
            // Whoever looks at the fox from near means the fox, also with food in the hand.
            if(carried<0&&input&&Fox.Use(pressed,use.Value,out var foxHint,NativeProps.InHand<0&&!(PhysGrabber.instance&&PhysGrabber.instance.grabbed)&&GoodsStage.InMyHand==null)){hint=foxHint;return;}
            if(carried<0&&input&&GreatTreePresents.Use(use.Value,out var presentHint)){hint=presentHint;return;}
            if(carried<0&&GoodsStage.Use(input,use.Value,out var goodsHint))
            {
                if(chairs.Tick(pc,false,use.Value,out _))goodsHint+=L.T("   •   Прыжок — встать");else train.Use(pc,input,false,use.Value,out _);
                hint=goodsHint;return;
            }
            if(festivities&&festivities.Use(input,pressed,use.Value,out var itemHint))
            {
                // E belongs to the held item. Continue servicing seat claims, stand-up inputs and train berths.
                if(chairs.Tick(pc,false,use.Value,out _))hint=itemHint+L.T("   •   Прыжок — встать");
                else {train.Use(pc,input,false,use.Value,out _);hint=itemHint;}
                return;
            }
            // Drinks and festive items have a tap action. Other held props only throw.
            // (Seated in the train with a snowball, the cord or the mail bag in hand: the berth is still kept, 2.25 route.)
            if(PropThrow.Use(input,use.Value,out var throwHint)){train.Use(pc,input,false,use.Value,out _);hint=throwHint;return;}
            // Aboard, looking at a coach's snow crate: holding the use key packs a snowball out of it (RouteSights).
            if(input&&RouteSights.Use(pc,use.Value,out var crateHint)){train.Use(pc,input,false,use.Value,out _);hint=crateHint;return;}
            var stall=StallDressing.Instance;
            if(input&&carried<0&&stall&&stall.PetCat(pc,pressed,use.Value,catPlay.Value,
                Time.unscaledTime>=nextAction && (Input.GetKeyDown(catPlay.Value)||Pad.Down(PadKey.Second)),out var catHint)){hint=catHint;return;}
            if(drinks!=null&&input&&drinks.Stall(pc,pressed,use.Value,out var stallHint)){hint=stallHint;return;}
            if(chairs.Tick(pc,pressed,use.Value,out var seatHint)){hint=seatHint+(drinkHint.Length>0?"  •  "+drinkHint:"");return;}
            if(drinkHint.Length>0)hint=drinkHint;
            if(train.Use(pc,input,pressed,use.Value,out var trainHint)){hint=trainHint;return;}
            if(Vector3.Distance(pos,hall.Exit)<2.0f){hint=CabaretLevel.Host?use.Value+L.T("   Вернуть группу в лобби"):(NativeCabaretClient.Active?L.T("Миром управляют с панели сервера"):L.T("Вернуть группу в лобби может хозяин"));if(pressed && CabaretLevel.Host && leave.Press(use.Value.ToString()))CabaretLevel.ToLobby();return;}
            if(DjBooth(pc,pressed,out var boothHint)){hint=boothHint;return;}
            if(input && carried<0 && estate.Booth && estate.Booth.Use(boothPos,pressed,use.Value,out var photoHint)){hint=photoHint;return;}
            if(Vector3.Distance(pos,hall.Mic)<1.75f){hint=use.Value+(Show?L.T("   Погасить сцену"):L.T("   Осветить сцену"));if(pressed)Cue();return;}
            if(estate.Use(roomPos,pressed,use.Value,out var localHint,input && carried<0,catPlay.Value,
                input && Time.unscaledTime>=nextAction && (Input.GetKeyDown(catPlay.Value)||Pad.Down(PadKey.Second)))){hint=localHint;return;}
            if(UseFestival(roomPos,pressed,festival))return;
            if(line.Use(roomPos,pressed,use.Value,out var railHint)){hint=railHint;return;}
            if(post.Use(roomPos,pressed,use.Value,out var postHint)){hint=postHint;return;}
            if(input && chairs.Target(pc,pressed,use.Value,out seatHint)){hint=seatHint;return;}
            if(carried>=0)
            {
                for(int i=0;i<hall.Tables.Count;i++)if(Vector3.Distance(pos,hall.Tables[i].localPosition+Vector3.up*.7f)<1.55f)
                {hint=use.Value+L.T("   Оставить подарок на этом столе");if(pressed)WriteGift(carried,-Actor,i+1);return;}
                hint=use.Value+L.T("   Вернуть подарок под ёлку");if(pressed)WriteGift(carried,-Actor,0);return;
            }
            for(int i=0;i<4;i++)if(ReadGift(i)>=0 && Vector3.Distance(pc.rb.position,hall.Gifts[i].position+Vector3.up*.22f)<1.45f)
            {hint=use.Value+L.T("   Взять подарок");if(pressed)WriteGift(i,ReadGift(i),-Actor);return;}
            if(encore.Use(pos,pressed,use.Value,out var tableHint)){hint=tableHint;return;}
            if(input&&Snowmen.Use(pc,pressed,use.Value,out var snowHint)){hint=snowHint;return;}
            if(hint.Length==0&&Time.unscaledTime<arrivalHintUntil)hint=L.T("Сцена впереди   •   Esc — костюмы")+(Pad.On?"   •   "+Pad.Word("dpad/down")+L.T(" — все действия"):"");
        }
        void UseInWing(PlayerController pc,bool input,bool pressed)
        {
            // A mug that came in through the prison's hatch is drunk as at the tables (PrisonLife.cs).
            if(BarGlasses.Use(input,use.Value,out var glassHint)){hint=glassHint+GoodsStage.AwayGrabbed();return;}
            if(Prison.Life&&drinks!=null&&drinks.Use(pc,input,pressed,use.Value,out var cupHint)){hint=cupHint+GoodsStage.AwayGrabbed();return;}
            // A held item keeps priority over packing. SnowAt includes the yard,
            // excludes the raised gallery and ice, and uses the same map as the server.
            if(GoodsStage.Use(input,use.Value,out var goodsHint)){hint=goodsHint;return;}
            if(festivities&&festivities.Use(input,pressed,use.Value,out var festiveHint))hint=festiveHint;
            else if(PropThrow.Use(input,use.Value,out var wingHint)){hint=wingHint;string belongs=Prison.Belongs();if(belongs.Length>0)hint=hint.Length>0?hint+"   •   "+belongs:belongs;}
            else if(Prison.Use(input,use.Value,out var mineHint))hint=mineHint;
            else if(input&&Snowmen.Use(pc,pressed,use.Value,out var packHint))hint=packHint;
        }
        // The DJ's booth (2.19): E opens the desk and steps the DJ behind it (F's move); a guest at the booth is told
        // what is playing. The booth stands a metre in front of where the server puts the DJ (StageProps.Frame).
        bool DjBooth(PlayerController pc,bool pressed,out string say)
        {
            say="";if(!NativeCabaretClient.Active||!StageRoles.Supported)return false;
            var spot=StageRoles.V(NativeCabaretClient.World?["stage_roles"]?["dj_position"]);if(spot==Vector3.zero)return false;
            var to=spot+new Vector3(0,-.85f,-1f)-pc.rb.position;to.y=0;
            if((string)StageRoles.Mine?["role"]?["kind"]=="dj")
            {
                if(to.magnitude>2.4f)return false;
                say=use.Value+L.T("   Пульт диджея");
                if(pressed&&!DjDesk.Shown){if((bool?)StageRoles.Mine?["role"]?["at_desk"]!=true)StageRoles.Flip("primary");DjDesk.Show(true);}
                return true;
            }
            string title=(string)(NativeCabaretClient.World?["stage_roles"]?["dj_track"] as Newtonsoft.Json.Linq.JObject)?["title"];
            if(string.IsNullOrEmpty(title)||to.magnitude>2.6f)return false;
            say=L.T("Играет: ")+title;return true;
        }
        void PlayMusicNote(int pitch) => Foley.PlayNote(pitch,.24f);
        // The prompt is shown where the game itself says what one is looking at, in its own type (ItemInfoUI): asked
        // for every frame, as the game asks, and gone a moment after. The plain box below is for when that is not there.
        bool promptShown,promptPad;InputDeviceType promptKind;TMPro.TextMeshProUGUI promptType;string promptFrom,promptSet,promptBinding;
        void LateUpdate(){WorldKeys.Watch();if(HallStaging.Waits(typeof(CabaretPlugin)))return;Tick();if(leave.Asked!=null)hint=leave.Asked+L.T(" ещё раз — вся группа уйдёт из кабаре в лобби   •   ")+Mathf.CeilToInt(leave.Left)+L.T(" с");ShowPrompt();}
        // (2.34.30) The use key at the hall's exit takes everybody to the lobby (a visit hosted by a player; on the
        // Event Server nobody moves the group): asked once more, on the prompt line.
        readonly TwoPress leave=new TwoPress();
        /// A long line breaks before its last part («• 8  Убрать»), not between the key and its word.
        static string Whole(string line)
        {
            int at=line.LastIndexOfAny(new[]{'•','|'});if(at<=0)return line;var end=line.Substring(at);
            int seen=0;bool tag=false;foreach(char c in end){if(c=='<')tag=true;if(!tag)seen++;if(c=='>')tag=false;}
            return seen>24?line:line.Substring(0,at)+"<nobr>"+end+"</nobr>";
        }
        void ShowPrompt()
        {
            // What a passenger can do along the line (2.25): said beside whatever else is said.
            if(RouteSights.Hint.Length>0)hint=hint.Length>0?hint+"   •   "+RouteSights.Hint:RouteSights.Hint;
            if(inside && hint.Length==0 && QuestRooms.PromptFrame!=Time.frameCount &&
                !Places.AtScope && !EveningDevice.Open && WorldKeys.Live)
                hint=Places.FineryClue;
            promptShown=false;if(hint.Length==0)return;
            // A quest room already said what this is (a lock sign, a pipe, a hidden thing): that is the prompt.
            if(QuestRooms.PromptFrame==Time.frameCount){promptShown=true;return;}
            try
            {
                var ui=ItemInfoUI.instance;if(!ui||!ui.isActiveAndEnabled||!PhysGrabber.instance)return;
                if(!promptType){promptType=ui.GetComponent<TMPro.TextMeshProUGUI>();if(promptType)DjHud.Alphabet(promptType.font);}
                var binding=Pad.On?Pad.Binding(InputKey.Interact):null;
                if(hint!=promptFrom||Pad.On!=promptPad||Pad.On&&Pad.Kind!=promptKind||binding!=promptBinding)
                {
                    promptPad=Pad.On;promptKind=Pad.Kind;promptBinding=binding;
                    // (The game's type has no bullet and may lack a long dash: set what it has.)
                    promptFrom=hint;var font=promptType?promptType.font:null;var set=new System.Text.StringBuilder(hint.Length+8);
                    foreach(char c in hint)
                    {
                        if(c==' '||font==null||font.HasCharacter(c)){set.Append(c);continue;}
                        // (It has no small з, for one: the line is set in capitals, so a capital it has does as well.)
                        char upper=char.ToUpperInvariant(c);if(upper!=c&&font.HasCharacter(upper)){set.Append(upper);continue;}
                        // (Nor a Cyrillic Х: the same letters stand in the Latin half of the face, so those come first, before another face lends a fatter one.)
                        int twin="АВЕКМНОРСТХ".IndexOf(upper);if(twin>=0&&font.HasCharacter("ABEKMHOPCTX"[twin])){set.Append("ABEKMHOPCTX"[twin]);continue;} // loc:keep (the same letters in the Latin half of the face)
                        // (No hard sign either, and one was asked to sit where one was to eat: another face lends it, as on the DJ's panel.)
                        set.Append(c=='•'?"|":c=='—'||c=='–'?"-":c=='…'?"...":c=='«'||c=='»'||c=='“'||c=='”'?"\"":c=='ё'?"е":c=='Ё'?"Е":c=='ë'?"e":c=='Ë'?"E":char.IsLetter(upper)&&font.HasCharacter(upper,true,false)?"<size=78%>"+upper+"</size>":""); // loc:keep (glyph fallback)
                    }
                    promptSet=Whole(Pad.Hint(set.ToString(),true));
                }
                ui.ItemInfoText(null,promptSet);promptShown=true;
            }
            catch(Exception){promptShown=false;}
        }
        void OnGUI()
        {
            if(HallStaging.Waits(typeof(CabaretPlugin)))return;
            if(inside)post?.Draw();
            if(hint.Length==0||promptShown)return;
            float width=Mathf.Min(590,Screen.width-24);
            GUI.Box(new Rect((Screen.width-width)/2,Screen.height-84,width,29),Pad.Hint(hint));
        }
    }
}
