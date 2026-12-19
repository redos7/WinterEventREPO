using System.IO;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        const string Weave="Winter weave";
        void MakeTextiles()
        {
            using var stream=typeof(EstateLife).Assembly.GetManifestResourceStream("FestiveSurfaces.parlours.png");
            using var reader=new BinaryReader(stream);
            var atlas=new Texture2D(2,2,TextureFormat.RGBA32,true){
                name=Weave,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=4
            };
            owned.Add(atlas);
            if(!ImageConversion.LoadImage(atlas,reader.ReadBytes((int)stream.Length),true))
                throw new InvalidDataException("Invalid parlour weave");
            Paint(Weave,0xffffff,0,.14f);
            var m=paints[Weave];
            if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",.08f);
            foreach(var map in new[]{"_MainTex","_BaseMap","_EmissionMap"})
                if(m.HasProperty(map))m.SetTexture(map,atlas);
        }

        // A single page of nine illustrated tiles. The rugs sit just above
        // the old pile but below the estate's direction markers.
        void DressRoom(Transform stage,Toy id)
        {
            var cloth=new Shape();var wood=new Shape();
            void Panel(Vector3 c,Vector3 u,Vector3 v)
            {
                int tile=(int)id;
                Vector2 UV(float a,float b)=>new Vector2((tile%3+a)/3,(2-tile/3+b)/3);
                void Strip(float left,float right,float a,float b)
                {
                    int k=cloth.U.Count;
                    cloth.Quad(Weave,c+left*u+v,c+right*u+v,c+right*u-v,c+left*u-v);
                    cloth.U[k]=UV(a,.994f);cloth.U[k+1]=UV(b,.994f);
                    cloth.U[k+2]=UV(b,.006f);cloth.U[k+3]=UV(a,.006f);
                }
                // Stretch the embroidered borders, keeping the centre medallion round.
                if(u.magnitude>v.magnitude*1.3f){
                    float edge=.51f*v.magnitude/u.magnitude;
                    Strip(-1,-edge,.006f,.245f);
                    Strip(-edge,edge,.245f,.755f);
                    Strip(edge,1,.755f,.994f);
                }
                else Strip(-1,1,.006f,.994f);
            }
            void Rug(float x,float z,float w,float d,bool along=false)
            {
                Panel(V(x,.055f,z),along?-Z*d*.5f:X*w*.5f,along?X*w*.5f:Z*d*.5f);
            }
            void Hang(Vector3 p,Vector3 n,float w)
            {
                var u=Vector3.Cross(n,Y)*(w*.5f);
                var v=Y*(w*.5f);
                Panel(p,u,v);
                foreach(int sign in new[]{-1,1}){
                    var c=p+sign*v;
                    Rod(wood,"Caramel",c-u*1.11f,c+u*1.11f,.032f);
                    foreach(int end in new[]{-1,1})Gem(wood,Gold,c+u*(end*1.11f),.063f);
                }
                for(int k=-8;k<=8;k++){
                    var a=p-v+u*(k/8.5f);
                    Rod(wood,Gold,a,a-Y*(k%2==0?.14f:.09f),.008f,.023f,5);
                }
            }
            switch(id){
                case Toy.Drums:
                    Floor(stage,0,-10.75f,9.75f,6.29f);
                    Rug(0,-10.68f,2.08f,2.08f);
                    foreach(int sign in new[]{-1,1})
                        Hang(V(4.72f*sign,1.92f,-12.89f),-sign*X,1.13f);
                    break;
                case Toy.Parcel:
                    Floor(stage,-9,-10.75f,7.76f,6.29f);
                    Rug(-9,-10.75f,3.84f,2.22f);
                    Hang(V(-5.28f,1.81f,-12.98f),-X,1.11f);
                    break;
                case Toy.Mantel:
                    Floor(stage,9,-10.75f,7.76f,6.29f);
                    Rug(9,-10.75f,3.92f,2.22f);
                    Hang(V(5.28f,1.81f,-12.98f),X,1.11f);
                    break;
                case Toy.Mail:
                    Floor(stage,-17,-10.75f,7.76f,6.29f);
                    Rug(-17,-10.75f,4.16f,3.54f,true);
                    break;
                case Toy.Stars:
                    Rug(19.63f,-10.75f,1.42f,1.43f,true);
                    break;
                case Toy.Stamp:
                    Floor(stage,-9,-31.5f,7.76f,7.76f);
                    Rug(-9,-31.5f,3.54f,3.54f);
                    break;
                case Toy.Bird:
                    var frame=new Shape();
                    // A shallow cleat holds the painting in the panel beyond the newel.
                    for(int k=-1;k<=1;k+=2)
                        frame.Box("Chestnut",V(0,.49f*k,-.088f),V(1.55f,.071f,.17f));
                    Chamfer(frame,"Chestnut",O,V(2.06f,1.47f,.071f),.026f);
                    Chamfer(frame,Gold,Z*.04f,V(1.984f,1.39f,.038f),.009f);
                    frame.Box(Ink,Z*.059f,V(1.936f,1.34f,.013f));
                    var print=EnamelToy(stage,"Winter express",V(4.74f,1.83f,-34.61f)-stage.localPosition,frame);
                    print.localRotation=Quaternion.Euler(0,-90,0);
                    print.localScale=V(.664f,.664f,1);
                    Illustration(print,3,Z*.072f,1.854f);
                    break;
                case Toy.Organ:
                    foreach(int sign in new[]{-1,1})
                        Hang(V(9+sign*2.78f,2.74f,-35.13f),Z,.88f);
                    break;
                case Toy.Wheel:
                    Floor(stage,0,-38.5f,7.76f,5.78f);
                    Rug(0,-38.91f,5.12f,4.16f);
                    break;
            }
            var turn=Quaternion.Inverse(stage.localRotation);
            if(cloth.V.Count==0)return;
            var part=Mount(stage,Weave,turn*-stage.localPosition,cloth);
            part.localRotation=turn;
            if(wood.V.Count>0)Dressing(stage,"Gold fringe",wood);
        }
    }
}
