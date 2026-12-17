using System.Collections.Generic;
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
            lockButton=kit.Button(root,L.T("Закрыть сцену"),()=>HostHall.Lock(!HostHall.Locked),.46f);
            lockBack=DeskKit.Box("Lock button",root,0,HallRow2-8,10,16,DeskKit.PanelHi);lockBack.transform.SetSiblingIndex(lockButton.transform.GetSiblingIndex());
        }
        void RefreshHall()
        {
            bool on=HostHall.Supported;
            foreach(var g in new Component[]{hallPlate,hallTitle,hallSplit,hushCaption,hushNote,lockCaption,lockState,lockLamp,lockBack})DeskKit.Show(g,on);
            DeskKit.Show(lockButton,on);foreach(var (b,back) in hushButtons){DeskKit.Show(b,on);DeskKit.Show(back,on);}
            if(!on)return;
            int hush=HostHall.Hush;
            foreach(var (b,back) in hushButtons){bool lit=HushSteps[hushButtons.FindIndex(h=>h.button==b)]==hush;DeskKit.Colour(b,lit?DeskKit.Gold:new Color(.7f,.76f,.82f));DeskKit.Tint(back,lit?new Color(1f,.84f,.42f,.24f):DeskKit.PanelHi);}
            DeskKit.Tint(hushCaption,hush<100?DeskKit.Gold:DeskKit.Dim);
            bool locked=HostHall.Locked;
            DeskKit.Say(lockState,locked?L.T("Закрыта — только ведущий и диджей"):L.T("Открыта — заходят все"));DeskKit.Tint(lockState,locked?DeskKit.Gold:DeskKit.Ink);
            DeskKit.Tint(lockLamp,locked?DeskKit.Hot:DeskKit.Go);
            DeskKit.Relabel(lockButton,locked?L.T("Открыть сцену"):L.T("Закрыть сцену"));DeskKit.Colour(lockButton,locked?DeskKit.Gold:DeskKit.Ink);
            float bw=CabaretPauseMenu.Fit(lockButton,kit.Type)*.46f;float bx=W-20-bw-6;kit.Place(lockButton,bx,HallRow2);
            DeskKit.Put(lockBack.rectTransform,bx-6,HallRow2-8,bw+12,16);DeskKit.Tint(lockBack,locked?new Color(1f,.84f,.42f,.30f):new Color(.55f,.68f,.9f,.18f));
        }
    }
}
