using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace StarlightCabaret
{
    /// (2.34.34) Letters for a gamepad: a small keyboard over the page, for the mod's text fields and for the game's prompts
    /// the mod opens (the game asks Steam for one, which is there only in Big Picture and on a Deck). Every change goes to
    /// the field at once, as typing does. While it is up the pad is its own (the game's GamepadTextInputBlock: neither the
    /// page nor the game sees the buttons); a real keyboard goes on typing, and touching it closes this one.
    internal static class PadKeyboard
    {
        sealed class Cell{internal RectTransform Rect;internal Image Back;internal TextMeshProUGUI Text;internal string Key;internal int Row;}
        // loc:keep (the letters themselves)
        static readonly string[][] Faces=
        {
            new[]{"1234567890","qwertyuiop","asdfghjkl'","zxcvbnm,.-"},
            new[]{"1234567890","йцукенгшщзх","фывапролджэ","ячсмитьбюъё"}, // loc:keep
            new[]{"1234567890","!@#$%^&*()","-_=+/\\|:;","?.,\"'~<>[]{}"}
        };
        static readonly string[] FaceNames={"EN","RU","#+="};
        static int face=-1;static bool shift;
        static RectTransform root,field;static MenuPage page;static DeskKit kit;static Func<string> get;static Action<string> set;static Action done;static Func<bool> masked;static int most;
        static readonly List<Cell> cells=new List<Cell>();static Cell at;static Vector2 heldWay;static float again,eraseAt;static int times,openedAt;static TextMeshProUGUI line;
        static readonly Dictionary<MenuPage,DeskKit> kits=new Dictionary<MenuPage,DeskKit>();
        internal static bool Shown=>root;
        internal static bool For(RectTransform area)=>root&&field==area;
        internal static DeskKit KitFor(MenuPage p,MenuButton template,TMP_FontAsset font)
        {
            foreach(var gone in kits.Keys.Where(k=>!k).ToArray())kits.Remove(gone);
            if(!kits.TryGetValue(p,out var k2))kits[p]=k2=new DeskKit(p,template,font);return k2;
        }
        internal static void Open(DeskKit with,Func<string> read,Action<string> write,int length,RectTransform over,Action finished,Func<bool> hide=null)
        {
            Close();kit=with;page=with.Page;get=read;set=write;most=length;field=over;done=finished;masked=hide;openedAt=Time.frameCount;shift=false;
            if(face<0)face=L.Ru?1:0;Build();kit.Click();PadMenu.Eat();
        }
        internal static void Close(){if(root)UnityEngine.Object.Destroy(root.gameObject);root=null;cells.Clear();at=null;field=null;get=null;set=null;done=null;masked=null;}
        const float Pad_=8,CellH=18,Gap=3,Wide=412;
        static void Build()
        {
            string was=at?.Key;int row=at?.Row??1;if(root)UnityEngine.Object.DestroyImmediate(root.gameObject);cells.Clear();at=null;
            float h=2*Pad_+15+5*(CellH+Gap)+14;
            root=new GameObject("Pad keyboard",typeof(RectTransform)).GetComponent<RectTransform>();root.SetParent(page.transform,false);
            root.anchorMin=root.anchorMax=new Vector2(.5f,.5f);root.pivot=new Vector2(0,1);root.sizeDelta=new Vector2(Wide,h);
            // Away from the field it writes into.
            float middle=page.transform.InverseTransformPoint(field.TransformPoint(field.rect.center)).y-((RectTransform)page.transform).rect.center.y;
            root.anchoredPosition=new Vector2(-Wide/2,middle>0?-28:h+28);
            DeskKit.Box("Edge",root,-1,-1,Wide+2,h+2,DeskKit.Gold);DeskKit.Box("Back",root,0,0,Wide,h,new Color(.035f,.045f,.07f,1));
            line=kit.Text("Typed",root,Pad_+2,Pad_+6,Wide-2*Pad_-4,14,12.5f,DeskKit.Ink);
            float y=Pad_+15;var rows=Faces[face];
            for(int r=0;r<rows.Length;r++)
            {
                float w=(Wide-2*Pad_-(rows[r].Length-1)*Gap)/rows[r].Length;
                for(int i=0;i<rows[r].Length;i++){string c=rows[r][i].ToString();Add(c,shift?c.ToUpper():c,r,Pad_+i*(w+Gap),y,w);}
                y+=CellH+Gap;
            }
            var last=new[]{("shift",L.T("Аа"),40f),("face",FaceNames[(face+1)%Faces.Length],40f),("space",L.T("пробел"),110f),("paste",L.T("вставить"),64f),("erase",L.T("стереть"),62f),("done",L.T("готово"),65f)};
            float x=Pad_;foreach(var (key,says,w) in last){Add(key,says,4,x,y,w);x+=w+Gap;}
            string W(string p)=>Pad.Word(p);
            kit.Text("Help",root,Pad_+2,y+CellH+9,Wide-2*Pad_,11,9.5f,DeskKit.Dim).text=W("buttonWest")+L.T(" — стереть · ")+W("buttonNorth")+L.T(" — пробел · ")+W("leftShoulder")+"/"+W("rightShoulder")+L.T(" — раскладка · ")+W("leftTrigger")+L.T(" — Аа · ")+W("rightTrigger")+L.T(" — готово · ")+W("buttonEast")+L.T(" — закрыть");
            root.SetAsLastSibling();
            at=cells.FirstOrDefault(c=>c.Key==was)??cells.FirstOrDefault(c=>c.Row==row)??cells[0];Paint();
        }
        static void Add(string key,string says,int row,float x,float y,float w)
        {
            var back=DeskKit.Box("Key",root,x,y,w,CellH,DeskKit.PanelHi);var t=kit.Text("Letter",back.transform,0,CellH/2,w,CellH-2,key.Length>1?10.5f:13,DeskKit.Ink,TextAlignmentOptions.Center);t.text=says;
            cells.Add(new Cell{Rect=back.rectTransform,Back=back,Text=t,Key=key,Row=row});
        }
        static void Paint()
        {
            foreach(var c in cells){bool on=c==at;DeskKit.Tint(c.Back,on?new Color(1f,.84f,.42f,1):c.Key=="shift"&&shift?new Color(.20f,.45f,.28f,1):new Color(.13f,.17f,.25f,1));DeskKit.Tint(c.Text,on?new Color(.06f,.07f,.10f,1):DeskKit.Ink);}
        }
        static void Move(Vector2 way)
        {
            if(way.x!=0){var row=cells.Where(c=>c.Row==at.Row).ToList();int i=row.IndexOf(at);at=row[(i+(way.x>0?1:-1)+row.Count)%row.Count];}
            else
            {
                int rows=5,to=(at.Row+(way.y>0?-1:1)+rows)%rows;float x=at.Rect.anchoredPosition.x+at.Rect.sizeDelta.x/2;
                at=cells.Where(c=>c.Row==to).OrderBy(c=>Mathf.Abs(c.Rect.anchoredPosition.x+c.Rect.sizeDelta.x/2-x)).First();
            }
            kit.Hover();Paint();
        }
        static void Write(string more){string now=get()+more;if(now.Length>most)now=now.Substring(0,most);set(now);kit.Tick();}
        static void Erase(){string now=get();if(now.Length>0){set(now.Substring(0,now.Length-1));kit.Tick();}}
        static void Press(string key)
        {
            switch(key)
            {
                case "shift":shift=!shift;Build();break;
                case "face":Turn(1);break;
                case "space":Write(" ");break;
                case "paste":Write((GUIUtility.systemCopyBuffer??"").Replace("\n"," ").Replace("\r"," ").Trim());break;
                case "erase":Erase();break;
                case "done":Finish();break;
                default:Write(shift?key.ToUpper():key);if(shift){shift=false;Build();}break;
            }
        }
        static void Turn(int by){face=(face+by+Faces.Length)%Faces.Length;kit.Tick();Build();}
        static void Finish(){var d=done;kit.Click();Close();PadMenu.Eat();d?.Invoke();}
        /// Every frame, before the pages (PadMenu): true while it has the pad.
        internal static bool Tick()
        {
            if(!root){if(get!=null)Close();return false;}
            var g=Pad.Device;
            // Another device in hand, or the page or the field gone from under it.
            if(g==null||!page||!field||!field.gameObject.activeInHierarchy){Close();return false;}
            PadMenu.Eat();
            string says=get();if(masked!=null&&masked())says=new string('*',says.Length);if(line)DeskKit.Say(line,(says.Length>58?"…"+says.Substring(says.Length-57):says)+(Time.unscaledTime*2%2<1.2f?"|":" "));
            if(Time.frameCount==openedAt)return true;
            var v=g.leftStick.ReadValue();var d=g.dpad.ReadValue();if(d.sqrMagnitude>v.sqrMagnitude)v=d;
            var way=v.sqrMagnitude<.25f?Vector2.zero:Mathf.Abs(v.x)>Mathf.Abs(v.y)?new Vector2(Mathf.Sign(v.x),0):new Vector2(0,Mathf.Sign(v.y));
            if(way==Vector2.zero)heldWay=way;
            else if(way!=heldWay){heldWay=way;again=.3f;times=0;Move(way);}
            else if((again-=Time.unscaledDeltaTime)<=0){again=++times>=3?.08f:.2f;Move(way);}
            if(g.buttonWest.wasPressedThisFrame){Erase();eraseAt=Time.unscaledTime+.4f;}
            else if(g.buttonWest.isPressed&&Time.unscaledTime>=eraseAt){Erase();eraseAt=Time.unscaledTime+.07f;}
            if(g.buttonSouth.wasPressedThisFrame)Press(at.Key);
            else if(g.buttonNorth.wasPressedThisFrame)Write(" ");
            else if(g.leftShoulder.wasPressedThisFrame)Turn(-1);
            else if(g.rightShoulder.wasPressedThisFrame)Turn(1);
            else if(g.leftTrigger.wasPressedThisFrame)Press("shift");
            else if(g.rightTrigger.wasPressedThisFrame)Finish();
            else if(g.buttonEast.wasPressedThisFrame||g.startButton.wasPressedThisFrame){kit.Click();Close();PadMenu.Eat();}
            return true;
        }
    }
}
