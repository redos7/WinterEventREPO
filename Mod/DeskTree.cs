using System;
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
        // ======== «Ёлка»: the great tree outdoors (GreatTree.cs, Server/src/great_tree.rs). Every pattern of its garlands is a
        // tile with a small tree that plays it now, by the same rule as the bulbs outside (TreePreview.shader); beside them the
        // colours, the pace, the brightness, the programme that goes on by itself, the lighting together, and what hangs on it.
        // Everything is a press for the world: what is shown as chosen is what everybody sees.
        static bool TreeSupported=>GreatTree.Supported;
        static readonly string[] TreeNames={"Свечи","Звёзды","Дыхание","Спираль к звезде","Волны","Светопад","Цветные ленты","Догонялки","Сердце","Северное сияние","Искры","Под музыку сцены","«{0}»"}; // loc:keep (L.F below)
        static readonly string[] TreeColours={"Тихое золото","Старое стекло","Лёд","Рубин и золото","Красное и белое","Северная ночь","Свои у каждого узора"}; // loc:keep (L.T below)
        sealed class TreeTile{internal RectTransform Rect;internal Image Back,Edge;internal TextMeshProUGUI Name;internal int Of;}
        readonly List<TreeTile> treeTiles=new List<TreeTile>(),treePaints=new List<TreeTile>();
        DeskFader treePace,treeBright;MenuButton treeRuns,treeLight,treeOff,treeClear,treeYear;TextMeshProUGUI treeNow,treeHung,treeWhen;TreePreviews treePictures;
        const float TreeW=430;
        void BuildTree(RectTransform root)
        {
            treeTiles.Clear();treePaints.Clear();const int cols=5,rows=3;float tw=(TreeW-(cols-1)*7)/cols,th=(Foot-Main-20-(rows-1)*7)/rows;
            kit.Text("Tree caption",root,14,Main+7,TreeW,11,10.5f,DeskKit.Dim).text=L.T("КАК ГОРЯТ ГИРЛЯНДЫ БОЛЬШОЙ ЁЛКИ");
            treePictures=root.gameObject.GetComponent<TreePreviews>();if(!treePictures)treePictures=root.gameObject.AddComponent<TreePreviews>();
            for(int i=0;i<GreatTreeLook.Patterns;i++)
            {
                var t=new TreeTile{Of=i,Rect=DeskKit.Node("Tree pattern",root,12+(i%cols)*(tw+7),Main+16+(i/cols)*(th+7),tw,th)};t.Back=DeskKit.Box("Tile",t.Rect,0,0,tw,th,DeskKit.Panel);
                // The name first: a probe reads a tile by its first text.
                t.Name=kit.Text("Title",t.Rect,3,th-12,tw-6,20,9.5f,DeskKit.Ink,TextAlignmentOptions.Center);t.Name.text=L.F(TreeNames[i],TheYear.Shown);t.Name.textWrappingMode=TextWrappingModes.Normal;t.Name.lineSpacing=-20;
                var p=new GameObject("Living picture",typeof(RectTransform),typeof(RawImage));p.transform.SetParent(t.Rect,false);float tall=th-26;DeskKit.Put((RectTransform)p.transform,(tw-tall*.75f)/2,3,tall*.75f,tall);var raw=p.GetComponent<RawImage>();raw.raycastTarget=false;treePictures.Give(raw,i);
                t.Edge=DeskKit.Box("Edge",t.Rect,0,th-2,tw,2,Color.clear);treeTiles.Add(t);PadSpot.Make(t.Rect);
            }
            float x=12+TreeW+10,w=W-12-x;DeskKit.Box("Tree panel",root,x,Main,w,Foot-Main-6,DeskKit.Panel);
            kit.Text("Colours caption",root,x+8,Main+9,w-16,11,10.5f,DeskKit.Dim).text=L.T("ЦВЕТА");float cw=(w-16-6)/2;
            for(int i=0;i<GreatTreeLook.Paints;i++)
            {
                // (The first choice, every pattern in its own colours, is a slim one beside the caption.)
                if(i==GreatTreeLook.OwnColours){var own=new TreeTile{Of=i,Rect=DeskKit.Node("Tree colours",root,x+8+cw+6,Main+2,cw,13)};own.Back=DeskKit.Box("Chip",own.Rect,0,0,cw,13,DeskKit.PanelHi);own.Name=kit.Text("Title",own.Rect,5,6.5f,cw-8,11,9.5f,DeskKit.Ink);own.Name.text=L.T(TreeColours[i]);own.Edge=DeskKit.Box("Edge",own.Rect,0,11,cw,2,Color.clear);treePaints.Add(own);PadSpot.Make(own.Rect);continue;}
                var t=new TreeTile{Of=i,Rect=DeskKit.Node("Tree colours",root,x+8+(i%2)*(cw+6),Main+18+(i/2)*25,cw,22)};t.Back=DeskKit.Box("Chip",t.Rect,0,0,cw,22,DeskKit.PanelHi);
                t.Name=kit.Text("Title",t.Rect,5,8,cw-8,11,9.5f,DeskKit.Ink);t.Name.text=L.T(TreeColours[i]);for(int k=0;k<7;k++)DeskKit.Box("Bulb",t.Rect,5+k*8,15,6,4,TreeTint(GreatTreeLook.Palette[i][k==0?0:k+1]));t.Edge=DeskKit.Box("Edge",t.Rect,0,20,cw,2,Color.clear);treePaints.Add(t);PadSpot.Make(t.Rect);
            }
            string Step(float f,string a,string b,string c,string d,string e)=>L.T(new[]{a,b,c,d,e}[Mathf.Clamp(Mathf.RoundToInt(f*4),0,4)]);
            treePace=new DeskFader(kit,root,"Tree pace",L.T("Темп"),x+8,Main+101,w-16,12,52,4,()=>TreeOf(7)/4f,f=>GreatTree.Pace(Mathf.RoundToInt(f*4)),f=>Step(f,"очень тихо","спокойно","обычный","живее","бодро"),null,74); // loc:keep (Step says L.T)
            treeBright=new DeskFader(kit,root,"Tree brightness",L.T("Яркость"),x+8,Main+121,w-16,12,52,4,()=>TreeOf(8)/4f,f=>GreatTree.Bright(Mathf.RoundToInt(f*4)),f=>Step(f,"ночник","мягко","обычная","ярко","праздник"),null,74); // loc:keep (Step says L.T)
            treeRuns=kit.Button(root,L.T("Включить «Вечер»"),()=>GreatTree.Programme(!TreeRuns),.5f);kit.Place(treeRuns,x+8,Main+146);
            DeskKit.Box("Split",root,x+8,Main+162,w-16,1,DeskKit.Line);kit.Text("Moment caption",root,x+8,Main+171,w-16,11,10.5f,DeskKit.Dim).text=L.T("ЗАЖЕЧЬ ВСЕМ ВМЕСТЕ");
            treeLight=kit.Button(root,L.T("Зажечь ёлку"),()=>{},.66f);kit.Place(treeLight,x+8,Main+190);treeOff=kit.Button(root,L.T("Отменить"),()=>GreatTree.CallOff(),.5f);kit.Place(treeOff,x+8,Main+190);
            treeNow=kit.Text("Moment",root,x+8,Main+207,w-16,22,10.5f,DeskKit.Gold);treeNow.textWrappingMode=TextWrappingModes.Normal;
            treeWhen=kit.Text("New Year",root,x+8,Main+224,w-62,12,10.5f,DeskKit.Ink);treeYear=kit.Button(root,L.T("Вкл"),()=>GreatTree.ByItself(!NewYearNight.On),.5f);kit.Place(treeYear,x+w-46,Main+224);
            DeskKit.Box("Split 2",root,x+8,Main+235,w-16,1,DeskKit.Line);treeHung=kit.Text("Hung",root,x+8,Main+243,w-16,12,10.5f,DeskKit.Ink);treeClear=kit.Button(root,L.T("Снять всё"),()=>{},.5f);kit.Place(treeClear,x+8,Main+257);
        }
        static Color TreeTint(Color c){c=c.gamma;c.a=1;return c;}
        static string YearIn(double left){if(left<=0)return "";int m=(int)Math.Ceiling(left/60),h=m/60;return L.T(", через ")+(h>=48?h/24+L.T(" дн"):h>0?h+L.T(" ч ")+m%60+L.T(" мин"):m+L.T(" мин"));}
        static JArray TreeState=>NativeCabaretClient.World?["tree"] as JArray;
        static int TreeOf(int k)=>TreeState is {} a&&a.Count>k?(int)a[k]:0;
        static bool TreeRuns=>TreeState is {} a&&a.Count>9&&(bool)a[9];
        void FrameTree()
        {
            treePace.Frame();treeBright.Frame();if(!DeskKit.Pressed||dragged!=null)return;
            foreach(var t in treeTiles)if(t.Rect&&DeskKit.Over(t.Rect)){GreatTree.Pattern(t.Of);kit.Click();return;}
            foreach(var t in treePaints)if(t.Rect&&DeskKit.Over(t.Rect)){GreatTree.Paint(t.Of);kit.Click();return;}
        }
        void RefreshTree(bool force)
        {
            int pattern=TreeOf(3),paint=TreeOf(4),phase=TreeOf(10);bool runs=TreeRuns;treePictures.Paint=paint;
            foreach(var t in treeTiles){Mark(t,t.Of==pattern,DeskKit.Panel);if(TreeNames[t.Of].Contains("{0}"))DeskKit.Say(t.Name,L.F(TreeNames[t.Of],TheYear.Shown));}foreach(var t in treePaints)Mark(t,t.Of==paint,DeskKit.PanelHi);
            void Mark(TreeTile t,bool on,Color plain){DeskKit.Tint(t.Back,on?new Color(1f,.84f,.42f,.20f):plain);DeskKit.Tint(t.Edge,on?DeskKit.Gold:Color.clear);DeskKit.Tint(t.Name,on?DeskKit.Gold:DeskKit.Ink);}
            DeskKit.Relabel(treeRuns,runs?L.T("Идёт программа «Вечер»"):L.T("Включить «Вечер»"));DeskKit.Colour(treeRuns,runs?DeskKit.Gold:DeskKit.Ink);
            bool calm=phase==GreatTree.Lit,waits=phase==GreatTree.Hush||phase==GreatTree.Lever;DeskKit.Show(treeLight,calm);DeskKit.Show(treeOff,waits);
            DeskKit.Relabel(treeLight,Sure("tree-light",L.T("Зажечь ёлку")));DeskKit.Rebind(treeLight,()=>Confirmed("tree-light",L.T("ёлка погаснет, все соберутся у рычага"),GreatTree.LightNow));
            DeskKit.Say(treeNow,phase==GreatTree.Hush?L.T("Двор темнеет…"):phase==GreatTree.Lever?L.T("Ждёт рук на рычаге: ")+TreeOf(13):phase==GreatTree.Count?L.T("Все считают!"):phase==GreatTree.Climb?L.T("Свет поднимается к звезде"):TreeState is {} a&&a.Count>14&&(bool)a[14]?L.T("Сегодня её уже зажигали"):L.T("Сегодня её ещё не зажигали"));
            // (An older world knows of no moment: no line, no switch.)
            bool year=NewYearNight.Told;DeskKit.Show(treeYear,year);DeskKit.Say(treeWhen,!year?"":NewYearNight.On?L.T("Новый год по Москве: сама")+YearIn(NewYearNight.Left):L.T("Новый год по Москве: только вручную"));if(year){DeskKit.Relabel(treeYear,NewYearNight.On?L.T("Вкл"):L.T("Выкл"));DeskKit.Colour(treeYear,NewYearNight.On?DeskKit.Gold:DeskKit.Dim);}
            int hung=(NativeCabaretClient.World?["ornaments"] as JArray)?.Count??0;DeskKit.Say(treeHung,L.T("Висит игрушек: ")+hung+L.T(" из ")+GreatTreeForm.SeatCount);DeskKit.Enable(treeClear,hung>0);
            DeskKit.Relabel(treeClear,Sure("tree-clear",L.T("Снять всё")));DeskKit.Rebind(treeClear,()=>Confirmed("tree-clear",L.T("все игрушки гостей исчезнут с ёлки"),()=>GreatTree.Clear(null)));
        }
    }

    /// Thirteen small trees on one sheet, drawn anew some twenty times a second while the page is open.
    internal sealed class TreePreviews:MonoBehaviour
    {
        const int Wide=96,Tall=128;internal int Paint;RenderTexture sheet;Material brush;readonly List<RawImage> pictures=new List<RawImage>();float next;readonly Vector4[] colours=new Vector4[GreatTreeLook.Colours];
        internal void Give(RawImage raw,int k){pictures.RemoveAll(p=>!p);raw.uvRect=new Rect(k/(float)GreatTreeLook.Patterns,0,1f/GreatTreeLook.Patterns,1);raw.color=sheet?Color.white:Color.clear;raw.texture=sheet;pictures.Add(raw);}
        void LateUpdate()
        {
            if(Time.unscaledTime<next)return;next=Time.unscaledTime+.05f;
            if(!brush){var shader=GreatTreeLook.Shade("TreePreview");if(!shader)return;brush=new Material(shader);}
            if(!sheet){sheet=new RenderTexture(Wide*GreatTreeLook.Patterns,Tall,0,RenderTextureFormat.ARGB32){name="Small trees"};foreach(var p in pictures)if(p){p.texture=sheet;p.color=Color.white;}}
            for(int k=0;k<GreatTreeLook.Colours;k++)colours[k]=GreatTreeLook.Palette[Mathf.Clamp(Paint,0,GreatTreeLook.Paints-1)][k];float t=Time.unscaledTime%600;
            brush.SetVectorArray("_Paint",colours);brush.SetVector("_Age",new Vector4(t,t,1-t*2%1,.35f+.3f*Mathf.Sin(t*2)));brush.SetFloat("_Room",t);Graphics.Blit(null,sheet,brush);
        }
        void OnDestroy(){if(sheet){sheet.Release();Destroy(sheet);}if(brush)Destroy(brush);}
    }
}
