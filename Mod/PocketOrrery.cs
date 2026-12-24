using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        PocketOrrery orrery;
        Vector3 lipAt;
        /// Who is looked at in the small world, from close by (GuestNames.cs).
        internal static int MiniatureLook(Transform eye, out Vector3 head)
        {
            head = default;
            var o = instance && instance.inLibrary ? instance.orrery : null;
            return o != null && o.Reveal > .9f ? o.Guests.LookedAt(eye, out head) : 0;
        }

        // One instrument between the two versions of the same bridge.
        // Reuse the original mesh buffers, never their collision or scripts.
        sealed class PocketOrrery
        {
            static readonly Vector3 Pivot = Vector3.down*22.5f;
            static readonly Vector3 Anchor = new(5.65f,-41.187f,-15.28f);
            readonly Transform frame, model, books, vortex, meridian, equator;
            readonly Transform[] wheels = new Transform[3];
            readonly List<MeshRenderer> details = new();
            readonly Vector3 lip;
            internal float Reveal { get; private set; }
            internal readonly MiniatureGuests Guests;
            internal Vector3 Centre => frame.localPosition-lip;
            internal Vector3 Reader { get; private set; }

            internal PocketOrrery(Places room, Vector3 origin)
            {
                lip=origin;
                room.lipAt=origin;
                frame = new GameObject("World within a world").transform;
                frame.SetParent(room.doorFrame,false);
                model = new GameObject("Miniature descent").transform;
                model.SetParent(frame,false);

                var enamel = new Dictionary<Material,Material>();
                Transform Replica(string id, Vector3 at)
                {
                    var item=room.ArtPart(model,"Miniature "+id,id);
                    item.localPosition=at-Pivot;
                    var draw=item.GetComponent<MeshRenderer>();
                    var original=draw.sharedMaterial;
                    if (original.HasProperty("_EmissionColor"))
                    {
                        if (!enamel.TryGetValue(original,out var brighter))
                        {
                            brighter=new Material(original);
                            brighter.SetColor("_EmissionColor",new Color(1.86f,1.68f,1.5f));
                            room.owned.Add(brighter);
                            enamel.Add(original,brighter);
                        }
                        draw.sharedMaterial=brighter;
                    }
                    draw.forceRenderingOff=true;
                    room.below.Add(draw);
                    details.Add(draw);
                    return item;
                }

                Replica("flights",Vector3.zero);
                Replica("paradox",Vector3.zero);
                Replica("paradoxGate",Vector3.zero);
                Replica("flightsGate",Vector3.zero);
                Replica("inversion",Vector3.down*AbyssDepth);
                books=Replica("abyssOrbit",Vector3.zero);
                vortex=Replica("undertow",Vector3.zero);
                for (int i=0; i<wheels.Length; i++) wheels[i]=Replica("gear",ClockGate(i));
                Guests=new MiniatureGuests(room,model,Pivot);
                meridian=Replica("gear",Pivot);
                equator=Replica("gear",Pivot);
                meridian.SetParent(frame,false);
                equator.SetParent(frame,false);
            }

            internal Vector3 Landing(int i)
            {
                var corner = new Vector3(i%4<2 ? -4.5f : 4.5f,-6+1-i*3,i%4==0 || i%4==3 ? 4.5f : -4.5f);
                return Centre+model.localRotation*((corner-Pivot)*frame.localScale.x);
            }

            internal void Draw(Places room, Vector3 eye, float t)
            {
                var offset = eye-Anchor;
                float distance = offset.magnitude;
                float unfold = Mathf.SmoothStep(0,1,Mathf.InverseLerp(10.5f,4.1f,distance));
                Reveal=unfold;
                foreach (var item in details) item.forceRenderingOff = unfold<.005f;
                float flip = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-43.45f,-38.92f,eye.y));
                frame.localPosition=lip+Anchor+Vector3.up*((flip*2-1)*.39f+.085f*Mathf.Sin(1.8f*t));
                if (unfold<.005f)
                {
                    Reader=Centre;
                    Guests.Hide();
                    return;
                }
                // Side steps wind the model. An inverted viewer sees the
                // same staircase roll through half a turn with the viewer.
                float scale = .069f*unfold;
                frame.localScale=Vector3.one*scale;
                model.localRotation=Quaternion.Euler(8,0,180*flip)*
                    Quaternion.Euler(0,26*offset.x+7*t,0);
                Reader=Centre+model.localRotation*((eye-Pivot)*scale);
                books.localRotation=room.flyingBooks.localRotation;
                vortex.localRotation=room.undertow.localRotation;
                for (int i=0; i<wheels.Length; i++)
                    wheels[i].localRotation=room.tideWheels[i].localRotation;
                Guests.Draw();
                // Open the gimbals first so the islands grow inside the rim.
                float span = 12.9f + (1-unfold)*7;
                meridian.localScale=Vector3.one*span;
                equator.localScale=new Vector3(span-.84f,span-.84f,3);
                meridian.localRotation=Quaternion.Euler(0,12*Mathf.Sin(t*.6f),9*t);
                equator.localRotation=Quaternion.Euler(90+8*Mathf.Sin(t*.8f),t*14,-17*t);
            }
        }
    }
}
