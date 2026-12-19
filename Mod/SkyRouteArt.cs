using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        void BuildSkyRoute(JToken box)
        {
            var a=air;
            var toy=box["flight"];
            var kit=toy["air"];
            var frame=concert.Frame;
            a.Ticket=DrawParts(frame,"Starfall boarding gift",kit["gifts"][1]);
            a.Ticket.localScale=Vector3.one*.43f;
            a.Ticket.localPosition=new Vector3(-.366f,.473f,.198f);
            SetPiece(a.Ticket,false);
            a.Root=new GameObject("Songbird Square above the clouds").transform;
            a.Root.SetParent(transform,false);
            a.Root.localPosition=Vector3.up*SkyHeight;
            var root=a.Root;
            SetPiece(root,false);
            DrawParts(root,"Ice lake and northern peaks",kit["terrain"]);
            ArtPart(root,"Songbird Square from above","town");
            foreach (var pine in kit["trees"])
            {
                var tr=DrawParts(root,"Snow fir",kit["pine"]);
                tr.localPosition=V(pine);
                tr.localScale=Vector3.one*((float)pine[3]*.25f);
                tr.localRotation=Quaternion.Euler(0,tr.localPosition.x*301,0);
            }
            a.Stag=DrawParts(root,"Stag of the North",kit["body"]);
            a.Head=DrawParts(a.Stag,"Crown of stars",kit["head"]);
            a.Head.localPosition=new Vector3(0,6.21f,1.79f);
            a.Sled=DrawParts(root,"Starfall passenger sleigh",toy["sleigh"]);
            a.Sled.localScale=Vector3.one*7.52f;
            a.Driver=DrawParts(a.Sled,"Dawn Owl pilot",toy["pilot"]);
            a.Driver.localPosition=new Vector3(.08f,.021f,0);
            a.Driver.localScale=Vector3.one*.61f;
            for (int i=0;i<3;i++)
            {
                var at=a.Targets[i]=V(kit["targets"][i]);
                var chimney=DrawParts(root,"Delivery chimney "+i,kit["stack"]);
                chimney.localPosition=at;
                var label=a.Signs[i]=DrawParts(root,"Roof seal "+i,kit["labels"][i]);
                label.localPosition=at+new Vector3(0,-.506f,.462f);
                label.localRotation=Quaternion.Euler(-23,0,0);
                a.Rings[i]=DrawParts(root,"Drop window "+i,kit["ready"]);
                a.Complete[i]=DrawParts(root,"Delivered "+i,kit["filled"]);
                a.Rings[i].localPosition=a.Complete[i].localPosition=at+Vector3.up*.072f;
                var gift=a.Presents[i]=DrawParts(root,"Wrapped parcel "+i,kit["gifts"][i]);
                var seal=DrawParts(gift,"Shipping label",kit["labels"][i]);
                seal.localPosition=new Vector3(0,-.034f,.241f);
                seal.localScale=Vector3.one*.432f;
                var deer=a.Deer[i]=DrawParts(root,"Flying reindeer "+i,box["deer"]);
                deer.localScale=Vector3.one*4.45f;
                var medal=DrawParts(deer,"Sky harness "+i,toy["emblems"][i]);
                medal.localPosition=new Vector3(-.009f,.003f,.051f);
                medal.localScale=Vector3.one*.71f;
                a.Rope[i]=DrawParts(root,"Gilded traces "+i,toy["rein"]);
            }
            for (int i=0;i<a.Sparks.Length;i++)
                a.Sparks[i]=DrawParts(root,"Comet dust",kit["spark"]);
            a.Wind=Emitter(a.Sled,Vector3.zero,4,15);
            a.Song=Emitter(a.Sled,Vector3.zero,4,15);
            a.Chord=Emitter(a.Sled,Vector3.zero,4,15);
            if (clips.TryGetValue("places-wind-boards",out var wind))
            {
                a.Wind.clip=wind;
                a.Wind.loop=true;
                a.Wind.volume=.13f;
            }
            Camera.onPreCull+=FlightCamera;
            Camera.onPostRender+=RestoreFlightCamera;
        }

        void UnbindFlight()
        {
            Camera.onPreCull-=FlightCamera;
            Camera.onPostRender-=RestoreFlightCamera;
            RestoreFlightCamera(air.Lens);
        }

        // Only move the game camera during its own render. Character control, aim
        // input, reflection probes and the other viewing instruments retain their pose.
        void FlightCamera(Camera cam)
        {
            var a=air;
            if (!isActiveAndEnabled || !a.Root || !a.Root.gameObject.activeInHierarchy ||
                a.Lens || cam!=Camera.main || !estate.Visible || SkyPilot!=Visitor) return;
            a.Lens=cam;
            a.SavedPosition=cam.transform.position;
            a.SavedRotation=cam.transform.rotation;
            a.SavedFov=cam.fieldOfView;
            float age=Mathf.Max(0,MailAge(SkyStart));
            float finale=SkyFinale(age,Delivered,CrownStart);
            float pan=Sweep(finale,1.2f,6.4f);
            Vector3 seat=SkySeat(age,finale)-Vector3.up*SkyHeight;
            Vector3 from=seat+new Vector3(-3.07f,4.47f,5.09f);
            Vector3 focus=seat+new Vector3(.67f,-1.36f,-.46f);
            from=Vector3.Lerp(from,new Vector3(-3.2f+Mathf.Sin(finale*.43f)*1.34f,5.87f,9.08f),pan);
            focus=Vector3.Lerp(focus,new Vector3(-1.3f,3.22f,-7.56f),pan);
            cam.fieldOfView=Mathf.Lerp(56,57,pan);
            cam.transform.SetPositionAndRotation(a.Root.TransformPoint(from),
                Quaternion.LookRotation(a.Root.TransformDirection(focus-from),a.Root.up));
        }

        void RestoreFlightCamera(Camera cam)
        {
            var a=air;
            if (!a.Lens || a.Lens!=cam) return;
            cam.transform.SetPositionAndRotation(a.SavedPosition,a.SavedRotation);
            cam.fieldOfView=a.SavedFov;
            a.Lens=null;
        }

        void UpdateSkyRoute()
        {
            var a=air;
            if (!a.Root) return;
            bool unlocked=OwlDeer==3;
            SetPiece(a.Ticket,unlocked);
            if (!unlocked) return;
            a.Ticket.localRotation=Quaternion.Euler(0,-11+8*Mathf.Sin(Time.time*2),0);
            int start=SkyStart, mask=Delivered, owner=SkyPilot;
            bool ride=owner==Visitor && start!=0;
            if (ride && !CabaretNetwork.Online && LandDue(start,mask,CrownStart))
            {
                Pilot(false);
                ride=false;
            }
            if (!ride)
            {
                if (a.Root.gameObject.activeSelf) SetPiece(a.Root,false);
                a.LastLaunch=0;
                return;
            }
            SetPiece(a.Root,true);
            float age=Mathf.Max(0,MailAge(start));
            float finale=SkyFinale(age,mask,CrownStart);
            if (a.LastLaunch!=start)
            {
                a.LastLaunch=start;
                a.Selected=mask==7 ? 0 : (mask&1)==0 ? 0 : (mask&2)==0 ? 1 : 2;
                a.LastMask=mask;
                a.Released=a.Bad=-10;
                a.Dropped=a.Result=-1;
                a.Changed=-10;
                a.Finale=false;
                a.Wind.Play();
                PostSound(a.Song,"places-starfall",.45f);
            }
            if (finale>=1 && !a.Finale)
            {
                a.Finale=true;
                a.Song.Stop();
                PostSound(a.Song,"places-north",.57f);
            }
            if (mask!=a.LastMask)
            {
                a.LastMask=mask;
                if (mask!=7 && (mask&(1<<a.Selected))!=0)
                    for (int i=0;i<3;i++) if ((mask&(1<<i))==0) a.Selected=i;
            }
            Vector3 seat=SkySeat(age,finale)-Vector3.up*SkyHeight;
            var travel=SkySeat(age+.05f,-1)-SkySeat(Mathf.Max(0,age-.05f),-1);
            var heading=Quaternion.FromToRotation(Vector3.right,new Vector3(travel.x,0,travel.z).normalized);
            heading=Quaternion.Slerp(heading,Quaternion.identity,Sweep(finale,1,5.86f));
            a.Sled.localPosition=seat+Vector3.down*.342f;
            a.Sled.localRotation=heading*Quaternion.Euler(2.4f*Mathf.Sin(age*1.97f),0,3.7f*Mathf.Cos(age*2.34f));
            a.Driver.localRotation=Quaternion.Euler(4*Mathf.Cos(age*3.41f),45+31*Mathf.Sin(age*2.53f),6*Mathf.Cos(age*2));
            FlyTeam(age,heading);
            DrawPresents(age,finale,seat);
            NorthernLights(age,finale);
        }

        void FlyTeam(float age,Quaternion heading)
        {
            var a=air;
            Vector3 anchor=a.Sled.localPosition+heading*new Vector3(.725f,.216f,.093f);
            for (int i=0;i<3;i++)
            {
                var deer=a.Deer[i];
                float beat=age*5.37f-i*1.19f;
                deer.localPosition=a.Sled.localPosition+heading*new Vector3(
                    1.51f+i*1.21f,.27f+i*.17f+.144f*Mathf.Sin(beat),.08f*Mathf.Cos(beat*.5f));
                deer.localRotation=heading*Quaternion.Euler(0,0,7+11*Mathf.Cos(beat));
                var rein=a.Rope[i];
                var delta=deer.localPosition+heading*new Vector3(-.25f,.022f,.122f)-anchor;
                rein.localPosition=anchor;
                rein.localScale=new Vector3(6,6,delta.magnitude);
                rein.localRotation=Quaternion.LookRotation(delta);
                anchor=deer.localPosition+heading*new Vector3(.187f,.04f,.137f);
            }
        }

        void DrawPresents(float age,float finale,Vector3 seat)
        {
            var a=air;
            float fly=age-a.Released;
            int target=Passing(age);
            if (a.Dropped>=0 && fly>=Fall)
            {
                PostSound(a.Chord,a.Hit ? "places-catch" : "wood-06",.52f,a.Hit ? 1.27f : .79f);
                a.Result=a.Hit ? a.Dropped : -1;
                a.Changed=a.Released+Fall;
                a.Dropped=-1;
            }
            for (int i=0;i<3;i++)
            {
                bool done=(Delivered&(1<<i))!=0 && i!=a.Dropped;
                bool ready=i==target && (!done || Delivered==7) && finale<0;
                SetPiece(a.Rings[i],ready);
                SetPiece(a.Complete[i],done && !ready);
                float pulse=1.09f+.09f*Mathf.Sin(age*7.9f);
                a.Rings[i].localScale=Vector3.one*pulse;
                a.Rings[i].localRotation=Quaternion.Euler(0,age*92,0);
                a.Signs[i].localScale=Vector3.one*(ready ? 1.11f*pulse : 1);
                var gift=a.Presents[i];
                bool falling=a.Dropped==i;
                SetPiece(gift,falling || (a.Dropped<0 && a.Selected==i && finale<0));
                if (!gift.gameObject.activeSelf) continue;
                if (falling)
                {
                    float u=Mathf.Clamp01(fly/Fall);
                    var point=Vector3.Lerp(a.Release,a.Landing,u);
                    point.y=Mathf.Lerp(a.Release.y,a.Landing.y-.35f,u*u);
                    gift.localPosition=point;
                    gift.localRotation=Quaternion.Euler(0,u*320,14*Mathf.Sin(u*Mathf.PI));
                    gift.localScale=Vector3.one*(1.18f-.49f*u);
                }
                else
                {
                    gift.localPosition=seat+new Vector3(-.44f,.21f+.086f*Mathf.Sin(age*4),.524f);
                    gift.localRotation=Quaternion.Euler(-24,-19,0);
                    gift.localScale=Vector3.one*1.25f;
                }
            }
        }

        void NorthernLights(float age,float t)
        {
            var a=air;
            bool found=t>=1.4f;
            SetPiece(a.Stag,found);
            float rise=Sweep(t,1.4f,4.4f);
            if (found)
            {
                a.Stag.localPosition=new Vector3(-1.3f,-3.39f,-15.18f);
                a.Stag.localScale=Vector3.one*(1.39f*rise);
                a.Stag.localRotation=Quaternion.Euler(0,24+4*Mathf.Sin(t*1.1f),0);
                a.Head.localRotation=Quaternion.Euler(8+9*Mathf.Cos(t*1.5f),-22+16*Mathf.Sin(t*.84f),4*Mathf.Sin(2*t));
            }
            float burst=age-a.Changed;
            for (int i=0;i<a.Sparks.Length;i++)
            {
                Transform star=a.Sparks[i];
                float phase=age*1.49f+i*2.39996f;
                if (found)
                {
                    float h=Mathf.Repeat(t*.34f+i*.613f,1);
                    star.localPosition=new Vector3(-1.3f+(6+2*h)*Mathf.Cos(phase*.41f),
                        -2+14*h,-14+5.4f*Mathf.Sin(phase*.41f));
                    star.localScale=Vector3.one*(2.92f*Mathf.Sin(h*Mathf.PI)*rise);
                }
                else if (a.Result>=0 && burst>=0 && burst<1.29f)
                {
                    float radial=(i%7+3)*.19f*burst;
                    star.localPosition=a.Targets[a.Result]+new Vector3(radial*Mathf.Cos(phase),
                        .17f+burst*(3.8f+i%4*.41f)-2.76f*burst*burst,radial*Mathf.Sin(phase));
                    star.localScale=Vector3.one*(1.38f-.99f*burst);
                }
                else
                {
                    float u=Mathf.Repeat(age*.69f+i*.423f,1);
                    star.localPosition=a.Sled.localPosition+a.Sled.localRotation*
                        new Vector3(-.72f-2.66f*u,-.45f+.363f*Mathf.Sin(phase),.554f*Mathf.Cos(phase));
                    star.localScale=Vector3.one*(1.29f*(1-u));
                }
            }
        }
    }
}
