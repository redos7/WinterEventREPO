using System;
using System.IO;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // The seated animal and its miniature share one skin. Positions are
        // rest-space metres after the orientation in Authoring/estate/foxes.py.
        Mesh seatedMesh, runningMesh;
        Material seatedFur, runningFur;
        static readonly Vector3[] SitJoints = {
            O, V(0,.646f,.066f), V(.166f,.12f,-.13f), V(.067f,.34f,.126f), V(0,.809f,.21f)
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
            // Eyelids follow the muzzle, while the collar stays on the chest.
            if(p.y>.7f && p.z>.135f){
                float eye=Feather(.083f,.031f,Mathf.Abs(p.y-.809f))*
                    Feather(.073f,.026f,Mathf.Abs(Mathf.Abs(p.x)-.07f))*Feather(.135f,.174f,p.z);
                return Blend(1,4,eye);
            }
            if(p.y>.565f)return Blend(0,1,Feather(.565f,.708f,p.y));
            if(p.x>.175f)return Blend(0,2,Feather(.218f,.389f,p.x));
            return Blend(0,3,Feather(.004f,.023f,p.x)*Feather(.158f,.123f,p.x)*
                Feather(.037f,.101f,p.z)*Feather(.39f,.20f,p.y));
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
            mesh.boneWeights=Array.ConvertAll(mesh.vertices,p=>weight(p));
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
                int parent=seated?(i==4?1:0):(i>=7?i-4:0);
                string name=i==1?"Neck":i==2?"Brush":seated?(i==3?"Paw":"Blink"):(i<7?"Hip ":"Paw ")+i;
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

        internal Action<float> Runner(Transform parent)
        {
            var runner=Child(parent,"Fox stride",O);
            ContactShadow(parent,V(0,.016f,0),.34f,.61f);
            runner.localScale=Vector3.one*1.54f;
            var bones=FoxSkin(runner,false);
            return phase=>{
                float swing=Mathf.Sin(phase);
                runner.localPosition=V(-.024f,.047f*swing*swing,-.09f);
                runner.localRotation=Quaternion.Euler(-6*swing,0,0);
                for(int i=0;i<4;i++){
                    float a=phase+(i%2)*.46f+(i<2?0:Mathf.PI);
                    float reach=32*Mathf.Sin(a);
                    // On recovery the haunches fold outside the front paws.
                    if(i>=2 && reach<0)reach*=.63f;
                    float flex=Mathf.Max(0,-Mathf.Cos(a));
                    bones[i+3].localRotation=Quaternion.Euler(reach+(i<2?-19:16)*flex,0,0);
                    bones[i+7].localRotation=Quaternion.Euler((i<2?47:-43)*flex,0,0);
                }
                bones[2].localRotation=Quaternion.Euler(22+8*Mathf.Cos(phase),12*Mathf.Sin(phase*.5f),0);
                bones[1].localRotation=Quaternion.Euler(5*Mathf.Sin(phase),-8,0);
            };
        }
    }
}
