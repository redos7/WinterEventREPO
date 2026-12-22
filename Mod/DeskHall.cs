using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== (2.30) «Зал» on «Люди», under the list in both views: how loud the main hall's voices are (HostHall.Set:
        // the audience, not the host, the DJ or the stage) and the stage locked to the host and the DJ (HostHall.Lock).
        // A titled plate in the desk's style: four lit segments for the voices, the stage's state with its action.
        // Hidden on a world without them (state.host_hall absent).
        static readonly int[] HushSteps={100,50,25,0};
        readonly List<(MenuButton button,Image back)> hushButtons=new List<(MenuButton,Image)>();
        TextMeshProUGUI hushCaption,hushNote,lockCaption,lockState,hallTitle;MenuButton lockButton;Image hallPlate,hallSplit,lockBack,lockLamp;
        const float HallY=Main+220,HallH=44,HallRow1=HallY+13,HallRow2=HallY+32;
        // (2.34.29) Who has a pass to the stage (HostHall.Passes), after the stage's state: a chip a name, × takes it back.
        const int PassChips=5;const float PassScale=.42f;
        readonly List<(MenuButton button,Image back)> passChips=new List<(MenuButton,Image)>();readonly string[] passNames=new string[PassChips];
        TextMeshProUGUI passCaption,passMore;
        void BuildHall(RectTransform root)
        {
            hallPlate=DeskKit.Box("Hall plate",root,12,HallY,W-24,HallH,DeskKit.Panel);
            hallTitle=kit.Text("Hall title",root,22,HallY+HallH/2,60,16,15,DeskKit.Ink);hallTitle.fontStyle=FontStyles.Bold;hallTitle.text=L.T("ЗАЛ");
            hallSplit=DeskKit.Box("Hall split",root,74,HallY+6,1,HallH-12,DeskKit.Line);
            hushCaption=kit.Text("Hush caption",root,84,HallRow1,112,11,11,DeskKit.Dim);hushCaption.text=L.T("Голоса гостей");
            float x=200;string[] words={"100%","50%","25%",L.T("Тихо")};
            for(int i=0;i<HushSteps.Length;i++)
            {
                int level=HushSteps[i];var b=kit.Button(root,words[i],()=>HostHall.Set(level),.46f);float bw=Mathf.Max(34,CabaretPauseMenu.Fit(b,kit.Type)*.46f);
                var back=DeskKit.Box("Hush segment",root,x,HallRow1-8,bw+12,16,DeskKit.PanelHi);back.transform.SetSiblingIndex(b.transform.GetSiblingIndex());
                kit.Place(b,x+6+(bw-CabaretPauseMenu.Fit(b,kit.Type)*.46f)/2,HallRow1);x+=bw+14;hushButtons.Add((b,back));
            }
            hushNote=kit.Text("Hush note",root,x+8,HallRow1,W-20-x-8,11,10,DeskKit.Dim);hushNote.text=L.T("кроме ведущего, диджея и тех, кто на сцене");
            lockCaption=kit.Text("Lock title",root,84,HallRow2,112,11,11,DeskKit.Dim);lockCaption.text=L.T("Сцена");
            lockLamp=DeskKit.Box("Lock lamp",root,200,HallRow2-4,8,8,DeskKit.Go);
            lockState=kit.Text("Lock caption",root,214,HallRow2,300,12,12,DeskKit.Ink);
            lockButton=kit.Button(root,L.T("Закрыть сцену"),()=>HostHall.Lock(Wanted.Not("stage lock",HostHall.Locked)),.46f);
            lockBack=DeskKit.Box("Lock button",root,0,HallRow2-8,10,16,DeskKit.PanelHi);lockBack.transform.SetSiblingIndex(lockButton.transform.GetSiblingIndex());
            passCaption=kit.Text("Pass caption",root,0,HallRow2,90,11,10,DeskKit.Dim);
            for(int i=0;i<PassChips;i++)
            {
                int k=i;var b=kit.Button(root,"…",()=>TakePass(passNames[k]),PassScale);
                var back=DeskKit.Box("Pass chip",root,0,HallRow2-8,10,16,DeskKit.PanelHi);back.transform.SetSiblingIndex(b.transform.GetSiblingIndex());passChips.Add((b,back));
            }
            passMore=kit.Text("Pass more",root,0,HallRow2,40,11,10,DeskKit.Dim);
        }
        /// (2.34.30) A pass taken back from somebody standing on the closed stage sets them down in front of it at once:
        /// asked first. Anybody else loses nothing that the same chip would not give back.
        void TakePass(string name)
        {
            if(name==null)return;var p=HostHall.Passes?.FirstOrDefault(x=>(string)x["name"]==name);
            int actor=p?["actor"]!=null&&p["actor"].Type==JTokenType.Integer?(int)p["actor"]:0;
            if(HostHall.HeldByPass(actor))Confirmed("pass"+name,L.T("забрать пропуск: ")+Name(actor)+L.T(" сейчас на закрытой сцене и сразу окажется в зале"),()=>HostHall.Unpass(name));
            else HostHall.Unpass(name);
        }
        /// A text line's rect moved (kit.Text's own placing: y is the line's middle).
        static void PutLine(TextMeshProUGUI t,float x,float y,float w,float h)=>DeskKit.Put(t.rectTransform,x,y-h/2-6,w,h+12);
        void RefreshHall()
        {
            bool on=HostHall.Supported;
            foreach(var g in new Component[]{hallPlate,hallTitle,hallSplit,hushCaption,hushNote,lockCaption,lockState,lockLamp,lockBack})DeskKit.Show(g,on);
            DeskKit.Show(lockButton,on);foreach(var (b,back) in hushButtons){DeskKit.Show(b,on);DeskKit.Show(back,on);}
            var passes=on?HostHall.Passes:null;
            DeskKit.Show(passCaption,passes!=null);
            if(!on){foreach(var (b,back) in passChips){DeskKit.Enable(b,false);DeskKit.Show(back,false);}DeskKit.Show(passMore,false);return;}
            int hush=HostHall.Hush;
            foreach(var (b,back) in hushButtons){bool lit=HushSteps[hushButtons.FindIndex(h=>h.button==b)]==hush;DeskKit.Colour(b,lit?DeskKit.Gold:new Color(.7f,.76f,.82f));DeskKit.Tint(back,lit?new Color(1f,.84f,.42f,.24f):DeskKit.PanelHi);}
            DeskKit.Tint(hushCaption,hush<100?DeskKit.Gold:DeskKit.Dim);
            bool locked=HostHall.Locked;
            DeskKit.Say(lockState,locked?passes!=null&&passes.Count>0?L.T("Закрыта — ведущий, диджей и"):L.T("Закрыта — только ведущий и диджей"):L.T("Открыта — заходят все"));DeskKit.Tint(lockState,locked?DeskKit.Gold:DeskKit.Ink);
            DeskKit.Tint(lockLamp,locked?DeskKit.Hot:DeskKit.Go);
            DeskKit.Relabel(lockButton,locked?L.T("Открыть сцену"):L.T("Закрыть сцену"));DeskKit.Colour(lockButton,locked?DeskKit.Gold:DeskKit.Ink);
            float bw=CabaretPauseMenu.Fit(lockButton,kit.Type)*.46f;float bx=W-20-bw-6;kit.Place(lockButton,bx,HallRow2);
            DeskKit.Put(lockBack.rectTransform,bx-6,HallRow2-8,bw+12,16);DeskKit.Tint(lockBack,locked?new Color(1f,.84f,.42f,.30f):new Color(.55f,.68f,.9f,.18f));
            // The passes, after the state's words, up to the button: as many chips as fit, then «+N».
            float x=214+lockState.GetPreferredValues(lockState.text).x+12,limit=bx-14;
            int count=passes?.Count??0;
            if(passes!=null)
            {
                DeskKit.Say(passCaption,count==0?L.T("пропуск: никому · выберите гостя"):locked?L.T("по пропуску:"):L.T("пропуск:"));
                float cw=passCaption.GetPreferredValues(passCaption.text).x;PutLine(passCaption,x,HallRow2,cw+4,11);x+=cw+8;
                DeskKit.Tint(passCaption,count>0&&locked?DeskKit.Gold:DeskKit.Dim);
            }
            int shown=0;
            for(int i=0;i<PassChips;i++)
            {
                var (b,back)=passChips[i];bool show=false;
                if(i<count)
                {
                    var p=passes[i];string name=(string)p["name"]??"";bool here=p["actor"]!=null&&p["actor"].Type==JTokenType.Integer;
                    DeskKit.Relabel(b,Sure("pass"+name,Short(name,12)+" ×"));float w=CabaretPauseMenu.Fit(b,kit.Type)*PassScale;
                    bool room=x+w+12<=limit-(i<count-1?30:0);
                    if(room)
                    {
                        show=true;passNames[i]=name;kit.Place(b,x+6,HallRow2);DeskKit.Put(back.rectTransform,x,HallRow2-8,w+12,16);
                        DeskKit.Colour(b,here?DeskKit.Ink:new Color(.55f,.58f,.62f));DeskKit.Tint(back,here?new Color(.42f,.86f,.55f,.20f):DeskKit.PanelHi);
                        x+=w+16;shown++;
                    }
                }
                if(!show)passNames[i]=null;
                DeskKit.Enable(b,show);DeskKit.Show(back,show);
            }
            bool more=count>shown;DeskKit.Show(passMore,more);
            if(more){DeskKit.Say(passMore,"+"+(count-shown));PutLine(passMore,x,HallRow2,30,11);}
        }
    }
}
