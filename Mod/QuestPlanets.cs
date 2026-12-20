using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // The front of the console is -Z. Use the same meridian and polar
        // convention as Authoring/orrery_surfaces.cpp, with a seam at the back.
        Mesh GlobeMesh()
        {
            const int w=64,h=40;
            var v=new Vector3[(w+1)*(h+1)];
            var uv=new Vector2[v.Length];
            var faces=new List<int>(6*w*(h-1));
            for(int row=0;row<=h;row++)
            {
                float lat=Mathf.PI*((float)row/h-.5f);
                for(int i=0;i<=w;i++)
                {
                    float lon=2*Mathf.PI*((float)i/w-.5f);
                    int a=row*(w+1)+i, c=a+w+1;
                    v[a]=row==0?Vector3.down:row==h?Vector3.up:
                        new Vector3(Mathf.Sin(lon)*Mathf.Cos(lat),Mathf.Sin(lat),-Mathf.Cos(lon)*Mathf.Cos(lat));
                    uv[a]=new Vector2((float)i/w,(float)row/h);
                    if(i==w||row==h)continue;
                    if(row>0){faces.Add(a);faces.Add(c);faces.Add(a+1);}
                    if(row<h-1){faces.Add(a+1);faces.Add(c);faces.Add(c+1);}
                }
            }
            var globe=new Mesh{name="Orrery globe",vertices=v,normals=v,uv=uv};
            globe.SetTriangles(faces,0);
            owned.Add(globe);
            return globe;
        }

        Material GlobePaint(int index)
        {
            var label="Orbit"+index;
            var texture=new Texture2D(2,2,TextureFormat.RGB24,true) {
                name=label,wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp,
                filterMode=FilterMode.Trilinear,ignoreMipmapLimit=true };
            owned.Add(texture);
            using var stream=typeof(Places).Assembly.GetManifestResourceStream("SkyArt."+label+".png");
            using var data=new MemoryStream();
            stream.CopyTo(data);
            if(!ImageConversion.LoadImage(texture,data.ToArray(),true))throw new InvalidDataException(label);
            var shader=Shader.Find("Unlit/Texture");
            bool unlit=shader && shader.isSupported;
            var m=new Material(unlit?shader:WardrobeModels.LitShader()){name=label,mainTexture=texture};
            owned.Add(m);
            if(!unlit)
            {
                m.color=Color.black;
                m.SetColor("_EmissionColor",Color.white);
                m.SetTexture("_EmissionMap",texture);
                m.EnableKeyword("_EMISSION");
                if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",0);
            }
            return m;
        }

        static float OrbitRadius(int i) => i==0?.34f:i==1?.604f:.88f;

        // A continuous brass core closes the gaps between the 48 individual
        // lengths of each engraved track when the telescope is at full zoom.
        void FitTracks(Transform model,Transform chart)
        {
            var wire=new QuestKit();
            for(int i=0;i<3;i++)wire.Ring(Vector3.zero,Quaternion.identity,OrbitRadius(i),.0069f,48,8);
            var rails=wire.Make(model,Paint("Orbit brass"),"Track cores",owned);
            Instantiate(rails,chart,false);
            Triangles+=wire.Triangles;
        }

        Transform MakePlanet(Transform model,int i,Mesh globe)
        {
            var pivot=new GameObject("Planet "+i).transform;
            pivot.SetParent(model,false);
            var body=new GameObject(i==0?"Frost":i==1?"Vermilion":"Pearl").transform;
            body.SetParent(pivot,false);
            // Leave space behind the ring for the brass track, and 2 cm in
            // front at the console camera's unusually close 2.2 m clip plane.
            body.localPosition=new Vector3(0,OrbitRadius(i),-.124f);
            var pin=new QuestKit();
            pin.Cylinder(Vector3.forward*.08f,Quaternion.identity,.011f,.092f);
            pin.Cylinder(Vector3.forward*.104f,Quaternion.identity,.019f,.014f);
            pin.Make(body,Paint("Orbit brass"),"Spindle",owned);
            Triangles+=pin.Triangles;
            var world=new GameObject("Globe");
            world.transform.SetParent(body,false);
            world.transform.localScale=Vector3.one*(i==0?.08f:i==1?.09f:.113f);
            world.AddComponent<MeshFilter>().sharedMesh=globe;
            var r=world.AddComponent<MeshRenderer>();
            r.sharedMaterial=GlobePaint(i);
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            Materials++;
            Triangles+=(int)globe.GetIndexCount(0)/3;
            if(i==1)
            {
                var tilt=Quaternion.AngleAxis(19,Vector3.forward)*Quaternion.AngleAxis(68,Vector3.right);
                var rim=new QuestKit();var belt=new QuestKit();
                rim.Ring(Vector3.zero,tilt,.119f,.0027f,96);
                rim.Ring(Vector3.zero,tilt,.16f,.0021f,96);
                belt.Ring(Vector3.zero,tilt,.132f,.0072f,96,10);
                belt.Ring(Vector3.zero,tilt,.148f,.0046f,96,8);
                rim.Make(body,Paint("Star glass"),"Ice grains",owned);
                belt.Make(body,Paint("Orbit brass"),"Golden belts",owned);
                Triangles+=rim.Triangles+belt.Triangles;
            }
            return pivot;
        }

        // The ring and the key light keep their angle as the arm travels. A
        // planet on the console always matches its portrait on the sky chart.
        static void TurnPlanet(Transform pivot,Quaternion heading)
        {
            pivot.localRotation=heading;
            pivot.GetChild(0).localRotation=Quaternion.Inverse(heading);
        }
    }
}
