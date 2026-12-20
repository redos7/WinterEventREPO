using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class PhotoBooth
    {
        // Drawn after the lens has rendered. None of the controls, the countdown
        // or the shutter pulse are part of the print or the site's clean copy.
        GUIStyle caption, figure;
        static readonly Color Enamel=new Color32(23,20,37,255), Brass=new Color32(230,178,103,255),
            Paper=new Color32(255,241,209,255), Mint=new Color32(136,233,200,255);

        static void Strip(float x,float y,float w,float h,Color tint)
        {
            GUI.color=tint;
            GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
        }

        void DrawFinder(Texture image)
        {
            bool counting=age<Shutter;
            float now=Time.unscaledTime;
            float focus=portrait?1:counting?Mathf.SmoothStep(0,1,age/.28f):0;
            float arrival=Mathf.SmoothStep(0,1,(now-opened)/.2f);
            // Keep the way out visible while lining up. Move into the centre
            // during the countdown, leaving the action prompt below the print.
            float edge=Mathf.Min(Screen.width,Screen.height);
            float u=Mathf.Clamp(edge/760f,.65f,2.4f);
            float h=Mathf.Round(edge*Mathf.Lerp(.32f,.56f,focus));
            float w=Mathf.Round(h*4/3);
            float x=Mathf.Round(Mathf.Lerp(Screen.width-w-26*u,(Screen.width-w)*.5f,focus));
            float y=Mathf.Round(Mathf.Lerp((28+(1-arrival)*14)*u,(Screen.height-h)*.39f,focus));
            float rim=Mathf.Round((portrait?9:6)*u), bar=Mathf.Round((counting?36:28)*u);
            float hair=Mathf.Max(1,Mathf.Round(u));
            var frame=portrait?Paper:Enamel;
            var ink=portrait?Enamel:Paper;
            var previous=GUI.color;
            try{
                Strip(x-rim-3*u,y-rim-2*u,w+2*rim+6*u,h+2*rim+bar+7*u,new Color(.02f,.015f,.04f,.58f));
                Strip(x-rim-hair,y-rim-hair,w+2*(rim+hair),h+bar+2*(rim+hair),Brass);
                Strip(x-rim,y-rim,w+2*rim,h+bar+2*rim,frame);
                GUI.color=Color.white;
                GUI.DrawTexture(new Rect(x,y,w,h),image);

                if(portrait){
                    // The warm exposure dies inside the frame, never across the screen.
                    float glow=1-Mathf.SmoothStep(0,1,(now-printed)/.34f);
                    if(glow>0)Strip(x,y,w,h,new Color(1,.94f,.79f,.42f*glow));
                }else{
                    // Four short brass marks float clear of the posing area.
                    float arm=13*u;
                    for(int i=0;i<4;i++){
                        bool right=(i&1)!=0,bottom=(i&2)!=0;
                        float cx=right?x+w-8*u:x+8*u,cy=bottom?y+h-8*u:y+8*u;
                        Strip(right?cx-arm:cx,cy,arm+hair,hair,Brass);
                        Strip(cx,bottom?cy-arm:cy,hair,arm+hair,Brass);
                    }
                }

                caption??=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft,padding=new RectOffset(),fontStyle=FontStyle.Bold};
                figure??=new GUIStyle(caption){alignment=TextAnchor.MiddleRight};
                caption.fontSize=Mathf.RoundToInt((counting?16:13)*u);
                figure.fontSize=Mathf.RoundToInt((counting?24:12)*u);
                caption.normal.textColor=ink;
                figure.normal.textColor=portrait?Enamel:Brass;
                float cyBar=y+h+(rim+bar)*.5f;
                var status=portrait?(saved?L.T("Снимок сохранён"):L.T("Снимок готов")):
                    counting?L.T("До снимка"):L.T("Видоискатель");
                if(!portrait){
                    var light=counting?Brass:Mint;
                    Strip(x+5*u,cyBar-3*u,6*u,6*u,light);
                    Strip(x+4*u,cyBar-2*u,8*u,4*u,light);
                }
                GUI.color=Color.white;
                GUI.Label(new Rect(x+(portrait?2:20)*u,cyBar-bar/2,w*.68f,bar),status,caption);
                string mark=portrait?"1600 × 1200":counting?Mathf.CeilToInt(Shutter-age).ToString():"4 : 3";
                GUI.Label(new Rect(x+w*.7f-4*u,cyBar-bar/2,w*.3f,bar),mark,figure);
                if(counting){
                    // The three segments follow the same shared clock as the bulbs.
                    float span=(w-8*u)/3;
                    for(int i=0;i<3;i++){
                        float left=x+i*(span+4*u);
                        Strip(left,y+h,span,3*u,new Color(.32f,.22f,.24f));
                        Strip(left,y+h,span*Mathf.Clamp01(age-i),3*u,Brass);
                    }
                }else if(portrait){
                    Strip(x,y+h,w*Mathf.Clamp01((End-age)/(End-Shutter)),2*u,Brass);
                }
            }finally{GUI.color=previous;}
        }
    }
}
