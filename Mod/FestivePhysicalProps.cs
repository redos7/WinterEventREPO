using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class FestiveShop
    {
        // A physical item, separate from the stall's five-item catalogue and the host's drink gifts.
        internal const int TrainTicket=5;
        internal static string TicketName=>L.T("Билет на поезд");
        static FestiveShop shop;
        static JArray indexedItems;
        static readonly Dictionary<int,JToken> byProp=new Dictionary<int,JToken>();
        internal static bool PhysicalStock=>NativeCabaretClient.Implements("festive_props");
        static JToken FindItem(int prop)
        {
            var items=NativeCabaretClient.Festive?["items"] as JArray;
            if(!ReferenceEquals(items,indexedItems))
            {
                indexedItems=items;byProp.Clear();
                if(items!=null)foreach(var item in items)byProp[(int)item["prop"]]=item;
            }
            return byProp.TryGetValue(prop,out var result)?result:null;
        }
        // Only physical items out of inventory can be aimed at, grabbed or used.
        internal static JToken WorldItem(int prop)
        {
            var item=FindItem(prop);
            return item!=null&&((int?)item["owner"]??0)==0?item:null; // (only an older world names owners: the one bag holds no props)
        }
        internal static JToken StoredItem(int slot)
        {
            if(NativeCabaretClient.Festive?["items"] is JArray items)
                foreach(var item in items)if((int?)item["slot"]==slot&&(int?)item["owner"]==CabaretNetwork.Actor)return item;
            return null;
        }
        static bool Burning(JObject state,int prop)
        {
            if(state?["events"] is JArray events)
                foreach(var e in events)if((int)e["kind"]==1&&(int?)e["prop"]==prop&&(ulong)e["until"]>NativeCabaretClient.FestiveTick)return true;
            return false;
        }
        int takeProp=-1, orderedKind=-1, beforeOrder, bagBefore;
        int askedKind;
        float takeUntil,orderUntil,requestAt=-10,reportedAt=-10;
        readonly Dictionary<int,HandView> physicalViews=new Dictionary<int,HandView>();

        void Awake(){shop=this;}
        internal static void Say(string words){if(shop)shop.Notice(words);}
        internal static void Order(int kind)
        {
            if(!Older){if(Classic.OfProp(kind)is var k)Goods.Buy(k);return;}
            if(!shop||!PhysicalStock)return;
            if(kind==TrainTicket)
            {
                if(!NativeCabaretClient.Implements("train_ticket"))return;
                if(NativeCabaretClient.Tokens<1){shop.Notice(L.T("Не хватает монет"));return;}
            }
            else if((uint)kind>=Names.Length)return;
            shop.orderedKind=kind;shop.beforeOrder=NativeCabaretClient.Tokens;shop.requestAt=Time.unscaledTime;
            shop.bagBefore=Count(1);
            shop.orderUntil=Time.unscaledTime+4;
            NativeCabaretClient.PropAction(new JObject{{"action","festive_buy"},{"kind",kind},{"physical",true}});
        }
        internal static void Transfer(int prop,int slot,bool store)
        {
            if(!shop||!PhysicalStock||slot<0||slot>=3)return;
            var item=store?WorldItem(prop):StoredItem(slot);
            if(item==null||(int)item["prop"]!=prop)return;
            if(store)
            {
                if(NativeProps.InHand!=prop||StoredItem(slot)!=null)return;
                if(NativeProps.Shared(prop)){shop.Notice(L.T("Сначала остальные должны отпустить предмет"));return;}
                if(Burning(NativeCabaretClient.Festive,prop)){shop.Notice(L.T("Дождитесь, пока бенгальский огонь догорит"));return;}
            }
            else
            {
                if(PhysGrabber.instance&&PhysGrabber.instance.grabbed){shop.Notice(L.T("Сначала освободите руку"));return;}
                shop.takeProp=prop;shop.takeUntil=Time.unscaledTime+3;shop.takeBag=(int)item["kind"]==1?Count(1):-1;
            }
            shop.requestAt=Time.unscaledTime;
            NativeCabaretClient.PropAction(new JObject{{"action","festive_use"},{"mode",store?"store":"take"},{"kind",(int)item["kind"]},{"prop",prop},{"slot",slot}});
        }
        // A short press uses the same confirmed item. Holding gathers a stock prop throw, including a burning sparkler.
        bool PhysicalUse(bool input,bool pressed,KeyCode key,out string hint)
        {
            hint="";int prop=NativeProps.InHand;
            var item=prop<0?null:WorldItem(prop);
            if(item==null||!input||StageRoles.Flying||QuestRooms.PromptFrame>=Time.frameCount-1)return false;
            if(NativeProps.Shared(prop)){hint=L.T("Держите вместе · для использования нужен один игрок");return true;}
            int kind=(int)item["kind"];
            var state=NativeCabaretClient.Festive;
            bool lit=kind==1&&Burning(state,prop);
            ulong? roast=RoastStart(item);
            bool canUse=!lit&&!roast.HasValue;
            string action;
            bool fireWorld=state?["heat"]!=null;
            if(kind==TrainTicket)
            {
                canUse=!QuestRooms.InWing(PlayerController.instance.rb.position);
                action=canUse?key+L.T("  Использовать билет и сесть в поезд"):L.T("Билет можно использовать после выхода из комнаты задания");
            }
            else if(fireWorld&&kind==Marshmallow&&FireRoast.TryGetValue(prop,out float roastLevel)&&(roastLevel>.04f||!Toasted(item)))
            {
                // Roasting is held over the fire, nothing to press: say how it is doing; a golden one is the one to eat.
                bool burning=state["heat"]["roast"] is JArray rs&&rs.Any(r=>(int)r["prop"]==prop&&((bool?)r["burning"]??false));
                canUse=Toasted(item)&&!burning;
                action=burning?L.T("Горит! Встряхните, чтобы задуть"):L.T("Маршмеллоу ")+RoastStage(roastLevel)+(Toasted(item)?"  •  "+key+L.T("  Съесть"):L.T("  •  держите над огнём"));
            }
            else if(fireWorld&&kind==1&&!lit)
            {
                var root=NativeProps.Claim(prop,out _);
                bool near=root&&NearFlame(state,root.position);
                action=key+(near?L.T("  Зажечь от огня"):"  "+L.T("Зажечь огонь"));
            }
            else if(kind==Marshmallow&&!Toasted(item))
            {
                var root=NativeProps.Claim(prop,out _);
                bool near=root&&ClosestFire(state,root.position,out _);
                canUse=canUse&&near;
                action=roast.HasValue?L.T("Жарится  ")+Mathf.FloorToInt(100*RoastProgress(NativeCabaretClient.FestiveTick,roast.Value))+"%":near?key+L.T("  Поджарить"):L.T("Поднесите маршмеллоу к огню");
            }
            else if(kind==Petard)
            {
                bool pack=PetardLook(state,prop)==FestiveItemArt.CrackerPack,burning=PetardLit(state,prop);
                bool flame=!pack&&!burning&&PetardFlameNear(state,prop);
                lit=burning;canUse=!burning&&(pack||flame);
                action=pack?key+L.T("  Открыть пачку"):burning?L.T("Фитиль горит — бросайте!"):flame?key+L.T("  Поджечь фитиль"):L.T("Поднесите фитиль к огню");
            }
            else action=lit?L.T("Горит"):key+"  "+(kind==0?L.T("Дёрнуть хлопушку"):kind==1?L.T("Зажечь огонь"):kind==Confetti?L.T("Рассыпать конфетти"):L.T("Съесть маршмеллоу"));
            var gesture=PropThrow.Available?PropThrow.Hand(input,key,.45f):PropThrow.Gesture.None;
            if(canUse&&(PropThrow.Available?gesture==PropThrow.Gesture.Tap:pressed))
            {physicalUseFrame=Time.frameCount;physicalUseProp=prop;}
            hint=gesture==PropThrow.Gesture.Gathering?PropThrow.Gathering(key):action+(PropThrow.Available?Older?L.T("   •   держать ")+key+L.T("  Бросить"):"   •   "+L.T("удерживать — ")+L.T("бросить"):"")+(lit?"":Older?L.T("   •   клавиша слота  Убрать"):GoodsStage.AwayGrabbed());
            return true;
        }
        int physicalUseFrame=-1,physicalUseProp=-1;
        void CommitPhysicalUse()
        {
            if(physicalUseFrame!=Time.frameCount||physicalUseProp!=NativeProps.InHand||QuestRooms.PromptFrame==physicalUseFrame)return;
            var item=WorldItem(physicalUseProp);if(item==null)return;
            requestAt=Time.unscaledTime;askedKind=(int)item["kind"];
            NativeCabaretClient.PropAction(new JObject{{"action","festive_use"},{"mode","activate"},{"kind",(int)item["kind"]},{"prop",physicalUseProp}});
        }
        // 2.25: the roast the world reports for each marshmallow (FireWorld fills it from festive.heat).
        internal static readonly Dictionary<int,float> FireRoast=new Dictionary<int,float>();
        internal static Transform ActiveModel(int prop)=>shop?shop.PhysicalFestiveModel(prop):null;
        internal static string RoastStage(float r)=>r>=1f?L.T("подгорел"):r>=.65f?L.T("румяный"):r>=.35f?L.T("золотистый"):r>.04f?L.T("теплеет"):L.T("белый");
        // Whether the world can light a sparkler here: a fire's flame, a lit candle or another burning sparkler near it.
        internal static bool FlameNear(Vector3 at){if(at==flameAsked&&Time.unscaledTime<flameUntil)return flameThere;if(Time.unscaledTime<flameUntil)return flameThere;flameAsked=at;flameUntil=Time.unscaledTime+.12f;return flameThere=NativeCabaretClient.Festive is JObject state&&NearFlame(state,at);}
        static Vector3 flameAsked;static float flameUntil;static bool flameThere;
        static bool NearFlame(JObject state,Vector3 at)
        {
            if(state?["heat"]?["fires"] is JArray fires)
                foreach(var f in fires)
                {
                    if(!(f["at"] is JArray a)||((float?)f["level"]??1)<.15f)continue;
                    var d=new Vector3((float)a[0],(float)a[1],(float)a[2])-at;bool candle=(string)f["kind"]=="candle";
                    if(candle?d.magnitude<.45f:new Vector2(d.x,d.z).magnitude<((float?)f["r"]??.45f)+.75f&&d.y>-1.2f&&d.y<.4f)return true;
                }
            if(state?["events"] is JArray events)
                foreach(var e in events)
                    if((int)e["kind"]==1&&e["prop"]!=null&&(ulong)e["until"]>NativeCabaretClient.FestiveTick)
                    {var other=NativeProps.Claim((int)e["prop"],out _);if(other&&(other.position-at).magnitude<.5f)return true;}
            if(shop&&shop.HandSparklerNear(state,at,.6f))return true;
            if(state?["bonfires"] is JArray pits)foreach(var pit in pits.OfType<JObject>())
                if(pit["at"] is JArray p&&p.Count==3&&(Vec(p)+Vector3.up*.5f-at).magnitude<1.1f)return true;
            return false;
        }
        internal Transform PhysicalFestiveModel(int prop)
        {
            return WorldItem(prop)!=null&&physicalViews.TryGetValue(prop,out var view)&&view.Model&&view.Model.activeInHierarchy?view.Model.transform:null;
        }
        void PhysicalFrame(JObject state)
        {
            if(!(state?["items"] is JArray items))return;
            CommitPhysicalUse();
            ulong tick=NativeCabaretClient.FestiveTick;
            foreach(var item in items)
            {
                int prop=(int)item["prop"],kind=(int)item["kind"];
                if(((int?)item["owner"]??0)!=0||((uint)kind>=Names.Length&&kind!=TrainTicket))continue;
                var root=NativeProps.Claim(prop,out _);if(!root)continue;
                int look=kind==TrainTicket?FestiveItemArt.TrainTicket:kind==Petard?PetardLook(state,prop):kind;
                if(!physicalViews.TryGetValue(prop,out var view)||!view.Model||view.Model.transform.parent!=root||view.Kind!=look)
                {
                    if(view!=null&&view.Model)Destroy(view.Model);
                    view=new HandView{Kind=look,Model=art.Model(look,root),Toasted=Toasted(item)};
                    // The prop pose, like a drink's, is at the centre of its server collider.
                    view.Model.transform.localPosition=-view.Model.GetComponent<MeshFilter>().sharedMesh.bounds.center;
                    physicalViews[prop]=view;
                }
                if(kind==Marshmallow)
                {
                    var start=RoastStart(item);bool toasted=Toasted(item);
                    float progress=toasted?1:start.HasValue?RoastProgress(tick,start.Value):0;
                    // 2.25: as roasted as the world says (white, golden, brown, charred: up to 1.4).
                    if(FireRoast.TryGetValue(prop,out float roasted))progress=FestiveItemArt.RoastLook(roasted);
                    if(progress!=view.Colour){art.Toast(view.Model,progress);view.Colour=progress;}
                    if(root.gameObject.activeInHierarchy)
                    {
                        if(start.HasValue)art.RoastSteam(view.Model,progress,ref view.Steam);
                        if(toasted&&!view.Toasted)art.CookSound(view.Model.transform.TransformPoint(0,.29f,0),false);
                    }
                    view.Toasted=toasted;
                }
            }
            gone.Clear();
            foreach(var pair in physicalViews)if(WorldItem(pair.Key)==null)gone.Add(pair.Key);
            foreach(int prop in gone){var go=physicalViews[prop].Model;if(go){go.SetActive(false);Destroy(go);}physicalViews.Remove(prop);}
            if(takeProp>=0)
            {
                if(CameToHand(state)||Time.unscaledTime>takeUntil||Cursor.visible||Cursor.lockState!=CursorLockMode.Locked||!PlayerAvatar.instance||SemiFunc.IsSpectating()||PhysGrabber.instance&&PhysGrabber.instance.grabbed)takeProp=-1;
                else if(WorldItem(takeProp)!=null&&NativeProps.GrabRetrieved(takeProp))takeProp=-1;
            }
            if(orderedKind>=0)
            {
                if(Time.unscaledTime>orderUntil)orderedKind=-1;
                else if(NativeCabaretClient.Tokens<beforeOrder){Notice(orderedKind==1&&Count(1)>bagBefore?L.T("Бенгальский огонь в сумке  •  7  взять в руку"):(orderedKind==TrainTicket?TicketName:Names[orderedKind])+L.T(" — возьмите с прилавка"));orderedKind=-1;}
            }
            float errorAt=NativeCabaretClient.LastErrorAt;
            if(errorAt>=requestAt&&errorAt-requestAt<3&&errorAt>reportedAt&&Time.unscaledTime-errorAt<2)
            {
                reportedAt=errorAt;
                string msg=NativeCabaretClient.LastError switch{
                    "festive_sold_out"=>L.T("Товар пока закончился"), "counter_full"=>L.T("Сначала освободите прилавок"),
                    "train_full"=>L.T("Все места заняты. Билет остался у вас"),
                    "ticket_in_quest"=>L.T("Билет можно использовать после выхода из комнаты задания"),
                    "slot_full"=>L.T("Этот слот уже занят"), "slot_changed"=>L.T("Содержимое слота изменилось"),
                    "item_lit"=>L.T("Дождитесь, пока огонь догорит"), "drop_blocked"=>L.T("Освободите место перед собой"),
                    "no_aim"=>L.T("Посмотрите на свободное место перед собой"), "already_holding"=>L.T("Сначала освободите руку"),
                    "out_of_reach"=>L.T("Подойдите ближе"),
                    "needs_fire"=>L.T("Поднесите маршмеллоу к огню"),"drink_out"=>L.T("Все чашки этого напитка сейчас у гостей — он подождёт в инвентаре"),
                    "needs_flame"=>askedKind==1?L.T("Подойдите ближе"):L.T("Поднесите фитиль к огню или к бенгальскому огню"),
                    "sparkler_lit"=>L.T("Дождитесь, пока огонь догорит"), // (an older world only)
                    "no_tree"=>L.T("Подойдите к ёлке в зале"), "twig_taken"=>L.T("Эта ветка уже занята"), "not_yours"=>L.T("Это чужой шар"),
                    "present_later"=>L.T("Этот подарок ждёт другого гостя: ваш следующий чуть позже"), "present_sat"=>L.T("На подарке сидят"), "present_wait"=>L.T("Сейчас под ёлку положат новые подарки — секунду"), "present_bag"=>L.T("Инвентарь полон: подарок подождёт, пока в нём найдётся место"),
                    "lantern_needs_sky"=>L.T("Фонарику нужно открытое небо — выйдите на улицу"), "fountain_no_room"=>L.T("Здесь фонтану тесно — найдите ровное место на улице или под высоким потолком"),
                    "postcards_off"=>L.T("Открытки на этот вечер отключены ведущим"), "postcard_empty"=>L.T("Напишите хотя бы слово"), "postcard_too_long"=>L.T("Слова не помещаются на открытке"),
                    "salutes_off"=>L.T("Фейерверки гостей на этот вечер отключены ведущим"), "salute_needs_sky"=>L.T("Фейерверку нужно открытое небо — выйдите на улицу, подальше от крыш и деревьев"), "salute_no_room"=>L.T("Здесь тесно — найдите ровное место на улице"),
                    "petards_off"=>L.T("Петарды на этот вечер отключены ведущим"), "petards_here"=>L.T("Здесь петарды зажигать нельзя"),
                    "shared_item"=>L.T("Сначала остальные должны отпустить предмет"),
                    "prop_busy"=>L.T("Предмет держит другой игрок"), "festive_cooldown"=>L.T("Дождитесь окончания эффекта"),
                    "festive_busy"=>L.T("Слишком много эффектов. Попробуйте ещё раз"), "no_tokens"=>L.T("Не хватает монет"),
                    "gift_pool_busy"=>L.T("Таких подарков сейчас слишком много в руках у гостей — попробуйте чуть позже"),
                    "cannot_use"=>L.T("Сейчас нельзя достать предмет"), _=>null
                };
                if(msg!=null)Notice(msg);
            }
        }
        void ClearPhysicalViews()
        {
            foreach(var view in physicalViews.Values)if(view.Model){view.Model.SetActive(false);Destroy(view.Model);}
            physicalViews.Clear();takeProp=orderedKind=-1;physicalUseFrame=-1;indexedItems=null;byProp.Clear();
        }
    }
}
