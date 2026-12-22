using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // One local figurine, shared by every room. The skinned mesh and the
    // sampled idle poses come from Authoring/quest/prepare_keeper.py.
    internal sealed class QuestKeeper
    {
        readonly Transform root,figure;
        readonly MeshRenderer rim;
        readonly Material brass,success,retry;
        float reacted=-10f;
        bool good;
        readonly Transform[] joints;
        readonly Pose[] poses;
        readonly float duration;
        readonly int frames;
        QuestRail mounted;

        internal static QuestKeeper Load(Transform holder,List<Object> owned)
        {
            var pivot=new GameObject("Clockwork stationmaster").transform;
            pivot.SetParent(holder,false);
            pivot.gameObject.SetActive(false);
            try
            {
                using var file=typeof(QuestKeeper).Assembly.GetManifestResourceStream("QuestStationmaster.bin");
                using var reader=new BinaryReader(file);
                return new QuestKeeper(pivot,reader,owned);
            }
            catch(Exception e)
            {
                Debug.LogWarning("[Native Cabaret] Stationmaster unavailable: "+e.Message);
                Object.Destroy(pivot.gameObject);
                return null;
            }
        }

        QuestKeeper(Transform pivot,BinaryReader r,List<Object> owned)
        {
            root=pivot;
            figure=new GameObject("Stationmaster").transform;
            figure.SetParent(root,false);
            if(r.ReadUInt32()!=0x314b5351)throw new InvalidDataException("Invalid QSK1 mesh");
            int bytes=r.ReadInt32(),vertices=r.ReadInt32(),indices=r.ReadInt32(),count=r.ReadInt32();
            frames=r.ReadInt32();
            duration=r.ReadSingle();
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,true){name="Stationmaster enamel"};
            owned.Add(texture);
            if(!HallPictures.Load(texture, r.ReadBytes(bytes),true))throw new InvalidDataException("Invalid atlas");
            var material=QuestReplaceKit.Lit(Color.white,.09f,.26f,new Color(.53f,.51f,.49f),owned);
            material.mainTexture=texture;
            if(material.HasProperty("_EmissionMap"))material.SetTexture("_EmissionMap",texture);
            var mesh=new Mesh{name="Stationmaster"};
            owned.Add(mesh);
            var points=new Vector3[vertices];
            var normals=new Vector3[vertices];
            var uv=new Vector2[vertices];
            var weights=new BoneWeight[vertices];
            Vector3 Triple()=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            for(int i=0;i<vertices;i++)
            {
                points[i]=Triple();
                normals[i]=Triple();
                uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
                weights[i]=new BoneWeight{
                    boneIndex0=r.ReadByte(),boneIndex1=r.ReadByte(),boneIndex2=r.ReadByte(),boneIndex3=r.ReadByte(),
                    weight0=r.ReadSingle(),weight1=r.ReadSingle(),weight2=r.ReadSingle(),weight3=r.ReadSingle()
                };
            }
            var faces=new int[indices];
            for(int i=0;i<indices;i++)faces[i]=r.ReadUInt16();
            joints=new Transform[count];
            var binds=new Matrix4x4[count];
            for(int i=0;i<count;i++)
            {
                joints[i]=new GameObject("Pin "+i).transform;
                joints[i].SetParent(figure,false);
                binds[i]=Matrix4x4.identity;
            }
            poses=new Pose[count*frames];
            for(int i=0;i<poses.Length;i++)
                poses[i]=new Pose(Triple(),new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
            mesh.vertices=points;mesh.normals=normals;mesh.uv=uv;mesh.triangles=faces;
            mesh.bindposes=binds;mesh.boneWeights=weights;
            var skin=figure.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=mesh;skin.sharedMaterial=material;
            skin.rootBone=figure;skin.bones=joints;
            skin.localBounds=new Bounds(Vector3.up*.5f,Vector3.one*1.5f);
            skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            skin.receiveShadows=false;

            // A die-cut clock face keeps the dark uniform legible against
            // unlit walls. The figure tilts on the foot while the rim lights.
            var clock=new QuestKit();
            var hub=new Vector3(0,.65f,.24f);
            clock.Cylinder(hub,Quaternion.identity,.39f,.048f,36);
            clock.Box(new Vector3(0,.20f,.25f),new Vector3(.48f,.50f,.047f));
            clock.Make(root,QuestReplaceKit.Lit(new Color(.03f,.22f,.22f),.18f,.41f,new Color(.008f,.07f,.065f),owned),"Enamel back",owned);
            var border=new QuestKit();
            border.Ring(hub+Vector3.back*.028f,Quaternion.identity,.385f,.016f,36);
            for(int i=0;i<12;i++)
            {
                var q=Quaternion.Euler(0,0,i*30);
                border.Box(hub+q*new Vector3(0,.323f,-.03f),new Vector3(.019f,i%3==0?.071f:.033f,.018f),q);
            }
            brass=QuestReplaceKit.Lit(new Color(.97f,.64f,.27f),.45f,.38f,new Color(.24f,.12f,.034f),owned);
            success=QuestReplaceKit.Lit(new Color(.25f,1f,.62f),.22f,.4f,new Color(.25f,1f,.65f),owned);
            retry=QuestReplaceKit.Lit(new Color(1f,.46f,.15f),.22f,.4f,new Color(1f,.31f,.08f),owned);
            rim=border.Make(root,brass,"Hour marks",owned).GetComponent<MeshRenderer>();
            var shelf=new QuestKit();
            shelf.Box(new Vector3(0,-.056f,0),new Vector3(.86f,.095f,.53f));
            for(int side=-1;side<=1;side+=2)
                shelf.Box(new Vector3(.27f*side,-.18f,.13f),new Vector3(.085f,.31f,.082f),Quaternion.Euler(-44,0,0));
            shelf.Make(root,QuestReplaceKit.Lit(new Color(.31f,.11f,.045f),.08f,.4f,Color.black,owned),"Walnut corbel",owned);
            var trim=new QuestKit();
            trim.Box(new Vector3(0,-.05f,0),new Vector3(.87f,.023f,.54f));
            trim.Cylinder(Vector3.zero,Quaternion.Euler(90,0,0),.25f,.022f,24);
            trim.Make(root,brass,"Brass foot",owned);
        }

        internal void Respond(bool accepted)
        {
            reacted=Time.unscaledTime;
            good=accepted;
            rim.sharedMaterial=good?success:retry;
        }

        internal void Hide()
        {
            if(!root.gameObject.activeSelf)return;
            root.gameObject.SetActive(false);
            mounted=null;
        }

        internal void Place(QuestRail rail)
        {
            if(!rail.Root.gameObject.activeSelf){Hide();return;}
            if(rail!=mounted)
            {
                mounted=rail;
                reacted=-10;rim.sharedMaterial=brass;figure.localRotation=Quaternion.identity;
                root.SetParent(rail.Root,false);
                root.localPosition=rail.Perch;
                root.localRotation=Quaternion.identity;
                root.localScale=Vector3.one*rail.Height;
                root.gameObject.SetActive(true);
            }
            if(reacted>=0)
            {
                float u=Mathf.Clamp01((Time.unscaledTime-reacted)/.64f);
                float motion=Mathf.Sin(u*Mathf.PI);
                figure.localRotation=good?Quaternion.Euler(-9f*motion,0,0):
                    Quaternion.Euler(0,12f*Mathf.Sin(4f*Mathf.PI*u)*motion,0);
                if(u>=1){reacted=-10;rim.sharedMaterial=brass;figure.localRotation=Quaternion.identity;}
            }
            float frame=Mathf.Repeat(Time.unscaledTime,duration)/duration*frames;
            int sample=Mathf.FloorToInt(frame);
            float t=frame-sample;
            int a=sample%frames*joints.Length,b=(sample+1)%frames*joints.Length;
            for(int i=0;i<joints.Length;i++)
                joints[i].SetLocalPositionAndRotation(Vector3.Lerp(poses[a+i].position,poses[b+i].position,t),
                    Quaternion.Slerp(poses[a+i].rotation,poses[b+i].rotation,t));
        }
    }
}
