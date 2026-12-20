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
        // Room for simultaneous roof, train, midnight, telescope and clocked flights.
        readonly List<Vector3> points = new List<Vector3>(4096);
        readonly List<Vector2> coords = new List<Vector2>(4096);
        readonly List<Color32> colours = new List<Color32>(4096);
        readonly List<int> indices = new List<int>(12288);
        static readonly Color Ice = Hex(0x91eaff), Mint = Hex(0x6df6da), Honey = Hex(0xffc570),
            Copper = Hex(0xff722b), Pearl = Hex(0xfff4dc), Frost = Hex(0xe6f0ff),
            Azure = Hex(0x4b88ff), Lilac = Hex(0xb8a4ff), Ember = Hex(0xe63629);
        static readonly float Horizon = Mathf.Sin(Floor);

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

        // Project the full width onto the flight shell. Fade low fragments into
        // the painted ridge, especially at the end of the south spyglass flight.
        void Vertex(Vector3 offset, Color tint, float alpha, float u, float v)
        {
            var dir = offset.normalized;
            tint.a = Mathf.Clamp01(alpha) * Mathf.Clamp01((dir.y - Horizon) * 22);
            points.Add(dir * (Shell - 2));
            colours.Add(tint);
            coords.Add(new Vector2(u,v));
        }
        void Pair(Vector3 at, Vector3 side, Color tint, float alpha, float u)
        {
            Vertex(at - side,tint,alpha,u,0);
            Vertex(at + side,tint,alpha,u,1);
        }
        void Join()
        {
            int i = points.Count - 4;
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i+2); indices.Add(i+1); indices.Add(i+3);
        }
        void Spark(Vector3 at, Vector3 across, Color tint, float radius, float alpha, float stretch = 1)
        {
            if (alpha < .003f) return;
            Vector3 along = Vector3.Cross(across,at.normalized) * (radius * stretch);
            Pair(at - along, across * radius, tint, alpha, 0);
            Pair(at + along, across * radius, tint, alpha, 1);
            Join();
        }

        // Sample head first. Reverse the width so ribbons face inwards just
        // like the spark quads. The texture's central column softens the edges.
        void Ribbon(int k, Vector3 at, Vector3 across, float width, Color tint, float alpha)
        {
            Pair(at,across * -width,tint,alpha,.5f);
            if (k > 0) Join();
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

        // Dust follows a broad curve, while the charged gas trails further
        // behind in blue filaments. Wind travels down the tail from the head.
        static float CometDrift(float t, float back, bool dust, float stream)
        {
            float u = back / (dust ? .41f : .54f);
            float wind = Mathf.Sin(15 * back - 18 * t + stream);
            if (dust) return u * (16 * u + 4 + 7 * stream + 1.6f * wind);
            return u * (-6 * u + 2.5f * wind + stream * (3 + 2 * Mathf.Cos(37 * back - 29 * t)));
        }
        void Plume(Arc path, float t, bool dust, float stream, float length, float width, float spread,
            Color near, Color far, float alpha)
        {
            const int steps = 28;
            for (int k = 0; k <= steps; k++)
            {
                float f = k / (float)steps, back = length * f;
                var at = path.At(t - back) + path.Across * CometDrift(t,back,dust,stream);
                float ripple = 1 + .15f * f * Mathf.Sin(back * 55 - t * 31 + stream * 7);
                Ribbon(k,at,path.Across,(width + spread*f) * ripple,Color.Lerp(near,far,f),
                    alpha * (1-f*f) * (1-.68f*f) / ripple);
            }
        }
        void Comet(Arc path, float t)
        {
            if (t <= 0 || t >= 1) return;
            float a = Fade(t,.16f,.24f);
            Plume(path,t,true,0,.42f,3.5f,15,Pearl,Honey,.42f*a);
            Plume(path,t,true,-.48f,.38f,1.8f,5,Pearl,Honey,.64f*a);
            Plume(path,t,true,.61f,.34f,1.1f,3,Pearl,Honey,.40f*a);
            Plume(path,t,false,0,.56f,4.1f,6,Mint,Azure,.56f*a);
            Plume(path,t,false,-.94f,.51f,.76f,1.4f,Ice,Lilac,.55f*a);
            Plume(path,t,false,.84f,.45f,.64f,.96f,Mint,Ice,.70f*a);
            Plume(path,t,false,0,.54f,1.35f,.66f,Ice,Azure,.91f*a);
            Plume(path,t,false,.16f,.43f,.61f,-.26f,Frost,Ice,.97f*a);

            for (int i = 0; i < 56; i++)
            {
                bool dust = i%3 != 0;
                float seed = Mathf.Repeat(i * .618034f,1);
                float age = Mathf.Repeat(t * (2.5f + i%5 * .23f) + seed,1);
                float back = age * (dust ? .36f : .49f);
                float drift = CometDrift(t,back,dust,Mathf.Sin(i*17)*1.4f) + Mathf.Sin(i*3.3f)*2*age;
                var grain = path.At(t-back) + path.Across * drift;
                float glint = .74f + .26f*Mathf.Sin(age*16+i);
                Spark(grain,path.Across,dust ? Pearl : Ice,.39f+.45f*seed,a*Fade(age,.09f,.76f)*glint,dust ? 1.4f : 2.8f);
            }
            var head = path.At(t);
            float pulse = .94f + .06f*Mathf.Sin(t*32);
            Spark(head,path.Across,Mint,14*pulse,a*.41f);
            Spark(head,path.Across,Mint,6.2f,a*.90f,1.32f);
            Spark(head,path.Across,Ice,3.8f,a,1.13f);
            Spark(head,path.Across,Color.white,2.34f*pulse,a);
            Spark(head,path.Across,Frost,.38f,a*.78f,21);
            Spark(head,Vector3.Cross(head.normalized,path.Across),Frost,.33f,a*.68f,15);
        }

        // Each sample carries the colour and heat it had as the head passed.
        // After the split the hot knot stays on the original track as it cools.
        static float Flare(float t) =>
            Mathf.SmoothStep(1,0,Mathf.Abs(t-.44f)/.068f) + .62f*Mathf.SmoothStep(1,0,Mathf.Abs(t-.585f)/.048f);
        void Wake(Arc path, float t, bool large, Color tint, float width, float length, float alpha)
        {
            int steps = large ? 24 : 12;
            length = Mathf.Min(t,length);
            for (int k = 0; k <= steps; k++)
            {
                float f = k / (float)steps, back = length*f, born = t-back;
                float glow = large ? Flare(born) : .12f*Mathf.Sin(born*18);
                float drift = large ? f*f*(1.6f*Mathf.Sin(21*born+5*t)+.6f*Mathf.Cos(51*born)) : 0;
                var at = path.At(born) + path.Across*drift;
                float heat = Fade(born,.12f,large ? .38f : .23f);
                var shade = Color.Lerp(tint,large ? Ember : Azure,f);
                // Fade the leading edge under the nucleus to keep the train
                // from ending in a straight cut as the last embers cool.
                float radius = width * (1+.66f*glow) * (1-.68f*f);
                Ribbon(k,at,path.Across,radius,shade,
                    k == 0 ? 0 : alpha * heat * (1+.50f*glow) * (1-f*f) * (1-.74f*f));
            }
        }
        // Pieces start exactly on the parent track, shed speed, then burn out.
        // Sample each piece's own trajectory for its train so no trail reaches
        // ahead of a slowing fragment or grows from before the moment of release.
        void Fragments(Arc path, float t)
        {
            for (int i = 0; i < 22; i++)
            {
                float mass = Mathf.Repeat(.37f+i*.618034f,1);
                float birth = (i%3 == 0 ? .55f : .39f) + .068f*Mathf.Repeat(i*.382f,1);
                float life = Mathf.Min(1-birth,.22f+.38f*mass);
                float age = (t-birth)/life;
                if (age <= 0 || age >= 1) continue;
                float drift = (i%2 == 0 ? 1 : -1) * (4+20*Mathf.Repeat(i*.719f,1)) * life;
                float loss = .45f-.39f*mass;
                float heat = Fade(age,.075f,.44f);
                float train = Mathf.Min(age,.22f+.17f*mass);
                Vector3 head = default;
                int steps = 4 + (int)(mass * 5);
                for (int k = 0; k <= steps; k++)
                {
                    float f = k / (float)steps, past = age - f*train;
                    var at = path.At(birth + life*past*(1-loss*past)) + path.Across * (drift*past);
                    if (k == 0) head = at;
                    Ribbon(k,at,path.Across,(.38f+.88f*mass)*(1-.78f*f),Color.Lerp(Honey,Ember,.47f*age+.9f*f),
                        heat * (1-f*f));
                }
                Spark(head,path.Across,Copper,1.35f+2.3f*mass,.72f*heat);
                Spark(head,path.Across,Color.Lerp(Pearl,Honey,age),.72f+mass,heat,1.24f);
            }
        }
        void Meteor(Arc path, float t, bool large)
        {
            if (t <= 0 || t >= 1) return;
            var head = path.At(t);
            float a = Fade(t,.13f,large ? .34f : .23f);
            if (!large)
            {
                Wake(path,t,false,Ice,1.9f,.42f,a*.62f);
                Wake(path,t,false,Frost,.62f,.35f,a);
                float glint = Mathf.SmoothStep(1,0,Mathf.Abs(t-.62f)/.14f);
                Spark(head,path.Across,Ice,3.4f+glint,a*.8f);
                Spark(head,path.Across,Color.white,1.27f,a,1.7f);
                return;
            }

            float flash = Flare(t);
            float after = Mathf.SmoothStep(1,0,(t-.8f)/.20f);
            Wake(path,t,true,Copper,6.3f,.51f,.54f*after);
            Wake(path,t,true,Honey,2.45f,.40f,.97f*after);
            Wake(path,t,true,Pearl,1.04f,.23f,a);
            if (t > .39f) Fragments(path,t);
            float size = 1 + .54f*flash - .47f*Mathf.SmoothStep(0,1,(t-.59f)/.30f);
            Spark(head,path.Across,Copper,12*size,a*.60f);
            Spark(head,path.Across,Honey,6.4f*size,a);
            Spark(head,path.Across,Pearl,3.4f*size,a,1.48f);
            Spark(head,path.Across,Color.white,1.7f*size,a);
            Spark(head,Vector3.Cross(head.normalized,path.Across),Pearl,.65f,flash*.82f,20);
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
