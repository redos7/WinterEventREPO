using System;
using System.Linq;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    /// What hangs before the hall's screen (cards, lyrics, scores), where it may stand and in which letters.
    internal static class StageScreen
    {
        /// The picture: as large as the opening (0.5 to 3.9 m high, the valance's points at 3.9; the gathered side curtains 3.36 m
        /// from the middle), so that from every seat all of it is seen. (It was 6.6 x 3.71 m, and a seventh of it hung behind cloth.)
        internal const float Middle=2.21f,Wide=6f,High=3.375f;
        /// Nothing one has to read stands further out from the middle than this.
        internal const float Free=2.8f;
        /// How tall a capital of this face is, in metres, for one point of size.
        internal static float Capital(TMP_FontAsset f){if(!f)return .062f;var i=f.faceInfo;return (i.capLine>0?i.capLine:i.ascentLine*.75f)/i.pointSize*.1f;}
        /// A picture for the screen, with one smaller copy of itself and no more. With none a film shimmered at the tables; with all
        /// of them the graphics card took the small ones, and two fifths of its detail were gone in the back row. (A sampler's own
        /// bias would say the same, but a Mac does not listen to it.)
        const int Copies=2;
        internal static RenderTexture Sheet(string name,int depth,int smooth,bool self)=>
            new RenderTexture(1280,720,depth,RenderTextureFormat.ARGB32,Copies){name=name,antiAliasing=smooth,useMipMap=true,autoGenerateMips=self,filterMode=FilterMode.Trilinear,anisoLevel=4};
        /// (For measuring what the mip levels of a film cost.)
        internal static bool Levels=true;
        static TMP_FontAsset face;static float looked=-100;
        /// One face for everything on the screen: the game's own, the one most of its texts are set in (whichever text happened to
        /// be found first gave the loading card and the lyrics different ones).
        internal static TMP_FontAsset Face
        {
            get
            {
                if(face||Time.unscaledTime-looked<2)return face;looked=Time.unscaledTime;
                face=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Where(t=>t.font&&!t.font.name.StartsWith("Festive ",StringComparison.Ordinal)).GroupBy(t=>t.font).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key.name,StringComparer.Ordinal).Select(g=>g.Key).FirstOrDefault();
                return face;
            }
        }
        /// A line in letters as large as `most`, smaller when it is wider than `wide`; two rows when that keeps the letters a good deal larger.
        internal static void Fit(TMP_Text t,string plain,float wide,float most,float mostOfTwo,float least=1.2f)
        {
            t.enableAutoSizing=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.fontSize=most;
            float w=t.GetPreferredValues(plain,float.PositiveInfinity,float.PositiveInfinity).x;
            t.rectTransform.sizeDelta=new Vector2(wide,t.rectTransform.sizeDelta.y);
            if(w<=wide)return;
            float one=most*wide/w,two=Mathf.Min(mostOfTwo,most);
            t.textWrappingMode=TextWrappingModes.Normal;
            for(;two>one*1.12f;two-=.15f)
            {
                t.fontSize=two;float row=t.GetPreferredValues("Щy",float.PositiveInfinity,float.PositiveInfinity).y; // loc:keep
                if(t.GetPreferredValues(plain,wide,float.PositiveInfinity).y<row*2.6f)return;
            }
            t.textWrappingMode=TextWrappingModes.NoWrap;t.fontSize=Mathf.Max(least,one);
        }
    }

    /// The change from one thing on the screen to the next: what is up goes dark first, then the next one comes out of the dark.
    /// A dark sheet just before the picture (and before everything transparent, so that beams and dust stay as they are); the
    /// words on the cards follow `Open` themselves. Behind the shut curtain it changes at once.
    /// While anything is on, a black ground as large as the opening stands behind it: a video that is not as wide or as high as
    /// the screen left the forest beside it, and the snow outside shone through the score table (neither writes depth). With
    /// nothing on it is gone, and the window is what one sees.
    internal sealed class StageVeil:IDisposable
    {
        /// What the screen has now: "", "card <item>", "video <item>", "cast", "board", "vote <song>".
        internal static string Now{get;private set;}="";
        /// How far it is out of the dark, 0 to 1.
        internal static float Open{get;private set;}=1;
        internal static bool Has(string kind)=>Now.StartsWith(kind,StringComparison.Ordinal);
        const float Close=.22f,Up=.38f,Away=.9f,Broad=6.9f,Tall=3.75f,Centre=2.275f;
        readonly GameObject sheet,ground;readonly Material dark,black,solid;
        internal StageVeil(Transform stage)
        {
            Now="";Open=1;var night=new Color(.008f,.010f,.022f,1);
            GameObject Quad(string name,Transform parent,float z,Material m){var q=GameObject.CreatePrimitive(PrimitiveType.Quad);q.name=name;UnityEngine.Object.Destroy(q.GetComponent<Collider>());q.transform.SetParent(parent,false);q.transform.localPosition=new Vector3(0,Centre,z);q.transform.localScale=new Vector3(Broad,Tall,1);var r=q.GetComponent<Renderer>();r.sharedMaterial=m;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return q;}
            sheet=Quad("Stage screen veil",stage,7.155f,dark=new Material(Shader.Find("Sprites/Default")){color=new Color(night.r,night.g,night.b,0),renderQueue=2520});sheet.SetActive(false);
            ground=new GameObject("Stage screen ground");ground.transform.SetParent(stage,false);
            // One quad that writes depth and so hides what is drawn later behind it (glass, snow, forest), and one over it that is black whatever the light and the fog.
            solid=new Material(Shader.Find("Standard")){name="Stage screen ground",color=Color.black};solid.SetFloat("_Glossiness",0);solid.SetFloat("_Metallic",0);solid.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");solid.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            Quad("Solid",ground.transform,7.197f,solid);Quad("Black",ground.transform,7.19f,black=new Material(Shader.Find("Sprites/Default")){color=night,renderQueue=2505});ground.SetActive(false);
        }
        internal void Tick(string want,float curtain,float dt,bool open=true)
        {
            dt=Mathf.Min(dt,.1f);
            if(curtain<=.02f){Now=want;Open=1;}
            // (When the curtain falls after it, it stays dark till that has shut; the window does not come back for a moment.)
            else if(want!=Now){Open=Mathf.MoveTowards(Open,0,dt/(want.Length==0&&!open?Away:Close));if(Open<=0&&(want.Length>0||open))Now=want;}
            else Open=Mathf.MoveTowards(Open,1,dt/Up);
            bool on=Open<.999f;if(sheet.activeSelf!=on)sheet.SetActive(on);if(ground.activeSelf!=(Now.Length>0))ground.SetActive(Now.Length>0);
            if(on){var c=dark.color;float a=1-Open;c.a=a*a*(3-2*a);dark.color=c;}
        }
        /// The words of a card, as dark as its sheet.
        internal static void Dim(TMP_Text t,float full=1){float a=full*Open*Open*(3-2*Open);if(t&&Mathf.Abs(t.alpha-a)>.004f)t.alpha=a;}
        public void Dispose(){Now="";Open=1;foreach(var o in new UnityEngine.Object[]{sheet,ground,dark,black,solid})if(o)UnityEngine.Object.Destroy(o);}
    }
}
