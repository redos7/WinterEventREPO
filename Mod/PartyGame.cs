using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // The server owns the roster, roles, timer and contacts. Read them directly
    // for prediction and input, even when a menu is hiding the HUD.
    [DefaultExecutionOrder(16120)]
    internal sealed class PartyGame : MonoBehaviour
    {
        internal static readonly Rect Pond = Rect.MinMaxRect(-9f,-57f,13f,-42.6f);
        static JObject State => NativeCabaretClient.Quest?["party"] as JObject;
        static int Me => CabaretNetwork.Actor;
        /// Guests are being signed up for a game and I could be one.
        internal static bool SignupOpen => (string)State?["phase"]=="signup" && CanJoin(StageRoles.Player(Me));
        static bool Live(JObject p) => (string)p?["phase"] is "hiding" or "play" or "break";
        internal static bool Has(JObject p,string list,int actor)
        {
            if (p?[list] is JArray ids)
                for (int i=0;i<ids.Count;i++) if ((int)ids[i]==actor) return true;
            return false;
        }
        /// Hide-and-seek or tag is being played: places, looking for somebody and calls are off for everybody.
        internal static bool Running => Live(State);
        internal static bool Playing => Live(State) && Has(State,"players",Me);
        internal static bool AtPond => Playing && (string)State["mode"]!="hide";
        internal static bool Concealed(int actor) => PrisonEscape.Secret(actor) || HideLocations && Has(State,"players",actor);
        internal static bool Blind => (string)State?["phase"]=="hiding" && Has(State,"chasers",Me);
        // Remote bodies that the server holds in place cannot be pushed
        // aside by prediction, just like riders anchored to a seat.
        internal static bool Held(int actor)
        {
            if(PrisonEscape.Stands(actor))return true;
            var p=State;
            return (string)p?["phase"] switch
            {
                "hiding"=>Has(p,"chasers",actor),
                "break"=>Has(p,"players",actor),
                "play"=>Has(p,"frozen",actor),
                _=>false
            };
        }
        internal static bool Blocked => Held(Me);
        internal static bool Boost => (string)State?["phase"]=="play" && (string)State["mode"]!="hide" && Has(State,"chasers",Me);
        /// What the legs are worth just now, for the prediction as for the server.
        internal static float Pace => Boost?1.08f:PrisonEscape.Pace;
        internal static bool HideLocations => Live(State) && (string)State["mode"]=="hide";

        internal static string Title(string mode) => mode=="hide" ? L.T("Прятки") : mode=="freeze" ? L.T("Заморозки") : L.T("Салки");
        internal static float TimeLeft(JObject p)
        {
            ulong end=(ulong?)p?["until"]??0, now=NativeCabaretClient.FestiveTick;
            return end>now ? (end-now)/NativeCabaretClient.TickHz : 0;
        }
        internal static int Remaining(JObject p) => Mathf.CeilToInt(TimeLeft(p));
        internal static bool PondPulse(out float power)
        {
            power=1;
            var p=State;
            if ((string)p?["phase"]!="play" || (string)p["mode"]=="hide") return false;
            float left=TimeLeft(p);
            if (left>10) return false;
            power=1.17f+.75f*Mathf.Cos(2*Mathf.PI*left);
            return true;
        }

        static void Send(JObject command) => NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",command}});
        // No highlight or changing prompt before a catch. Even when the camera is
        // beside a wall, it must not act as a detector for the person behind it.
        // The legacy wire position of a crouched guest is 0.5 m above the
        // floor, including while crawling in a much shorter capsule.
        static (Vector3 centre,float half) Body(JObject row)
        {
            var centre=StageRoles.V(row["position"]);
            if ((bool?)row["tumbling"]==true) return (centre,.30f);
            if ((bool?)row["crouched"]!=true) return (centre,.85f);
            float lift=(bool?)row["low"]==true ? NativeMotionPrediction.LowLift : 0;
            return (centre-Vector3.up*lift,.5f-lift);
        }

        static bool Clear(Vector3 eye,Vector3 at)
        {
            var ray=at-eye;
            var pc=PlayerController.instance;
            var avatar=PlayerAvatar.instance;
            foreach (var hit in Physics.RaycastAll(eye,ray.normalized,ray.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                var c=hit.collider;
                if (!c || pc && (c==pc.col || c.transform.IsChildOf(pc.transform)) ||
                    avatar && c.transform.IsChildOf(avatar.transform)) continue;
                return false;
            }
            return true;
        }

        static int AimedAt(JObject p,Vector3 aim)
        {
            var own=NativeCabaretClient.PlayerRow(Me);
            if (!(own?["position"] is JArray) || !(p["players"] is JArray players)) return 0;
            var self=Body(own);
            var eye=self.centre+Vector3.up*(self.half*.55f);
            float best=float.NegativeInfinity;
            int picked=0;
            foreach (int id in players)
            {
                if (id==Me || Has(p,"chasers",id)) continue;
                var row=NativeCabaretClient.PlayerRow(id);
                if (!(row?["position"] is JArray)) continue;
                var other=Body(row);
                var delta=other.centre-eye;
                float range=(other.centre-self.centre).magnitude;
                if (range>4.7f) continue;
                // The target is a body, so looking at its head counts too.
                float height=other.half*.8f;
                float along=Mathf.Max(0,Vector3.Dot(aim,delta));
                delta.y+=Mathf.Clamp(aim.y*along-delta.y,-height,height);
                float dot=Vector3.Dot(aim,delta.normalized);
                if (dot<.81915f) continue;
                // Keep a small allowance for a moving player on an older
                // motion sample, but never let them mask an in-range catch.
                float score=dot-.008f*range-(range>4?1:0);
                if (score>best && Clear(eye,other.centre+Vector3.up*(other.half*.55f))) { picked=id; best=score; }
            }
            return picked;
        }

        // This is called before the venue interaction dispatch. The same key
        // must never seat a seeker, pack snow, or pick up a prop on a miss.
        internal static bool Use(bool pressed)
        {
            if (!Playing) return false;
            var p=State;
            if (pressed && Application.isFocused && !WorldKeys.Typing && (string)p["mode"]=="hide" &&
                (string)p["phase"]=="play" && Has(p,"chasers",Me))
            {
                var camera=Camera.main;
                var aim=camera ? camera.transform.forward : Vector3.zero;
                int target=camera ? AimedAt(p,aim) : 0;
                if (target>0) NativeCabaretClient.CatchGuest(target,aim);
                else Miss();
            }
            return true;
        }

        static void Miss()=>SemiFunc.UIFocusText(L.T("Наведите прицел на игрока в пределах 4 м"),Color.white,DeskKit.Gold,1.2f);
        PartyEffects effects;
        GameObject overlay;
        RectTransform card;
        Image curtain,stripe,veil;
        TextMeshProUGUI title,role,timer,hint;
        string phase;
        int lastSecond=-1;
        float resultUntil,nextJoin,seenError;
        static readonly Color Midnight=new Color(.025f,.038f,.07f,1);

        // The same menu face and gold, red and frost accents as the host's desk.
        // The game presents its whole frame on its own overlay canvas at order 1 (UI/Canvas): the world
        // (Camera Main and Camera Top into Render Texture Main) and over it the HUD Canvas with the menus
        // (Camera Overlay into Render Texture Overlay). The round card sorts above that frame and below the
        // mod's panels (5+). The seeker's blindfold and the frozen tint go into the HUD Canvas itself, behind
        // its HUD and Menu Holder: they hide the world, and the Esc menu still opens over the black.
        void Build()
        {
            overlay=new GameObject("Estate game",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            overlay.layer=5;
            overlay.transform.SetParent(transform,false);
            var canvas=overlay.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=3;
            var scale=overlay.GetComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1280,720);
            scale.matchWidthOrHeight=1;
            curtain=DeskKit.Box("Curtain",overlay.transform,0,0,0,0,Midnight);
            var full=curtain.rectTransform;
            full.anchorMin=Vector2.zero; full.anchorMax=Vector2.one;
            full.offsetMin=full.offsetMax=Vector2.zero;
            card=DeskKit.Box("Round",overlay.transform,0,0,440,88,DeskKit.Faded(Midnight,.92f)).rectTransform;
            card.pivot=new Vector2(.5f,.5f);
            stripe=DeskKit.Box("Role",card,0,0,4,88,DeskKit.Gold);
            var menu=Resources.FindObjectsOfTypeAll<MenuButton>().Select(b=>b?b.GetComponentInChildren<TextMeshProUGUI>(true):null).FirstOrDefault(t=>t&&t.font);
            var face=DjHud.Alphabet(menu ? menu.font : Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().FirstOrDefault(t=>t&&t.font)?.font);
            TextMeshProUGUI Line(string name,float x,float y,float w,float h,float size,TextAlignmentOptions align)
            {
                var node=DeskKit.Node(name,card,x,y,w,h);
                var t=node.gameObject.AddComponent<TextMeshProUGUI>();
                if (face) t.font=face;
                t.enableAutoSizing=true; t.fontSizeMin=13; t.fontSizeMax=size;
                t.alignment=align; t.textWrappingMode=TextWrappingModes.NoWrap;
                t.raycastTarget=false; t.richText=false; t.overflowMode=TextOverflowModes.Ellipsis;
                t.color=DeskKit.Ink;
                return t;
            }
            title=Line("Game",18,5,308,24,16,TextAlignmentOptions.MidlineLeft);
            role=Line("Task",18,26,308,32,24,TextAlignmentOptions.MidlineLeft);
            timer=Line("Time",325,7,98,48,34,TextAlignmentOptions.MidlineRight);
            hint=Line("Hint",18,55,406,28,18,TextAlignmentOptions.MidlineLeft);
        }

        // Behind everything of the game's HUD Canvas, a little larger than it on every side.
        Image Veil()
        {
            var hud=HUDCanvas.instance;
            if (!hud) return null;
            if (veil && veil.transform.parent==hud.transform) return veil;
            if (veil) Destroy(veil.gameObject);
            var go=new GameObject("Estate game blindfold",typeof(RectTransform),typeof(Image));
            go.layer=hud.gameObject.layer;
            var rect=(RectTransform)go.transform;
            rect.SetParent(hud.transform,false);
            rect.SetAsFirstSibling();
            rect.anchorMin=Vector2.zero; rect.anchorMax=Vector2.one;
            rect.offsetMin=new Vector2(-400,-400); rect.offsetMax=new Vector2(400,400);
            veil=go.GetComponent<Image>();
            veil.raycastTarget=false;
            veil.color=Midnight;
            go.SetActive(false);
            return veil;
        }

        void Hide()
        {
            if (overlay && overlay.activeSelf) overlay.SetActive(false);
            if (veil && veil.gameObject.activeSelf) veil.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (veil) Destroy(veil.gameObject);
        }

        void OnDisable()
        {
            Hide();
            effects?.Dispose(); effects=null;
            phase=null;
        }

        void LateUpdate()
        {
            var p=State;
            int me=NativeCabaretClient.Viewing && p!=null ? Me : 0;
            var next=(string)p?["phase"];
            bool member=me!=0 && Has(p,"players",me);
            bool signup=next=="signup";
            if (next!=phase)
            {
                // A finished score may stay at the desk. Show it only once on
                // participants' screens, then get out of the way of the next event.
                resultUntil=next=="over" && phase!=null ? Time.unscaledTime+8 : 0;
                lastSecond=-1;
                seenError=NativeCabaretClient.LastErrorAt;
                phase=next;
            }
            // The host and operator can follow the match and film it without joining the roster.
            bool staff=me!=0 && PlayerList.Role(NativeCabaretClient.PlayerRow(me)) is "host" or "operator";
            if ((member || staff) && Live(p))
            {
                effects??=new PartyEffects(transform);
                effects.Frame(p,me,Remaining(p));
            }
            else
            {
                effects?.Dispose(); effects=null;
            }
            if (me==0 || !(signup ? CanJoin(NativeCabaretClient.PlayerRow(me)) || member : member && (Live(p) || Time.unscaledTime<resultUntil)))
            {
                Hide();
                return;
            }

            if (!overlay) Build();
            if (!overlay.activeSelf) overlay.SetActive(true);
            bool focused=Cursor.lockState==CursorLockMode.Locked && !Cursor.visible && Application.isFocused;
            bool frozen=Live(p) && Has(p,"frozen",me);
            bool blind=Blind;
            var color=blind ? Midnight : new Color(.19f,.67f,1,.24f);
            var inside=blind||frozen ? Veil() : veil;
            if (inside)
            {
                if (inside.gameObject.activeSelf!=(blind||frozen)) inside.gameObject.SetActive(blind||frozen);
                if (blind||frozen) { inside.color=color; inside.transform.SetAsFirstSibling(); }
            }
            // Without the game's HUD (never seen in the estate) cover the whole frame from above instead.
            DeskKit.Show(curtain,(blind||frozen) && !inside);
            if ((blind||frozen) && !inside) curtain.color=color;
            DeskKit.Show(card,focused);
            int seconds=Remaining(p);
            if (!focused) return;
            if (signup && Time.unscaledTime>nextJoin && !WorldKeys.Typing &&
                (Input.GetKeyDown(KeyCode.P) || UnityEngine.InputSystem.Keyboard.current?.pKey.wasPressedThisFrame==true || Pad.Down(PadKey.Party)))
            {
                nextJoin=Time.unscaledTime+.45f;
                Send(new JObject{{"do","party_join"},{"join",!member}});
            }
            if (NativeCabaretClient.LastErrorAt>seenError)
            {
                seenError=NativeCabaretClient.LastErrorAt;
                var error=NativeCabaretClient.LastError;
                if (error=="party_miss" || error=="party_catch") Miss();
                else if (error?.StartsWith("party_",StringComparison.Ordinal)==true)
                    NoticeCards.Show(NoticeIcon.Trouble,QuestConsole.Refusal(error),null,NoticeSound.Trouble,"party");
            }
            // Refresh on a clock edge, a role change or a new roster. The
            // network can replace a snapshot every frame without changing it.
            int count=(p["players"] as JArray)?.Count??0;
            int hunters=(p["chasers"] as JArray)?.Count??0;
            int ice=(p["frozen"] as JArray)?.Count??0;
            var status=(member,Has(p,"chasers",me),frozen,Has(p,"immune",me),count,hunters,ice,
                (int?)p["round"]??0,(string)p["mode"],(int?)p["loser"]??0);
            if (lastSecond!=seconds || !status.Equals(lastStatus))
            {
                lastSecond=seconds; lastStatus=status;
                Draw(p,seconds,member,blind,frozen);
            }
        }

        (bool,bool,bool,bool,int,int,int,int,string,int) lastStatus;
        internal static bool CanJoin(JObject row)
        {
            return row!=null && PlayerList.Plays(PlayerList.Role(row)) && (bool?)row["role"]?["flying"]!=true &&
                row["wing"]?.Type!=JTokenType.Integer && row["seat"]?.Type!=JTokenType.Integer &&
                (bool?)row["riding"]!=true && (bool?)row["removed"]!=true;
        }
        static string Name(int actor) => PlayerList.Short((NativeCabaretClient.NameFor(actor)??("#"+actor)).Replace('\n',' ').Replace('\r',' '),18);

        void Draw(JObject p,int seconds,bool member,bool blind,bool frozen)
        {
            string mode=(string)p["mode"];
            bool hide=mode=="hide", tag=mode=="tag", chaser=Has(p,"chasers",Me);
            bool ready=phase=="break", finished=phase=="over", signup=phase=="signup";
            int count=(p["players"] as JArray)?.Count??0;
            int hunters=(p["chasers"] as JArray)?.Count??0;
            int ice=(p["frozen"] as JArray)?.Count??0;
            int loser=(int?)p["loser"]??0;
            bool middle=blind||ready||finished;
            card.anchorMin=card.anchorMax=new Vector2(.5f,middle?.5f:1);
            card.anchoredPosition=new Vector2(0,middle?0:-62);
            Color tint=chaser ? DeskKit.Hot : frozen ? DeskKit.Cold : DeskKit.Gold;
            string game=Title(mode);
            string task,tip,clock=seconds/60+":"+(seconds%60).ToString("00");
            if (signup)
            {
                task=member ? L.T("Вы записаны") : L.T("Открыта запись");
                tip=member ? L.T("[P] Отказаться от участия") : L.T("[P] Присоединиться к игре");
                clock=count+"/"+(tag?16:30);
                tint=member ? DeskKit.Go : DeskKit.Gold;
            }
            else if (finished)
            {
                bool won=Has(p,"winners",Me);
                tint=won ? DeskKit.Go : DeskKit.Gold;
                task=won ? L.T("Победа!") : L.T("Игра окончена");
                clock=tag ? loser!=Me ? "+2" : "" : won ? "+5" : "";
                if (tag) tip=loser>0 ? L.F("Звезда в конце матча у {0}",Name(loser)) : L.T("Водящий покинул игру");
                else if (hide) tip=count==hunters ? L.T("Искатели нашли всех") : L.F("Остались незамеченными · {0}",count-hunters);
                else tip=count==hunters+ice ? L.T("Все игроки заморожены") : L.T("Побеждают убегающие");
            }
            else
            {
                if (tag) game+=L.F(" · Раунд {0}/3",(int?)p["round"]??1);
                if (ready || blind) clock=seconds.ToString();
                if (hide)
                {
                    task=chaser ? L.T("Вы ищете") : phase=="hiding" ? L.T("Прячьтесь!") : L.T("Вас ещё не нашли");
                    game+=L.F(" · Осталось найти {0}",count-hunters);
                    tip=blind ? L.T("Подождите, пока все спрячутся") :
                        phase=="hiding" ? L.T("Укройтесь в усадьбе до начала поиска") :
                        chaser ? L.F("[{0}] Поймать в пределах 4 м",CabaretPlugin.UseName) :
                        seconds<=30 ? L.T("Вас выдаёт звон колокольчиков!") : L.T("Следы на снегу могут вас выдать");
                }
                else
                {
                    if (!tag) game+=L.F(" · Заморожено {0}/{1}",ice,count-hunters);
                    task=chaser ? L.T("Вы водите") : frozen ? L.T("Вы заморожены") :
                        Has(p,"immune",Me) ? L.T("У вас защита") : L.T("Убегайте!");
                    tip=ready ? tag && (int?)p["round"]>1 ?
                            loser==Me ? L.T("Вы проиграли раунд. Приготовьтесь!") :
                            loser>0 ? L.F("+2 очка · Звезда осталась у {0}",Name(loser)) :
                            L.T("+2 очка · Водящий покинул игру") :
                            L.T("Оставайтесь внутри огней у пруда") :
                        tag ? chaser ? L.T("Коснитесь игрока, чтобы передать звезду") : L.T("Не дайте водящему передать вам звезду") :
                        chaser ? L.T("Коснитесь всех, чтобы заморозить их") :
                        frozen ? L.T("Вас разморозит касание товарища") : L.T("Касайтесь замороженных, чтобы спасти их");
                }
            }
            DeskKit.Say(title,game); DeskKit.Say(role,task);
            DeskKit.Say(timer,clock); DeskKit.Say(hint,Pad.Hint(tip));
            DeskKit.Tint(role,tint); DeskKit.Tint(stripe,tint);
            DeskKit.Tint(timer,phase=="play" && seconds<=10 ? DeskKit.Hot : tint);
        }
    }
}
