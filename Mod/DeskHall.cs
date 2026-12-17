using System.Collections.Generic;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== (2.30) Under «Люди», for the whole hall: how loud the hall's voices are (HostHall.Set: the main hall's
        // audience, not the host, the DJ or the stage) and the stage locked to the host and the DJ (HostHall.Lock).
        // Hidden on a world without them (state.host_hall absent).
        static readonly int[] HushSteps={100,50,25,0};
        readonly List<MenuButton> hushButtons=new List<MenuButton>();TextMeshProUGUI hushCaption,lockCaption;MenuButton lockButton;UnityEngine.UI.Image hallSplit;
        const float HallY=Main+262;
        void BuildHall(RectTransform root)
        {
            hallSplit=DeskKit.Box("Hall split",root,12,HallY-12,PeopleW,1,DeskKit.Line);
            hushCaption=kit.Text("Hush caption",root,14,HallY,96,11,10.5f,DeskKit.Dim);hushCaption.text=L.T("ГОЛОСА В ЗАЛЕ");
            float x=104;string[] words={"100%","50%","25%",L.T("тихо")};
            for(int i=0;i<HushSteps.Length;i++){int level=HushSteps[i];var b=kit.Button(root,words[i],()=>HostHall.Set(level),.44f);x+=kit.Place(b,x,HallY+6)+8;hushButtons.Add(b);}
            lockCaption=kit.Text("Lock caption",root,x+10,HallY,110,11,10.5f,DeskKit.Dim);
            lockButton=kit.Button(root,L.T("Закрыть"),()=>HostHall.Lock(!HostHall.Locked),.44f);kit.Place(lockButton,x+118,HallY+6);
        }
        void RefreshHall()
        {
            bool on=HostHall.Supported;DeskKit.Show(hallSplit,on);DeskKit.Show(hushCaption,on);DeskKit.Show(lockCaption,on);DeskKit.Show(lockButton,on);
            foreach(var b in hushButtons)DeskKit.Show(b,on);
            if(!on)return;
            int hush=HostHall.Hush;
            for(int i=0;i<hushButtons.Count;i++)DeskKit.Colour(hushButtons[i],HushSteps[i]==hush?DeskKit.Gold:new Color(.7f,.76f,.82f));
            DeskKit.Tint(hushCaption,hush<100?DeskKit.Gold:DeskKit.Dim);
            bool locked=HostHall.Locked;
            DeskKit.Say(lockCaption,locked?L.T("СЦЕНА ЗАКРЫТА"):L.T("СЦЕНА ОТКРЫТА"));DeskKit.Tint(lockCaption,locked?DeskKit.Gold:DeskKit.Dim);
            DeskKit.Relabel(lockButton,locked?L.T("Открыть"):L.T("Закрыть"));
        }
    }
}
