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
        // ======== (2.34) Coins by the host's hand, on «Люди» (the world's host_coins.rs): for the one picked −5 −1 +1 +5 +10
        // and a small amount typed in; «всем в зале» turns the same buttons to everybody in the hall but the host (10 each
        // at most, asked twice). The world checks the role, the limits (100 a press, 10 each to everybody, presses a
        // second) and never takes a wallet below 0; every change is a line of the history (kind "coins").
        static bool CoinsSupported=>NativeCabaretClient.Implements("host_coins");
        static bool coinsAll;static uint coinPress=(uint)UnityEngine.Random.Range(1,int.MaxValue/2);
        static string coinWhat;static float coinAt=-10;const float CoinSame=.5f;
        const int CoinsMost=100,CoinsAllMost=10;
        static readonly int[] CoinSteps={-5,-1,1,5,10};
        TextMeshProUGUI coinCaption;MenuButton coinAll,coinGive;readonly List<(int delta,MenuButton button)> coinButtons=new List<(int,MenuButton)>();
        DeskField coinAmount;string coinTyped="";
        TextMeshProUGUI pickTeamCaption;
        const float CoinRow=Main+139;
        void BuildCoins(RectTransform root,float px,float pw)
        {
            coinCaption=kit.Text("Coins caption",root,px+8,Main+124,pw-80,11,10,DeskKit.Dim);
            coinAll=kit.Button(root,L.T("всем в зале"),()=>{coinsAll=Wanted.Not("coins all",coinsAll);Refresh(true);},.42f);
            kit.Place(coinAll,px+pw-8-CabaretPauseMenu.Fit(coinAll,kit.Type)*.42f,Main+124);
            float x=px+8;
            foreach(int d in CoinSteps){int step=d;var b=kit.Button(root,CoinLabel(d),()=>Coins(step),.46f);x+=kit.Place(b,x,CoinRow)+7;coinButtons.Add((d,b));}
            x+=3;
            coinAmount=new DeskField(kit,root,"Coin amount","…",x,CoinRow-7,30,14,3,s=>{string digits=new string(s.Where(char.IsDigit).ToArray());if(digits!=s)coinAmount.Set(digits);coinTyped=digits;Refresh(true);});
            coinGive=kit.Button(root,L.T("Дать"),()=>{if(int.TryParse(coinTyped,out int n)&&n>0)Coins(n);},.46f);kit.Place(coinGive,x+36,CoinRow);
        }
        static string CoinLabel(int d)=>(d>0?"+":"−")+Math.Abs(d);
        void Coins(int delta)
        {
            if(!host||delta==0)return;
            if(coinsAll)
            {
                delta=Mathf.Clamp(delta,-CoinsAllMost,CoinsAllMost);int d=delta;
                Confirmed("coins_all"+d,d>0?L.T("дать всем в зале: +")+d+L.T(" каждому"):L.T("забрать у всех в зале: −")+(-d)+L.T(" у каждого"),()=>SendCoins(d,true,0));
                return;
            }
            if(picked==0)return;
            SendCoins(Mathf.Clamp(delta,-CoinsMost,CoinsMost),false,picked);
        }
        static void SendCoins(int delta,bool all,int actor)
        {
            // (2.34.30) The second press of a double click carries the first one's number: the world serves a number once.
            string what=delta+(all?" all":" "+actor);
            if(what!=coinWhat||Time.unscaledTime-coinAt>=CoinSame){unchecked{coinPress++;}coinWhat=what;coinAt=Time.unscaledTime;}
            Do(new JObject{{"do","coins"},{"delta",delta},{"to",all?"all":"player"},{"actor",actor},{"press",(long)coinPress}});
        }
        void FrameCoins(){coinAmount?.Frame();}
        /// The last coins I gave, while the world still shows them: «+5 → Анна (стало 8)», «всем +2 · 14 чел.».
        static string CoinNote()
        {
            var note=(NativeCabaretClient.Quest?["coin_gifts"] as JArray)?.LastOrDefault(n=>(int)n["by"]==CabaretNetwork.Actor);
            if(note==null)return null;
            var given=note["given"] as JArray;if(given==null||given.Count==0)return null;
            int delta=(int)note["delta"];
            if((bool?)note["all"]==true)return (delta>0?L.T("Выдано всем: "):L.T("Забрано у всех: "))+CoinLabel(delta)+" · "+Num(given.Count,L.T("игрок"),L.T("игрока"),L.T("игроков"));
            int who=(int)given[0][0],moved=(int)given[0][1];
            return (moved>0?L.T("Выдано "):L.T("Забрано "))+CoinLabel(moved)+" · "+Short(Name(who),14);
        }
        void RefreshCoins(JObject me)
        {
            bool on=CoinsSupported&&host&&me!=null;
            DeskKit.Show(coinCaption,on);DeskKit.Enable(coinAll,on);DeskKit.Enable(coinGive,on);DeskKit.Show(coinAmount.Area,on);
            foreach(var (_,b) in coinButtons)DeskKit.Enable(b,on);
            // The hint about roles and teams goes to the team caption's line while the coins take its place.
            DeskKit.Show(pickHint,!on);
            string hint=pickHint.text;
            DeskKit.Say(pickTeamCaption,on&&hint.Length>0?hint:L.T("КОМАНДА — нажмите или перетащите строку"));
            if(!on)return;
            int wallet=(int?)me["tokens"]??0;int others=Players.Count(p=>(int)p["actor"]!=CabaretNetwork.Actor);
            string note=CoinNote();
            bool asking=confirming?.StartsWith("coins_all")==true;
            if(asking)note=L.T("Ещё раз — ")+confirmWhat;
            DeskKit.Say(coinCaption,note??(coinsAll?L.T("МОНЕТЫ ВСЕМ · ")+others+L.T(" чел. · до 10 каждому"):L.T("МОНЕТЫ · в кошельке ")+MapCoins.Count(wallet)));
            DeskKit.Tint(coinCaption,asking?DeskKit.Gold:note!=null?DeskKit.Go:coinsAll?DeskKit.Gold:DeskKit.Dim);
            DeskKit.Colour(coinAll,coinsAll?DeskKit.Gold:new Color(.7f,.76f,.82f));
            foreach(var (d,b) in coinButtons)
            {
                bool empty=!coinsAll&&d<0&&wallet==0;
                DeskKit.Colour(b,empty?new Color(.45f,.48f,.52f):d>0?DeskKit.Go:new Color(1f,.55f,.48f));
            }
            int.TryParse(coinTyped,out int typed);int most=coinsAll?CoinsAllMost:CoinsMost;
            if(typed>most){coinTyped=most.ToString();coinAmount.Set(coinTyped);typed=most;}
            DeskKit.Colour(coinGive,typed>0?DeskKit.Go:new Color(.45f,.48f,.52f));
        }
    }
}
