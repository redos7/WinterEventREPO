using UnityEngine;
using UnityEngine.Rendering;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class TrainDress
    {
        // In coach metres. The original deck boards top out at 1.0445, the
        // green bench backs run between x=.75 and .85, and the seat lip is at 1.426.
        static void CoachTrim(Shape s)
        {
            const string brass="Brass", cloth="Wine", gilt="Filament honey";
            Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
            void Flare(string paint, Vector3 centre, Vector3 u, Vector3 v, int tips=4)
            {
                var a=u;
                for(int i=1;i<=tips*2;i++)
                {
                    float angle=i*Mathf.PI/tips;
                    var b=(u*Mathf.Cos(angle)+v*Mathf.Sin(angle))*((i&1)==0?1:tips==4?.29f:.46f);
                    s.Tri(paint,centre,centre+a,centre+b);
                    a=b;
                }
            }

            // Inlaid eight-pointed stars along a narrow runner between the two banks of seats.
            s.Box(cloth,V(0,1.051f,0),V(.55f,.012f,3.98f));
            for(int i=-4;i<=4;i++)
            {
                Flare(brass,V(0,1.058f,i*.426f),Vector3.forward*.166f,Vector3.right*.101f,8);
            }

            foreach(float side in new[]{-1f,1f})
            {
                s.Box(brass,V(side*.244f,1.058f,0),V(.014f,.004f,3.95f));
                // Twin step brackets tie the previously floating step to the underframe.
                foreach(float z in new[]{-.213f,.213f})
                {
                    s.Box("Iron",V(side*.823f,.80f,z),V(.041f,.206f,.042f));
                    s.Box("Iron",V(side*.927f,.666f,z),V(.245f,.038f,.043f));
                }
                s.Box(brass,V(side*1.057f,.728f,0),V(.023f,.043f,.578f));
                s.Box(brass,V(side*.861f,.94f,0),V(.012f,.021f,4.34f));

                foreach(float end in new[]{-1f,1f})
                {
                    float z=end*1.06f;
                    // The raised outer cartouche follows the backrest, above the existing fairy lights.
                    s.Box(brass,V(side*.856f,1.537f,z),V(.012f,.013f,1.38f));
                    s.Box(brass,V(side*.856f,1.709f,z),V(.012f,.013f,1.38f));
                    for(int j=-1;j<=1;j+=2)
                    {
                        s.Box(brass,V(side*.856f,1.623f,z+j*.69f),V(.012f,.187f,.014f));
                        Flare(brass,V(side*.865f,1.623f,z+j*.578f),Vector3.up*.064f,Vector3.forward*(side*.061f));
                    }
                    s.Ring(brass,V(side*.858f,1.623f,z),Vector3.right*side,.101f,.115f,.012f,22);
                    s.Ring("Emerald",V(side*.861f,1.623f,z),Vector3.right*side,0,.102f,.012f,22);
                    Flare(gilt,V(side*.877f,1.623f,z),Vector3.up*.083f,Vector3.forward*(side*.071f));
                    // A bevel around each buttoned panel leaves the aisle clear.
                    for(int j=-2;j<=2;j++)
                    {
                        float centre=z+j*.31f;
                        var a=V(side*.749f,1.432f,centre-side*.154f);
                        var b=V(side*.749f,1.432f,centre+side*.154f);
                        var back=Vector3.up*.291f;
                        var front=Vector3.up*.249f;
                        var l=a+V(-side*.039f,.021f,side*.021f);
                        var r=b+V(-side*.039f,.021f,-side*.021f);
                        s.Quad(cloth,a,b,r,l);
                        s.Quad(cloth,l,r,r+front,l+front);
                        s.Quad(cloth,a,l,l+front,a+back);
                        s.Quad(cloth,r,b,b+back,r+front);
                        s.Quad(cloth,l+front,r+front,b+back,a+back);
                        s.Ring(brass,V(side*.71f,1.573f,centre),Vector3.left*side,0,.018f,.007f,8);
                    }
                    // Scalloped valances with brass piping. Keep the lowest edge
                    // above the heads of the guests standing at the doorway.
                    for(int j=0;j<10;j++)
                    {
                        Vector3 Edge(int k){
                            float t=k*.1f;
                            return V(side*.928f,3.486f-.182f*4*t*(1-t),end*(.006f+t*2.118f));
                        }
                        var a=Edge(j);var b=Edge(j+1);
                        if(side*end<0){var tmp=a;a=b;b=tmp;}
                        var topA=V(a.x,3.54f,a.z);var topB=V(b.x,3.54f,b.z);
                        var trim=Vector3.up*.023f;
                        s.Quad(cloth,a+trim,topA,topB,b+trim);
                        s.Quad(cloth,b+trim,topB,topA,a+trim);
                        s.Quad(brass,a,a+trim,b+trim,b);
                        s.Quad(brass,b,b+trim,a+trim,a);
                    }
                    for(int j=1;j<=3;j++)
                    {
                        float t=j*.25f;
                        var point=V(side*.928f,3.486f-.182f*4*t*(1-t),end*(.006f+t*2.118f));
                        s.Box(brass,point-Vector3.up*.029f,V(.012f,.069f,.012f));
                        var jewel=point-Vector3.up*.092f;
                        Flare(gilt,jewel,Vector3.up*.065f,Vector3.forward*.045f);
                        Flare(gilt,jewel,Vector3.up*.065f,Vector3.back*.045f);
                    }
                }
            }
        }

        // A short swirl of starlight around the actual seat on arrival. Keep it
        // in carriage space so that it never trails the train or crosses the aisle.
        internal int CoachIndex;
        [SerializeField] Transform[] welcome;
        [SerializeField] Light glow;
        [SerializeField] float steadyLight;
        Mesh[] ownedMeshes;
        readonly int[] occupants=new int[4];
        readonly float[] arrivals=new float[4];
        bool sampled;
        Mesh FitWelcome(Material bright,Light source)
        {
            glow=source;
            if(glow)steadyLight=glow.intensity;
            var sparks=new Shape();
            for(int i=0;i<24;i++)
            {
                float turn=i*2.40f;
                var axis=new Vector3(Mathf.Sin(turn),0,Mathf.Cos(turn));
                var c=axis*(.28f+.063f*Mathf.Sin(i*7.3f))+Vector3.up*((i+.5f)/24-.5f)*1.14f;
                var u=Vector3.Cross(axis,Vector3.up)*(.009f+.004f*(i%3));
                var v=Vector3.up*(.024f+.009f*(i%4));
                sparks.Quad("Light",c+u,c+v,c-u,c-v);
                sparks.Quad("Light",c-v,c-u,c+v,c+u);
            }
            var mesh=sparks.Bake("Boarding stars",new[]{"Light"});
            welcome=new Transform[4];
            for(int i=0;i<4;i++)
            {
                var group=new GameObject("Boarding glow "+(i+1));
                group.SetActive(false);
                welcome[i]=group.transform;
                welcome[i].SetParent(transform,false);
                group.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=group.AddComponent<MeshRenderer>();
                r.sharedMaterial=bright;
                r.shadowCastingMode=ShadowCastingMode.Off;
                r.receiveShadows=false;
            }
            return mesh;
        }
        void BoardPassengers()
        {
            if(welcome==null||welcome.Length!=4)return;
            float light=0;
            for(int i=0;i<4;i++)
            {
                int actor=ExcursionTrain.Passenger(CoachIndex,i);
                if(!sampled||actor!=occupants[i])
                {
                    arrivals[i]=sampled&&actor>0?Time.time:-2;
                    occupants[i]=actor;
                }
                float age=Time.time-arrivals[i];
                var group=welcome[i];
                bool on=age>=0&&age<1.08f;
                if(group.gameObject.activeSelf!=on)group.gameObject.SetActive(on);
                if(!on)continue;
                float u=age/1.08f,pulse=Mathf.Sin(Mathf.PI*u);
                group.localPosition=ExcursionTrain.SeatOffset(i)+Vector3.up*(.46f+u*1.08f);
                group.localRotation=Quaternion.Euler(0,u*183,0);
                group.localScale=Vector3.one*pulse;
                light=Mathf.Max(light,pulse);
            }
            if(glow)glow.intensity=steadyLight*(1+.42f*light);
            sampled=true;
        }
        void OnDisable(){sampled=primed=false;}
        void OnDestroy()
        {
            // Only the original coach owns these meshes. Its copies borrow them.
            if(ownedMeshes!=null)foreach(var mesh in ownedMeshes)if(mesh)Destroy(mesh);
        }
    }
}
