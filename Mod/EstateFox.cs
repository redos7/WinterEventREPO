using System;
using System.IO;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // Both sizes use the same Bellwood mesh and bind pose in local metres.
        // Separate bones allow the painted eyes to move inside the lid folds.
        Mesh seatedMesh, runningMesh;
        Material seatedFur, runningFur;
        const int Chest=1, Neck=2, Ear=3, Iris=5, Nose=7, Charm=8, Foreleg=9, Paw=11, TailBone=13;
        static readonly int[] SitParents={ 0,0,Chest,Neck,Neck,Neck,Neck,Neck,Chest,0,0,Foreleg,Foreleg+1,0,TailBone,TailBone+1 };
        static readonly string[] SitNames={
            "Fox","Chest","Neck","L ear","R ear","L eye","R eye","Nose","Bell",
            "L foreleg","R foreleg","L foot","R foot","Brush","Brush middle","Brush tip"
        };
        static readonly Vector3[] SitJoints = {
            O,V(.018f,.32f,.024f),V(0,.646f,.066f),
            V(-.127f,.881f,.096f),V(.127f,.881f,.096f),
            V(-.067f,.808f,.213f),V(.064f,.808f,.213f),
            V(-.002f,.718f,.267f),V(-.017f,.605f,.17f),
            V(-.060f,.308f,.045f),V(.086f,.308f,.102f),
            V(-.059f,.079f,.093f),V(.084f,.079f,.135f),
            V(.246f,.141f,-.158f),V(.451f,.181f,-.173f),V(.48f,.347f,-.157f)
        };

        static float Feather(float start,float end,float value) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,value));

        static BoneWeight Blend(int root,int joint,float weight)
        {
            return weight<.5f
                ? new BoneWeight{boneIndex0=root,weight0=1-weight,boneIndex1=joint,weight1=weight}
                : new BoneWeight{boneIndex0=joint,weight0=weight,boneIndex1=root,weight1=1-weight};
        }

        static BoneWeight SittingWeight(Vector3 p)
        {
            int side=p.x<0?0:1;
            float x=Mathf.Abs(p.x);
            if(p.y>.715f){
                float ear=Feather(.815f,.954f,p.y)*Feather(.055f,.125f,x)*Feather(.201f,.14f,p.z);
                if(ear>0)return Blend(Neck,Ear+side,ear);
                var eye=p-SitJoints[Iris+side];
                float socket=Feather(.048f,.02f,Mathf.Abs(eye.x))*Feather(.041f,.017f,Mathf.Abs(eye.y))
                    *Feather(.168f,.202f,p.z);
                if(socket>0)return Blend(Neck,Iris+side,socket);
            }
            if(p.z>.256f && p.y>.675f && p.y<.77f)return Blend(Neck,Nose,Feather(.256f,.316f,p.z));
            if(p.y>.61f)return Blend(Chest,Neck,Feather(.61f,.715f,p.y+.37f*Mathf.Max(0,p.z-.14f)));
            if(p.x>.295f && p.z<-.01f){
                // The white tip comes back over the nearer haunch.
                if(p.y>.33f)return Blend(TailBone+1,TailBone+2,Feather(.33f,.456f,p.y));
                float baseWeight=Feather(.295f,.372f,p.x+.2f*Mathf.Max(0,p.y-.12f));
                if(baseWeight<1)return Blend(0,TailBone,baseWeight);
                return Blend(TailBone,TailBone+1,Feather(.11f,.33f,p.y));
            }
            if(p.y>.465f && p.z>.151f && x<.095f)
                return Blend(Chest,Charm,Feather(.151f,.188f,p.z)*Feather(.465f,.52f,p.y));
            // Behind the two forelegs are the belly and the hind feet.
            // The wrists rake back at different angles. Taper the mask
            // toward the outer toes to keep the hind feet planted.
            float back=side==0 ? .024f-.192f*p.y+.82f*Mathf.Max(0,x-.089f)
                : .060f-.13f*p.y+1.63f*Mathf.Max(0,x-.106f);
            float leg=Feather(-.001f,.014f,p.z-back)*Feather(.156f,.142f,x);
            if(leg>0 && p.y<.32f){
                if(p.y<.115f)
                    return Blend(Foreleg+side,Paw+side,Feather(.115f,.059f,p.y));
                return Blend(0,Foreleg+side,leg*Feather(.32f,.186f,p.y));
            }
            return Blend(0,Chest,Feather(.285f,.48f,p.y));
        }

        static void FoxLids(Mesh mesh,Vector3[] vertices)
        {
            // Contract just the socket along a curved seam. Pull the dark
            // iris back as the fur closes over it, keeping the bridge rigid.
            var delta=new Vector3[vertices.Length];
            for(int side=0;side<2;side++){
                var eye=SitJoints[Iris+side];
                for(int i=0;i<vertices.Length;i++){
                    var d=vertices[i]-eye;
                    float width=Mathf.Abs(d.x);
                    float close=Feather(.069f,.029f,width)*Feather(.068f,.026f,Mathf.Abs(d.y))
                        *Feather(.16f,.194f,vertices[i].z)*Feather(.012f,.035f,Mathf.Abs(vertices[i].x));
                    delta[i]=V(0,-.94f*d.y-.002f+2*d.x*d.x,-.0055f)*close;
                }
                mesh.AddBlendShapeFrame(side==0?"Left lid":"Right lid",100,delta,null,null);
            }
        }

        void LoadFox(string name,Vector3[] joints,Func<Vector3,BoneWeight> weight,out Mesh mesh,out Material fur)
        {
            var source=new StaticGltf("Grounds."+name+".glb");
            var doc=source.Document;
            var slot=doc["materials"][0]["pbrMetallicRoughness"]["baseColorTexture"];
            var image=doc["images"][(int)doc["textures"][(int)slot["index"]]["source"]];
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,true){name=name+" coat",filterMode=FilterMode.Trilinear};
            owned.Add(tex);
            if(!ImageConversion.LoadImage(tex,source.ImageBytes(image),true))throw new InvalidDataException(name+" texture");
            fur=new Material(WardrobeModels.LitShader()){name=name+" fur"};
            owned.Add(fur);
            foreach(var key in new[]{"_MainTex","_BaseMap"})if(fur.HasProperty(key))fur.SetTexture(key,tex);
            foreach(var key in new[]{"_Color","_BaseColor"})if(fur.HasProperty(key))fur.SetColor(key,Color.white);
            foreach(var key in new[]{"_Glossiness","_Smoothness"})if(fur.HasProperty(key))fur.SetFloat(key,.16f);
            if(fur.HasProperty("_EmissionMap") && fur.HasProperty("_EmissionColor")){
                fur.SetTexture("_EmissionMap",tex);
                fur.SetColor("_EmissionColor",new Color(.39f,.36f,.33f));
                fur.EnableKeyword("_EMISSION");
            }
            mesh=new Mesh{name=name};
            owned.Add(mesh);
            source.FillMesh(mesh,0,false);
            mesh.bindposes=Array.ConvertAll(joints,p=>Matrix4x4.Translate(-p));
            var vertices=mesh.vertices;
            mesh.boneWeights=Array.ConvertAll(vertices,p=>weight(p));
            if(joints==SitJoints)FoxLids(mesh,vertices);
            mesh.UploadMeshData(true);
        }

        // Point lights around the grounds don't cast shadows. A feathered
        // contact under each animal stays on the snow while its feet lift.
        Mesh shadowDisc;
        Material shadowTint;
        void ContactShadow(Transform parent, Vector3 at, float w, float d)
        {
            if(!shadowDisc){
                var shader=Shader.Find("Sprites/Default");
                if(!shader || !shader.isSupported)return;
                shadowTint=new Material(shader){name="Fox contact"};
                shadowDisc=new Mesh{name="Soft contact"};
                owned.Add(shadowDisc);owned.Add(shadowTint);
                const int count=20;
                var vertices=new Vector3[count+1];
                var colors=new Color[count+1];
                var tri=new int[count*3];
                colors[0]=new Color(.015f,.02f,.058f,.55f);
                for(int i=0;i<count;i++){
                    vertices[i+1]=Orbit(Tau*i/count);
                    colors[i+1]=new Color(.015f,.02f,.058f,0);
                    tri[3*i+1]=1+(i+1)%count;
                    tri[3*i+2]=1+i;
                }
                shadowDisc.vertices=vertices;
                shadowDisc.colors=colors;
                shadowDisc.triangles=tri;
                shadowDisc.UploadMeshData(true);
            }
            var shade=Child(parent,"Snow contact",at);
            shade.localScale=V(w,1,d);
            shade.gameObject.AddComponent<MeshFilter>().sharedMesh=shadowDisc;
            var renderer=shade.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=shadowTint;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Transform[] FoxSkin(Transform root,bool seated)
        {
            if(seated && !seatedMesh)LoadFox("Bellwood",SitJoints,SittingWeight,out seatedMesh,out seatedFur);
            if(!seated && !runningMesh)LoadFox("Vixen",RunJoints,RunningWeight,out runningMesh,out runningFur);
            var rest=seated?SitJoints:RunJoints;
            var bones=new Transform[rest.Length];
            bones[0]=root;
            for(int i=1;i<rest.Length;i++){
                int parent=seated?SitParents[i]:(i>=7?i-4:0);
                string name=seated?SitNames[i]:i==1?"Neck":i==2?"Brush":(i<7?"Hip ":"Paw ")+i;
                bones[i]=Child(bones[parent],name,rest[i]-rest[parent]);
            }
            var skin=root.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.bones=bones;
            skin.rootBone=root;
            skin.sharedMesh=seated?seatedMesh:runningMesh;
            skin.sharedMaterial=seated?seatedFur:runningFur;
            skin.quality=SkinQuality.Bone2;
            var bounds=skin.sharedMesh.bounds;
            bounds.Expand(.47f);
            skin.localBounds=bounds;
            return bones;
        }


        static readonly Vector3[] RunJoints = {
            O, V(.01f,.343f,.209f), V(0,.347f,-.10f),
            V(-.034f,.258f,.18f), V(.065f,.258f,.18f), V(-.037f,.275f,-.066f), V(.072f,.275f,-.044f),
            V(-.035f,.132f,.184f), V(.062f,.132f,.192f), V(-.03f,.14f,-.123f), V(.075f,.14f,-.068f)
        };

        static BoneWeight RunningWeight(Vector3 p)
        {
            // The inner edge of the brush sweeps forward as it climbs toward
            // the rump. The rear hock passes within 2 cm of it in the bind pose.
            float gap=-.153f+.24f*Mathf.Clamp(p.y-.16f,0,.2f);
            if(p.z<gap)return Blend(0,2,Feather(.368f,.277f,p.y));
            if(p.z>.141f && p.y>.29f)return Blend(0,1,Feather(.293f,.413f,p.y+.32f*(p.z-.18f)));
            int leg=(p.z>.074f?3:5)+(p.x<.016f?0:1);
            float knee=RunJoints[leg+4].y;
            if(p.y<knee+.041f)return Blend(leg,leg+4,Feather(knee+.041f,knee-.034f,p.y));
            float hip=RunJoints[leg].y;
            return Blend(0,leg,Feather(hip+.048f,hip-.056f,p.y)*Feather(.14f,.062f,Mathf.Abs(p.z-RunJoints[leg].z)));
        }

        internal Action<float,float> Runner(Transform parent)
        {
            var runner=Child(parent,"Fox stride",O);
            ContactShadow(parent,V(0,.016f,0),.34f,.61f);
            runner.localScale=Vector3.one*1.54f;
            var bones=FoxSkin(runner,false);
            return (phase,watch)=>{
                float swing=Mathf.Sin(phase);
                runner.localPosition=V(-.024f,.047f*swing*swing,-.09f);
                runner.localRotation=Quaternion.Euler(-6*swing,-4*watch,3*watch);
                for(int i=0;i<4;i++){
                    float a=phase+(i%2)*.46f+(i<2?0:Mathf.PI);
                    float reach=32*Mathf.Sin(a);
                    // On recovery the haunches fold outside the front paws.
                    if(i>=2 && reach<0)reach*=.63f;
                    float flex=Mathf.Max(0,-Mathf.Cos(a));
                    bones[i+3].localRotation=Quaternion.Euler(reach+(i<2?-19:16)*flex,0,0);
                    bones[i+7].localRotation=Quaternion.Euler((i<2?47:-43)*flex,0,0);
                }
                bones[2].localRotation=Quaternion.Euler(22+8*Mathf.Cos(phase),12*Mathf.Sin(phase*.5f)+7*watch,0);
                bones[1].localRotation=Quaternion.Euler(5*swing-10*watch,-5-27*watch,-9*watch);
            };
        }
    }
}
