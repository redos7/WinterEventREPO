using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class NightSky
    {
        VenueModel hall;
        MidnightPost post;
        internal void Bind(VenueModel venue, MidnightPost letters) { hall = venue; post = letters; }

        // All flights share one mesh. Sample the history analytically so the tail
        // is already full on joining a room and its length never depends on FPS.
        Mesh fallMesh;
        MeshRenderer fallRenderer;
        readonly List<Vector3> points = new List<Vector3>(2048);
        readonly List<Vector2> coords = new List<Vector2>(2048);
        readonly List<Color32> colours = new List<Color32>(2048);
        readonly List<int> indices = new List<int>(3072);
        static readonly Color Ice = Hex(0x9feaff), Mint = Hex(0x85e6db), Honey = Hex(0xffc570),
            Copper = Hex(0xf37425), Pearl = Hex(0xfff4dc), Frost = Hex(0xe6f0ff);

        void Falling(Transform field, Shader shader)
        {
            var glow = new Texture2D(64,64,TextureFormat.RGBA32,false)
                { name = "Starfall glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            owned.Add(glow);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float r2 = new Vector2(x - 31.5f, y - 31.5f).sqrMagnitude / 992.25f;
                glow.SetPixel(x, y, new Color(1,1,1,Mathf.Exp(-5 * r2) * Mathf.Clamp01(1 - r2)));
            }
            glow.Apply(false,true);
            var paint = new Material(shader) { name = "Starfall", mainTexture = glow, renderQueue = 1006 };
            owned.Add(paint);
            fallMesh = new Mesh { name = "Northern starfall" }; owned.Add(fallMesh); fallMesh.MarkDynamic();
            fallRenderer = Layer(field,"Night sky falling star",fallMesh,paint);
            fallRenderer.enabled = false;
        }

        void Pair(Vector3 at, Vector3 side, Color tint, float alpha, float u)
        {
            tint.a = Mathf.Clamp01(alpha);
            points.Add(at - side); points.Add(at + side);
            colours.Add(tint); colours.Add(tint);
            coords.Add(new Vector2(u,0)); coords.Add(new Vector2(u,1));
        }
        void Join()
        {
            int i = points.Count - 4;
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i+2); indices.Add(i+1); indices.Add(i+3);
        }
        void Spark(Vector3 at, Vector3 across, Color tint, float radius, float alpha, float stretch = 1)
        {
            Vector3 along = Vector3.Cross(across,at.normalized) * (radius * stretch);
            Pair(at - along, across * radius, tint, alpha, 0);
            Pair(at + along, across * radius, tint, alpha, 1);
            Join();
        }

        static Vector3 Direction(float bearing, float elevation)
        {
            float a = bearing * Mathf.Deg2Rad, h = elevation * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a)*Mathf.Cos(h),Mathf.Sin(h),Mathf.Cos(a)*Mathf.Cos(h));
        }
        readonly struct Arc
        {
            readonly Vector3 start, tangent;
            readonly float angle;
            internal readonly Vector3 Across;
            internal Arc(float az, float high, float end, float low)
            {
                start = Direction(az,high);
                var finish = Direction(end,low);
                Across = Vector3.Cross(start,finish).normalized;
                tangent = Vector3.Cross(Across,start);
                angle = Vector3.Angle(start,finish) * Mathf.Deg2Rad;
            }
            internal Vector3 At(float t) => (start * Mathf.Cos(angle*t) + tangent * Mathf.Sin(angle*t)) * (Shell-2);
        }
        static float Fade(float t, float rise, float fall) =>
            Mathf.SmoothStep(0,1,t/rise) * Mathf.SmoothStep(0,1,(1-t)/fall);

        // The middle column of the glow texture gives a soft edge across each
        // ribbon. The wide dust fan curves away from the narrow blue ion tail.
        void Tail(Arc path, float t, float length, float width, float spread, float bend, Color colour, float alpha, int steps)
        {
            for (int k = 0; k <= steps; k++)
            {
                float back = k / (float)steps, f = back * back;
                var at = path.At(t - length * back) + path.Across * (bend * f);
                Pair(at,path.Across * (width + spread * back),colour,alpha * (1-back) * (1-f),.5f);
                if (k > 0) Join();
            }
        }
        void Comet(Arc path, float t)
        {
            if (t <= 0 || t >= 1) return;
            float a = Fade(t,.16f,.24f);
            Tail(path,t,.36f,2.8f,10,14,Mint,.54f*a,20);
            Tail(path,t,.32f,1.5f,4,13,Pearl,.61f*a,20);
            Tail(path,t,.46f,1.9f,2,-3,Ice,.85f*a,24);
            Tail(path,t,.38f,.68f,.6f,-2,Frost,.94f*a,20);
            for (int i = 0; i < 36; i++)
            {
                float age = Mathf.Repeat(t * (3 + i%4 * .17f) + i * .618f,1);
                var dust = path.At(t - age * .29f) + path.Across * (age * (age * 8 + 4 * Mathf.Sin(i*17)));
                Spark(dust,path.Across,i%3 == 0 ? Honey : Frost,.63f,a * Fade(age,.08f,.8f),1.7f);
            }
            var head = path.At(t);
            Spark(head,path.Across,Mint,9,a*.44f);
            Spark(head,path.Across,Ice,4.4f,a);
            Spark(head,path.Across,Frost,2.1f,a);
            Spark(head,path.Across,Frost,.36f,a*.74f,15);
            Spark(head,Vector3.Cross(head.normalized,path.Across),Frost,.28f,a*.68f,13);
        }
        void Meteor(Arc path, float t, bool large)
        {
            if (t <= 0 || t >= 1) return;
            float a = Fade(t,.13f,large ? .34f : .23f);
            float width = large ? 1.63f : .64f;
            float length = Mathf.Min(t,large ? .38f : .32f);
            Tail(path,t,length,width*2.4f,-width,0,large ? Copper : Ice,.62f*a,12);
            Tail(path,t,length,width,-width*.85f,0,large ? Honey : Frost,a,12);
            var head = path.At(t);
            if (large)
            {
                // A flare at breakup, then smaller pieces peel off, slow and cool.
                float split = (t - .40f) / .60f;
                if (split > 0)
                {
                    Spark(head,path.Across,Honey,14,Fade(split,.08f,.92f)*.74f);
                    for (int i = 0; i < 13; i++)
                    {
                        float mass = Mathf.Repeat(.37f+i*.618f,1);
                        float lag = .035f + .23f*(1-mass);
                        float drift = Mathf.Sin(i*7.71f) * (6+i*1.1f);
                        float back = Mathf.Min(.052f+.084f*mass,split*.4f);
                        float heat = Fade(split,.06f,.58f-.29f*mass);
                        Spark(path.At(t-lag*split*split)+path.Across*(drift*split),path.Across,Honey,.8f+mass,heat);
                        for (int k = 0; k <= 4; k++)
                        {
                            float f = k*.25f, age = Mathf.Max(0,split - back*f/.60f);
                            var pt = path.At(t - back*f - lag*age*age) + path.Across * (drift*age);
                            Pair(pt,path.Across * ((.42f+.62f*mass)*(1-.85f*f)),Color.Lerp(Pearl,Copper,age+f),
                                (1-f)*heat,.5f);
                            if (k > 0) Join();
                        }
                    }
                }
            }
            Spark(head,path.Across,large ? Honey : Ice,width*4,a*.78f);
            Spark(head,path.Across,large ? Pearl : Frost,width*1.62f,a);
        }

        // The telescope faces north. Keep the head below the brass orrery and
        // above the chart, with the last breakup over the garden before unlock.
        void Shower(float age)
        {
            Comet(new Arc(-43,43,39,36),age/7.9f);
            for (int i = 0; i < 9; i++)
            {
                float t = (age - .85f - i*.63f - .19f*Mathf.Sin(i*5)) / (.86f + .16f*(i%3));
                if (t <= 0 || t >= 1) continue;
                float az = -46 + (i * 31 % 67);
                Meteor(new Arc(az,56+i%4*3,az+14+i%3*5,32+i%5*3),t,false);
            }
            Meteor(new Arc(-32,63,12,35),(age-5.72f)/2.38f,true);
        }

        // Quest midnight and the express have independent slots. Neither can
        // erase a telescope shower or a naturally occurring flight.
        // Smooth small clock corrections between network snapshots. Snap after
        // a long stall or a room change, and keep signed timestamp wrap intact.
        int lastClock;
        float correction;
        int FlightClock()
        {
            int clock = WinterNight.Clock;
            float step = Time.unscaledDeltaTime * 1000;
            float error = correction + step - unchecked(clock-lastClock);
            lastClock = clock;
            correction = Mathf.Abs(error) > 120 ? 0 : Mathf.MoveTowards(error,0,step*.12f);
            return unchecked(clock+Mathf.RoundToInt(correction));
        }

        // A local glimpse down the south roof spyglass, independent of the shared
        // northern telescope and its event clock.
        float roof = -10;
        internal static void RoofMeteor()
        {
            if (!instance) return;
            instance.roof = Time.unscaledTime;
            Fallen++;
        }

        float express = -10, midnight = -10;
        uint? lastFlight;
        internal static void Fall(bool bolide = false)
        {
            if (!instance) return;
            if (bolide) instance.midnight = Time.unscaledTime;
            else instance.express = Time.unscaledTime;
            Fallen++;
        }
        void DrawSky(int clock, float shower)
        {
            points.Clear(); colours.Clear(); coords.Clear(); indices.Clear();
            if (shower < MidnightPost.ShowerDuration) Shower(shower);
            float now = Time.unscaledTime;
            if (now - roof < 2.7f) Meteor(new Arc(181,37,222,16),(now-roof)/2.7f,true);
            if (now - express < 1.2f) Meteor(new Arc(154,62,184,35),(now-express)/1.2f,false);
            if (now - midnight < 2.6f) Meteor(new Arc(28,68,-24,32),(now-midnight)/2.6f,true);

            var flight = new WinterNight(clock,1,WinterNight.Short);
            float kind = flight.Sample(1);
            bool comet = kind < .20f, large = kind < .49f;
            float t = flight.Age / (comet ? 11 : large ? 2.8f : 1.35f);
            if (t >= 0 && t < 1)
            {
                if (lastFlight != flight.Seed) { lastFlight = flight.Seed; Fallen++; }
                float az = flight.Sample(2)*360, sign = flight.Sample(3) < .5f ? 1 : -1;
                float high = 48 + flight.Sample(4)*18, low = 25 + flight.Sample(5)*12;
                if (comet) Comet(new Arc(az,high-10,az+sign*82,low+7),t);
                else Meteor(new Arc(az,high,az+sign*(large ? 51 : 28),low),t,large);
            }
            fallRenderer.enabled = points.Count != 0;
            if (!fallRenderer.enabled) return;
            fallMesh.Clear();
            fallMesh.SetVertices(points); fallMesh.SetColors(colours); fallMesh.SetUVs(0,coords);
            fallMesh.SetTriangles(indices,0,false);
            fallMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 320);
        }
    }
}
