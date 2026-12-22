using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        internal PhotoBooth Booth { get; private set; }

        // The open front looks north beside the winter market. Measurements are
        // relative to the stone apron, as in Server/src/photobooth.rs.
        System.Collections.IEnumerator BuildPhotoBooth()
        {
            var stage=Room("Photo booth",PhotoBooth.Centre);
            void Solid(Vector3 centre,Vector3 size)
            {
                var box=stage.gameObject.AddComponent<BoxCollider>();
                box.center=centre;box.size=size;
            }
            Solid(V(0,1.39f,-1.45f),V(4.28f,2.78f,.2f));
            Solid(V(-2.04f,1.39f,.05f),V(.2f,2.78f,2.8f));
            Solid(V(2.04f,1.39f,.05f),V(.2f,2.78f,2.8f));
            Solid(V(0,2.97f,0),V(4.65f,.38f,3.26f));

            yield return null;
            var iris=BoothLodge(stage);
            yield return null;
            var studio=Child(stage,"Portrait set",O);
            var shell=new Shape();
            Chamfer(shell,Velvet,V(0,.038f,-.105f),V(3.85f,.02f,2.43f),.008f);
            // Three embroidered stars mark clear poses in the camera frame.
            for(int i=-1;i<=1;i++){
                var p=V(i*.91f,.052f,0);
                for(int j=0;j<12;j++){
                    var a=Orbit(j*Tau/12);var b=Orbit((j+.5f)*Tau/12);var d=Orbit((j+1)*Tau/12);
                    shell.Quad(Gold,p+.264f*a,p+.264f*d,p+.273f*d,p+.273f*a);
                    shell.Quad(j%2==0?Gold:Red,p+.042f*b,p+.105f*d,p+.22f*b,p+.105f*a);
                }
            }
            foreach(int sign in new[]{-1,1}){
                var side=X*sign;
                foreach(float edge in new[]{0,.064f}){
                    shell.Box(Gold,side*(1.58f-edge)+V(0,.05f,-.105f),V(.016f,.006f,1.92f-2*edge));
                    shell.Box(Gold,V(0,.05f,sign*(.955f-edge)-.105f),V(3.16f-2*edge,.006f,.016f));
                }
                for(int i=-8;i<=8;i++){
                    var c=V(i*.176f,.054f,sign*.808f-.105f);
                    var u=X*.046f;var v=Z*.061f;
                    shell.Quad(i%2==0?Gold:Red,c-u,c+v,c+u,c-v);
                }
                // The photos on the inside line up with the shuttered windows outside.
                for(int k=-1;k<=1;k+=2){
                    var c=side*1.923f+V(0,1.51f,k*.541f);
                    Chamfer(shell,Gold,c,V(.06f,.803f,1.01f),.023f);
                    Chamfer(shell,Cream,c-side*.035f,V(.027f,.72f,.929f),.01f);
                    var card=Child(studio,"Carte de visite",c-side*.056f);
                    card.localRotation=Quaternion.LookRotation(-side);
                    Illustration(card,1+(k+1)/2+sign,O,.852f);
                }
            }
            yield return null;
            EnamelToy(studio,"Embroidered posing rug and photographs",O,shell); yield return null;
            BoothSky(studio); yield return null;
            BoothVillage(studio); yield return null;
            Booth=stage.gameObject.AddComponent<PhotoBooth>();
            Booth.Bind(BoothLights(stage,iris),EventFoley.Effect("tick",owned),EventFoley.Effect("clack",owned),
                studio.GetComponentsInChildren<MeshRenderer>());
        }

        // The camera is a small working sign fitted between the rafters.
        // Its brass iris and the counter inside are timed to the same shutter.
        static readonly Vector3 BoothLens=V(0,3.437f,1.849f);
        internal static Vector3 BoothLamp(int sign)=>V(2.038f*sign,2.146f,1.761f);
        static Vector3 BoothBulb(int sign,int i){
            float u=i/6f;
            return V(sign*(2.36f-1.90f*u),2.777f+.870f*u-.035f*4*u*(1-u),1.929f);
        }

        Transform BoothCamera(Transform stage)
        {
            var s=new Shape();
            var c=BoothLens-Z*.197f;
            Chamfer(s,Gold,c,V(.708f,.401f,.128f),.029f);
            Chamfer(s,Ink,c+Z*.015f,V(.675f,.371f,.123f),.022f);
            Chamfer(s,Gold,c+Y*.206f,V(.254f,.078f,.119f),.016f);
            Chamfer(s,Coal,c+V(0,.205f,.045f),V(.212f,.049f,.048f),.012f);
            foreach(int sign in new[]{-1,1}){
                var a=c+X*(.252f*sign);
                Rod(s,Gold,a+Y*.19f,a+Y*.223f,.033f,-1,12);
                for(int i=0;i<3;i++)s.Box(Gold,a+V(0,-.10f+i*.025f,.08f),V(.082f,.008f,.012f));
                s.Ring(Gold,a+V(0,.09f,.076f),Z,0,.036f,.012f,12);
                Gem(s,sign==1?Red:Lit,a+V(0,.09f,.089f),.024f);
            }
            for(int j=0;j<5;j++)
                s.Ring(j%2==0?Gold:Coal,c+Z*(.074f+j*.021f),Z,0,.182f-.007f*j,.022f,32);
            var iris=BoothLens;
            s.Ring(Gold,iris-Z*.023f,Z,.127f,.152f,.024f,32);
            var blades=new Shape();
            for(int k=0;k<6;k++){
                var a=Arc(k*Tau/6);var b=Arc((k+1)*Tau/6);
                var d=Arc((k+2)*Tau/6);
                blades.Quad(k%2==0?GlacierShade:"Peacock",a*.138f,b*.138f,d*.058f,b*.058f);
            }
            Gem(s,Ink,iris,.064f,.064f,.025f,16);
            Gem(s,Blue,iris+V(.04f,.045f,.031f),.022f,.021f,.012f);
            Gem(s,Cream,iris+V(.008f,.065f,.03f),.01f);
            // All of the inward lens must sit in front of the portrait camera's near plane.
            var camera=V(0,2.515f,1.706f);
            Chamfer(s,"Chestnut",camera,V(.588f,.295f,.22f),.035f);
            Chamfer(s,Ink,camera,V(.535f,.247f,.253f),.03f);
            for(int i=0;i<4;i++)
                s.Ring(i%2==0?Gold:Coal,camera-Z*(.12f+i*.032f),-Z,0,.139f-i*.011f,.034f,32);
            s.Ring(GlacierShade,camera-Z*.252f,-Z,0,.089f,.01f,32);
            Gem(s,Blue,camera+V(.035f,.03f,-.269f),.021f);
            for(int i=-1;i<=1;i++){
                Gem(s,Gold,camera+V(i*.123f,0,.134f),.049f);
                Gem(s,Cream,camera+V(i*.123f,0,.164f),.033f);
            }
            EnamelToy(stage,"Brass lens and shutter",O,s);
            return EnamelToy(stage,"Iris blades",iris+Z*.002f,blades);
        }
    }
}
