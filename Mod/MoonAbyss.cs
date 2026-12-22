using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // These are ordinary world meshes. The open shaft, both branches
        // and the village share one origin with the walkable staircase.
        StarRays rays;
        GearTunnel tunnel;
        Transform clockDoor, clockRail;
        MeshRenderer tracery;
        readonly List<MeshRenderer> below = new();
        readonly Transform[] tideWheels = new Transform[5];
        Transform flyingBooks, undertow, windRose, fastTide, slowTide;

        System.Collections.IEnumerator BuildAbyss(List<MeshRenderer> room)
        {
            var lip = new Vector3(0, ArchiveFloor, WellZ);
            var landing = GlassLanding();
            float scale = 6 / -ArchiveFloor;
            landing.transform.localScale = Vector3.one * scale;
            landing.transform.localPosition = lip - Vector3.forward * (CompassZ * scale);
            room.Add(landing);
            var spiral = ArtPart(doorFrame, "The blue spiral", "blueSpiral");
            spiral.localPosition = lip;
            room.Add(spiral.GetComponent<MeshRenderer>());

            Transform Part(string id, Vector3 offset = default)
            {
                var piece = ArtPart(doorFrame, id, id);
                piece.localPosition = lip + offset;
                var renderer = piece.GetComponent<MeshRenderer>();
                renderer.forceRenderingOff = true;
                below.Add(renderer);
                return piece;
            }

            yield return null;
            Part("abyss");
            wellSky = new SkyField(this, Part("abyssSky"));
            // Seat the inner bezel against the 1.406 m stair opening,
            // flush with the underside of the sky and outside the treads.
            var bezel = Part("gear", new Vector3(0,-2.33f,0));
            bezel.localRotation = Quaternion.Euler(90,0,0);
            bezel.localScale = new Vector3(.69f,.69f,.26f);
            Part("flights");
            Part("paradox");
            clockDoor = Part("paradoxGate");
            clockRail = Part("flightsGate");
            tracery = Part("abyssGate").GetComponent<MeshRenderer>();
            Part("inversion", Vector3.down * AbyssDepth);
            flyingBooks = Part("abyssOrbit");
            undertow = Part("undertow");

            yield return null;
            // Visitors pass right through the first three rotating gears.
            // The other two turn on edge either side of the clock gallery.
            for (int i = 0; i < 3; i++)
                tideWheels[i] = Part("gear", ClockGate(i));
            for (int i = 3; i < 5; i++)
                tideWheels[i] = Part("gear", new Vector3(4.5f + (i == 3 ? -2.68f : 2.68f), -25.3f, 14.19f));

            rays = new StarRays(this, lip, tideWheels[0].GetComponent<MeshRenderer>().sharedMaterial);
            yield return null;
            passage = new ClockPassage(this, lip); yield return null;
            tunnel = new GearTunnel(this,lip); yield return null;
            hourBells = new HourBells(this,lip,tunnel);
            workshop = new HourWorkshop(this,lip,tunnel);
            orrery = new PocketOrrery(this, lip); yield return null;
            threads = new StarThreads(this); yield return null;
            var face = ClockFace;
            windRose = new GameObject("Compass escapement").transform;
            windRose.SetParent(doorFrame, false);
            windRose.localPosition = lip + face;
            var dial = Part("rose");
            dial.SetParent(windRose, false);
            dial.localPosition = Vector3.back * CompassZ;
            slowTide = Part("tideHand", face + Vector3.back * .103f);
            slowTide.localScale = new Vector3(1.55f, .63f, 1);
            fastTide = Part("tideHand", face + Vector3.back * .219f);
        }

        void DrawAbyss(Camera camera, float seconds, Vector3 eye)
        {
            foreach (var piece in below) piece.forceRenderingOff = false;
            flyingBooks.localRotation = Quaternion.Euler(0, 13 * seconds, 0);
            undertow.localRotation = Quaternion.Euler(0, -18 * seconds, 0);
            // Phase is a function of distance along the gallery. Walking in
            // winds time backwards, retracing the path unwinds it continuously.
            float lateral = Mathf.InverseLerp(5, 2.55f, Mathf.Abs(eye.x - 4.5f));
            float vertical = Mathf.InverseLerp(6, 3, Mathf.Abs(eye.y + 25.3f));
            float progress = Mathf.Clamp(eye.z - 5.7f, 0, 10.8f);
            float clock = seconds - 1.65f * progress * Mathf.SmoothStep(0, 1, lateral * vertical);
            passage.Draw(this, camera, eye, seconds, clock);
            bool enabled = LibraryGravity.TunnelEnabled;
            float open = enabled ? Mathf.SmoothStep(0,1,passage.Open) : 0;
            var lip = new Vector3(0,ArchiveFloor,WellZ);
            clockDoor.localPosition = lip + Vector3.up*(6*open);
            clockRail.localPosition = lip - Vector3.up*(1.22f*open);
            tracery.forceRenderingOff = enabled;
            windRose.localPosition = clockDoor.localPosition + ClockFace;
            slowTide.localPosition = windRose.localPosition - Vector3.forward*.103f;
            fastTide.localPosition = windRose.localPosition - Vector3.forward*.219f;
            hourBells.Tick(eye);
            tunnel.Draw(eye,seconds,enabled);
            workshop.Draw(eye);
            threads.Read(eye + lip);
            rays.Swim(seconds,eye,threads.Wheel);
            for (int i = 0; i < tideWheels.Length; i++)
            {
                float spin = (i % 2 == 0 ? 9 : -13) * clock + i * 5;
                tideWheels[i].localRotation = Quaternion.Euler(0, i < 3 ? 0 : 90, spin);
            }
            windRose.localRotation = Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, clock * 5, 0);
            slowTide.localRotation = Quaternion.Euler(0, 0, 70 - clock * 6);
            fastTide.localRotation = Quaternion.Euler(0, 0, 42 * clock);
            orrery.Draw(this, eye, seconds);
            wellSky.Draw(eye, seconds, clock, passage, rays, orrery);
        }
    }
}
