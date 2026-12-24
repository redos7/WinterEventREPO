using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== «+30 с», «+1 мин», «+3 мин» on a running room (the world's quest_time.rs): on its card under the team's line,
        // and beside the clock of the enlarged room. The world checks the role, the steps and the ten minutes a run may be
        // given; `added` on the room's row says how much it was. A world without "quest_time" shows no buttons and the cards
        // keep their old lines.
        static bool TimeSupported=>NativeCabaretClient.Implements("quest_time");
        static readonly int[] TimeSteps={30,60,180};const int TimeMost=600;
        static uint timePress=(uint)UnityEngine.Random.Range(1,int.MaxValue/2);static string timeWhat;static float timeAt=-10;
        /// Two clicks closer than this are a double click (one press); slower ones are pressed on purpose and add up.
        const float TimeSame=.25f;
        static string TimeWord(int seconds)=>seconds==30?L.T("+30 с"):seconds==60?L.T("+1 мин"):L.T("+3 мин");
        MenuButton[] TimeButtons(Transform parent,float scale)=>TimeSteps.Select(s=>{var b=kit.Button(parent,TimeWord(s),()=>{},scale);DeskKit.Enable(b,false);return b;}).ToArray();
        static void AddTime(string room,ulong begun,int seconds)
        {
            string what=room+"@"+begun+"+"+seconds;
            if(what!=timeWhat||Time.unscaledTime-timeAt>=TimeSame){unchecked{timePress++;}timeWhat=what;timeAt=Time.unscaledTime;}
            Do(new JObject{{"do","time"},{"room",room},{"seconds",seconds},{"press",(long)timePress},{"begun",begun}});
        }
        /// The three buttons of one room: shown while it is played (not in its finale), dim when the world would refuse the step.
        static void ShowTime(MenuButton[] buttons,JObject run,string room)
        {
            bool on=TimeOpen(run);
            for(int i=0;i<buttons.Length;i++)
            {
                DeskKit.Enable(buttons[i],on);if(!on)continue;
                int seconds=TimeSteps[i];ulong begun=(ulong)run["begun"];
                DeskKit.Colour(buttons[i],((int?)run["added"]??0)+seconds>TimeMost?DeskKit.Dim:DeskKit.Cold);
                // Bound once a run, not at every refresh: the page is rewritten four times a second under a pressed button.
                string bound="Time "+seconds+" "+room+"@"+begun;if(buttons[i].name==bound)continue;
                buttons[i].name=bound;DeskKit.Rebind(buttons[i],()=>AddTime(room,begun,seconds));
            }
        }
        /// Z, X, C: the same three by the keyboard, for the enlarged room or the card under the pointer.
        void TimeKeys(int index)
        {
            if(index<0||Typing||Pad.On||!SemiFunc.NoTextInputsActive())return;
            var run=(NativeCabaretClient.Quest?["rooms"] as JArray)?.ElementAtOrDefault(index) as JObject;
            if(!TimeOpen(run))return;
            var keys=UnityEngine.InputSystem.Keyboard.current;
            for(int i=0;i<TimeSteps.Length;i++)
                if(Input.GetKeyDown(TimeLegacy[i])||keys!=null&&keys[TimeKey[i]].wasPressedThisFrame){kit.Click();AddTime((string)run["id"],(ulong)run["begun"],TimeSteps[i]);return;}
        }
        static readonly KeyCode[] TimeLegacy={KeyCode.Z,KeyCode.X,KeyCode.C};
        static readonly UnityEngine.InputSystem.Key[] TimeKey={UnityEngine.InputSystem.Key.Z,UnityEngine.InputSystem.Key.X,UnityEngine.InputSystem.Key.C};
        static bool TimeOpen(JObject run)=>TimeSupported&&((int?)run?["team"]??0)!=0&&!(run["finale"] is JObject)&&run["begun"]!=null;
        /// « · +1:30»: what the host has added to a run, or to one that is over ("" for none).
        static string Added(JToken run){int added=(int?)run?["added"]??0;return added>0?" · +"+Clock(added):"";}
        static void Line(TextMeshProUGUI t,float y){var r=t.rectTransform;r.anchoredPosition=new Vector2(r.anchoredPosition.x,-(y-r.sizeDelta.y/2));}
        /// A card's lines: as ever, or closer together to make room for the time buttons.
        void LayCardLines(Card c,bool timed)
        {
            Line(c.Title,timed?6:9);Line(c.State,timed?18:24);Line(c.Line,timed?28:38);
            if(!timed)return;
            float w=c.Rect.rect.width,all=c.Time.Sum(b=>CabaretPauseMenu.Fit(b,kit.Type)*TimeScale),gap=Mathf.Min(9,(w-14-all)/(c.Time.Length-1)),x=8;
            foreach(var b in c.Time)x+=kit.Place(b,x,37.5f)+gap;
        }
        const float TimeScale=.42f;
        internal static string TimeRefusal(string code)
        {
            switch(code)
            {
                case "room_ended":return L.T("Комната уже закончилась — время не добавлено");
                case "room_idle":return L.T("Эта комната сейчас не идёт");
                case "time_most":return L.T("Больше нельзя: за одну игру можно добавить до 10 минут");
                case "invalid_time":return L.T("Добавить можно 30 секунд, 1 или 3 минуты");
                default:return null;
            }
        }
    }
    internal sealed partial class QuestRooms
    {
        // ---- the host added time: the team in the room reads it in its mission line, beside the clock that has just jumped.
        // It is read off the growth of `added`, so presses in quick succession are told as their sum and somebody who comes
        // in later is told nothing.
        const float TimeNotice=4f;
        string timeRun,timeNotice;int timeSeen,timeBurst;float timeUntil=-1;
        /// For the probe: the last words and when they were said.
        internal static string LastTimeNotice;internal static float LastTimeNoticeAt=-100;
        void TimeCue(View view,JObject run,string id)
        {
            int added=(int?)run["added"]??0;
            if(timeRun!=id){timeRun=id;timeSeen=added;timeBurst=0;timeUntil=-1;return;}
            if(added<=timeSeen)return;
            timeBurst=(Time.unscaledTime<timeUntil?timeBurst:0)+added-timeSeen;timeSeen=added;timeUntil=Time.unscaledTime+TimeNotice;
            timeNotice=L.T("Ведущий добавил ")+TimeWords(timeBurst);LastTimeNotice=timeNotice;LastTimeNoticeAt=Time.unscaledTime;
            // The belfry and the loom are listened to: words and light only.
            if(view.Type!="simon"&&view.Type!="loom")Chime(true);
            Flash(view,Gold);
            Debug.Log("[Native Cabaret] QUEST CUE time "+view.Id+" +"+timeBurst+" s ("+added+" added)");
        }
        internal static string TimeWords(int seconds)
        {
            int minutes=seconds/60,rest=seconds%60;
            string m=minutes>0?L.N(minutes,L.T("минуту|минуты|минут")):"",s=rest>0?L.N(rest,L.T("секунду|секунды|секунд")):"";
            return m+(m.Length>0&&s.Length>0?" ":"")+s;
        }
    }
}
