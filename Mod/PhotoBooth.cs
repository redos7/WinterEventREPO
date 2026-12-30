using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    // The timestamp is shared. The preview stays local until its owner presses Save.
    internal sealed partial class PhotoBooth : MonoBehaviour
    {
        internal const string Key="StarlightCabaret.photobooth.market";
        internal static readonly Vector3 Centre=new Vector3(17.2f,0,-31.6f);
        /// The middle of its open side, where one walks in (the lens looks back from there; see Inside).
        internal static readonly Vector3 Entrance=Centre+Vector3.forward*1.45f;
        const float Shutter=3, End=9;
        static int Clock=>EstateCue.Clock;
        static bool OnRug(Vector3 pos){
            var p=pos-Centre;
            return Mathf.Abs(p.x)<=1.58f && p.z>=-1.06f && p.z<=.85f && p.y>=.1f && p.y<=2.35f;
        }

        // The aperture is wider than the embroidered rug. Stay in the live view
        // right up to the walls, including low poses and the doorstep.
        static bool Inside(Vector3 pos)
        {
            var p=pos-Centre;
            return Mathf.Abs(p.x)<=1.94f && p.z>=-1.35f && p.z<=1.45f && p.y>=-.45f && p.y<=2.78f;
        }

        static readonly AccessTools.FieldRef<PlayerAvatar,bool> Tumbling=AccessTools.FieldRefAccess<PlayerAvatar,bool>("isTumbling");
        static readonly AccessTools.FieldRef<PlayerAvatar,PlayerTumble> Tumble=AccessTools.FieldRefAccess<PlayerAvatar,PlayerTumble>("tumble");
        // Ctrl scales the stock collider a second time on a native crouch.
        // Q disables it altogether. Follow the same bodies the camera sees.
        internal static Vector3 GuestCentre(PlayerController pc)=>BodyCentre(pc,pc.rb.position)-CabaretPlugin.Origin;

        // World-space centre for a sampled foot position. Presentation and
        // interaction must measure reach from the same pose, including Ctrl/Q.
        internal static Vector3 BodyCentre(PlayerController pc,Vector3 feet)
        {
            var avatar=PlayerAvatar.instance;
            var tumble=avatar && Tumbling(avatar)?Tumble(avatar):null;
            if(tumble)return tumble.transform.position;
            return feet+Vector3.up*(pc && pc.Crouching?.2125f:.85f);
        }

        Camera lens;
        Action<float,bool> lightShow;
        readonly PhotoUpload upload=new PhotoUpload();
        AudioSource voice;
        AudioClip tick,click;
        Light fill,softbox;
        readonly Light[] lanterns=new Light[2];
        MeshRenderer[] studio;
        MaterialPropertyBlock dimmer;
        int solo,stamp,beat=-1,portraitLayers;
        float age=float.PositiveInfinity;
        RenderTexture preview;
        Texture2D portrait;
        int shown=-1,posingFrame=-2;
        bool onRug;
        float opened,printed;
        float nextFrame;
        bool failed,saved,saveError,lit,archiveRequested;
        readonly List<Renderer> body=new List<Renderer>(),revealed=new List<Renderer>();

        internal void Bind(Action<float,bool> lights,AudioClip timer,AudioClip shutter,MeshRenderer[] scenery)
        {
            lightShow=lights;tick=timer;click=shutter;
            // Keep the painted set in the same twilight as the grounds. The
            // portrait camera restores the full pigments only for its own pass.
            studio=scenery;
            dimmer=new MaterialPropertyBlock();
            dimmer.SetColor("_EmissionColor",Color.white*.42f);
            dimmer.SetColor("_Color",new Color(.90f,.91f,.96f,1));
            foreach(var panel in studio)panel.SetPropertyBlock(dimmer);
            for(int i=0;i<lanterns.Length;i++){
                var lamp=lanterns[i]=new GameObject("Photo lodge lantern").AddComponent<Light>();
                lamp.transform.SetParent(transform,false);
                lamp.transform.localPosition=EstateLife.BoothLamp(i*2-1)+Vector3.forward*.36f;
                lamp.type=LightType.Point;lamp.color=StallLamps.Warm2800;
                StallLamps.Tame(lamp);
                lamp.range=5.1f;lamp.enabled=false;
            }
            var mount=new GameObject("Photo booth lens").transform;
            mount.SetParent(transform,false);
            mount.localPosition=new Vector3(0,1.405f,2.04f);
            mount.localRotation=Quaternion.Euler(5,180,0);
            lens=mount.gameObject.AddComponent<Camera>();
            lens.enabled=false;
            lens.orthographic=true;
            lens.orthographicSize=1.334f;
            lens.aspect=4f/3;
            lens.nearClipPlane=.65f;
            lens.farClipPlane=3.62f;
            lens.allowMSAA=true;
            lens.allowHDR=false;
            lens.useOcclusionCulling=false;
            lens.clearFlags=CameraClearFlags.SolidColor;
            lens.backgroundColor=new Color32(21,23,42,255);
            portraitLayers=LayerMask.GetMask("Default","PlayerVisuals","PlayerVisualsLocal");
            voice=mount.gameObject.AddMapSound();
            voice.playOnAwake=false;voice.spatialBlend=1;voice.dopplerLevel=0;
            voice.rolloffMode=AudioRolloffMode.Linear;voice.minDistance=1.8f;voice.maxDistance=10;
            fill=new GameObject("Portrait light").AddComponent<Light>();
            fill.transform.SetParent(transform,false);
            fill.transform.localPosition=new Vector3(-.62f,2.05f,1.36f);
            fill.type=LightType.Point;fill.color=new Color32(255,238,215,255);
            fill.range=5f;fill.shadows=LightShadows.None;fill.enabled=false;
            softbox=new GameObject("Portrait bounce").AddComponent<Light>();
            softbox.transform.SetParent(transform,false);
            softbox.transform.localPosition=new Vector3(1.05f,1.27f,1.66f);
            softbox.type=LightType.Point;softbox.color=new Color32(197,227,255,255);
            softbox.range=5f;softbox.intensity=2.3f;softbox.enabled=false;
            softbox.renderMode=fill.renderMode=LightRenderMode.ForcePixel;
        }

        internal void Tick(Vector3 pos)
        {
            var room=CabaretNetwork.Online?CabaretNetwork.Room:null;
            int? shared=room?.CustomProperties[Key] as int?;
            // A native world without the matching walls cannot host the booth.
            bool available=!NativeCabaretClient.Active || shared.HasValue;
            if(gameObject.activeSelf!=available)gameObject.SetActive(available);
            if(!available)return;
            var delta=pos-Centre;
            int start=room==null?solo:shared??0;
            if(stamp!=start){
                Release();stamp=start;beat=-1;
                failed=saved=saveError=archiveRequested=false;
            }
            age=PostRules.Age(Clock,stamp);
            // Fade the pools across the approach. The glass itself remains
            // visible from the platform even when the point lights are culled.
            bool near=delta.sqrMagnitude<16*16;
            float fade=near?Mathf.SmoothStep(1,0,(delta.magnitude-11)/5):0;
            foreach(var lamp in lanterns){
                lamp.enabled=near;
                if(near)lamp.intensity=1.47f*NightLevels.LampsOutdoors*fade;
            }
            fill.enabled=near;
            softbox.enabled=false;
            if(Inside(pos) && !OwnShadow.Hidden && !StageRoles.Flying){
                if(portrait && age>=End)Release();
                if(shown<0)opened=Time.unscaledTime;
                shown=Time.frameCount;
                onRug=OnRug(pos);
            }else if(shown>=0){
                Release();
                failed=false;
            }
            if(lit||near)lightShow(age,near);
            lit=near;
            if(!near)return;

            int step=age<4?(int)age:-1;
            if(beat!=step){
                beat=step;
                if(step>=0 && age-step<.45f){
                    voice.PlayOneShot(step==3?click:tick,step==3?.75f:.54f);
                }
            }
            // A brief warm pulse after the exposure, never a full-screen flash.
            float pulse=Mathf.Clamp01(1-Mathf.Abs(age-Shutter-.10f)*10);
            fill.intensity=(1.12f+1.6f*pulse)*fade;
        }

        internal bool Use(Vector3 pos,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            if(!isActiveAndEnabled || OwnShadow.Hidden || StageRoles.Flying)return false;
            if(!OnRug(pos)){
                var p=pos-Centre;
                if(Mathf.Abs(p.x)>1.82f || p.z< -1.34f || p.z>3.3f || p.y<.1f || p.y>2.35f)return false;
                hint=L.T("Фотобудка • Встаньте на ковёр");
                return true;
            }
            // A native room allows posing in a tumble but requires getting up
            // before triggering the shutter or starting a transfer.
            if(NativeCabaretClient.Active && PlayerAvatar.instance && Tumbling(PlayerAvatar.instance) && (age>=End || portrait)){
                hint=L.T("Фотобудка • Встаньте, чтобы воспользоваться камерой");
                return true;
            }
            if(stamp==0 || (!NativeCabaretClient.Active && age>=End)){
                hint=L.F("{0}   Фотобудка • Сделать снимок",key);
                if(pressed){
                    int now=Clock;
                    if(now==0)now=1;
                    if(CabaretNetwork.Online){
                        // The native world chooses its timestamp. Player-hosted rooms use Photon time.
                        var room=CabaretNetwork.Room;
                        var expected=room.CustomProperties.ContainsKey(Key)?new Props{{Key,stamp}}:null;
                        room.SetCustomProperties(new Props{{Key,NativeCabaretClient.Active?1:now}},expected);
                    }else solo=now;
                }
                return true;
            }
            if(failed)hint=L.T("Не удалось сделать снимок");
            else if(age<Shutter)hint=upload.Available?
                L.F("Фото и ники могут появиться на сайте • {0}",Mathf.CeilToInt(Shutter-age)):
                L.F("Смотрите на выход • {0}",Mathf.CeilToInt(Shutter-age));
            else if(portrait){
                if(pressed && !saved){
                    if(clean && upload.Available && !archiveRequested)archiveRequested=upload.Start(clean,stamp,heads);
                    Save();
                }
                hint=saved?L.T("Снимок сохранён в StarlightCabaret/Photos"):
                    saveError?L.F("{0}   Ошибка записи • Повторить",key):
                    clean && upload.Available?L.F("{0}   Сохранить PNG и отправить фото с никами на сайт",key):
                    L.F("{0}   Сохранить снимок • PNG",key);
            }
            else hint=L.T("Фотобудка • Проявляем снимок");
            return true;
        }

        // The viewfinder belongs to the room, independently of which object
        // consumes E. Render after movement and costume animations for this pose.
        void LateUpdate()
        {
            if(shown!=Time.frameCount || failed || portrait)return;
            try{
                // Only a guest present for this countdown can develop its print.
                // An idle preview or an arrival after the shutter never qualifies.
                if(onRug && age>=Shutter && age<Shutter+1 && posingFrame==Time.frameCount-1){
                    Print();
                    printed=Time.unscaledTime;
                    ReleasePreview();
                    return;
                }
                if(onRug && age<Shutter)posingFrame=Time.frameCount;
                if(Time.unscaledTime<nextFrame)return;
                if(!preview)preview=RenderTexture.GetTemporary(640,480,24,RenderTextureFormat.ARGB32);
                Expose(preview);
                nextFrame=Time.unscaledTime+(age<Shutter?1f/20:1f/12);
            }catch(Exception e){
                Debug.LogWarning("[Starlight Cabaret] Photo booth capture failed: "+e.Message);
                failed=true;
                Release();
            }
        }

        void Expose(RenderTexture target)
        {
            var previous=RenderTexture.active;
            float level=fill.intensity;
            var main=Camera.main;
            lens.cullingMask=((main?main.cullingMask:~0) | portraitLayers) & ~(1<<5);
            try{
                // ApplyLocalVisibilityBody makes the first-person body and its costume
                // shadows-only. Reveal those meshes just for this synchronous camera pass.
                var avatar=PlayerAvatar.instance;
                var visual=avatar?avatar.playerAvatarVisuals:null;
                if(visual && visual.animBotRoot && !OwnShadow.Hidden){
                    visual.animBotRoot.GetComponentsInChildren(false,body);
                    foreach(var r in body){
                        if(!r.enabled || r.forceRenderingOff || r.shadowCastingMode!=ShadowCastingMode.ShadowsOnly)continue;
                        revealed.Add(r);
                        r.shadowCastingMode=ShadowCastingMode.On;
                    }
                }
                // Keep exposure independent of the pulse and of which frame crosses three seconds.
                foreach(var lamp in lanterns)lamp.enabled=false;
                foreach(var panel in studio)panel.SetPropertyBlock(null);
                fill.intensity=2.8f;
                softbox.enabled=true;
                lens.targetTexture=target;
                // The moon otherwise casts a hard line from the lintel across
                // guests' hats. Use the stage camera's indoor pass under the roof.
                bool moon=MoonLight.Shown>0;
                if(moon)MoonLight.Indoors(true);
                try{lens.Render();}
                finally{if(moon)MoonLight.Indoors(false);}
            }finally{
                foreach(var panel in studio)panel.SetPropertyBlock(dimmer);
                foreach(var lamp in lanterns)lamp.enabled=lit;
                softbox.enabled=false;
                fill.intensity=level;
                foreach(var r in revealed)if(r)r.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                revealed.Clear();body.Clear();
                lens.targetTexture=null;
                RenderTexture.active=previous;
            }
        }

        void Print()
        {
            const int w=Width,h=Height;
            var previous=RenderTexture.active;
            // Resolve the antialiased silhouette before reading back the finished print.
            var desc=new RenderTextureDescriptor(w,h,RenderTextureFormat.ARGB32,24){msaaSamples=4};
            desc.msaaSamples=SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc);
            var target=RenderTexture.GetTemporary(desc);
            RenderTexture flat=null;
            GameObject labels=null;
            try{
                if(desc.msaaSamples>1)flat=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
                void Read(ref Texture2D photo){
                    Expose(target);
                    if(flat)Graphics.Blit(target,flat);
                    RenderTexture.active=flat?flat:target;
                    photo=new Texture2D(w,h,TextureFormat.RGB24,false){name="Market portrait"};
                    photo.ReadPixels(new Rect(0,0,w,h),0,0,false);
                    photo.Apply(false);
                }
                if(upload.Available)Read(ref clean);
                labels=new GameObject("Portrait nicknames");
                MakeNames(labels);
                Read(ref portrait);
            }finally{
                if(labels){labels.SetActive(false);Destroy(labels);}
                foreach(var plate in plates)Destroy(plate);
                plates.Clear();
                RenderTexture.active=previous;
                if(flat)RenderTexture.ReleaseTemporary(flat);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        void Save()
        {
            try{
                var folder=PrivateFolder.Photos; // not in the config: that goes along in every shared mod profile
                Directory.CreateDirectory(folder);
                var bytes=portrait.EncodeToPNG();
                if(bytes==null || bytes.Length==0)throw new IOException("Empty PNG");
                var name="Cabaret-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".png";
                using(var file=new FileStream(Path.Combine(folder,name),FileMode.CreateNew))
                    file.Write(bytes,0,bytes.Length);
                saved=true;
            }catch(Exception e){
                Debug.LogWarning("[Starlight Cabaret] Photo booth save failed: "+e.Message);
                saveError=true;
            }
        }

        void OnGUI()
        {
            upload.Draw();
            if(shown!=Time.frameCount || Event.current.type!=EventType.Repaint)return;
            Texture image=portrait?(Texture)portrait:preview;
            if(image)DrawFinder(image);
        }

        void ReleasePreview()
        {
            if(preview)RenderTexture.ReleaseTemporary(preview);
            preview=null;
            nextFrame=0;
        }
        void Release()
        {
            ReleasePreview();
            if(portrait)Destroy(portrait);
            if(clean)Destroy(clean);
            clean=null;
            heads.Clear();guests.Clear();
            portrait=null;
            shown=-1;
            posingFrame=-2;
        }
        void Update()
        {
            upload.Tick();
            // Spectating or travelling to a quest room can bypass the estate tick entirely.
            if(shown>=0 && shown<Time.frameCount-1)Release();
        }
        void OnDisable(){Release();upload.Cancel();}
    }
}
