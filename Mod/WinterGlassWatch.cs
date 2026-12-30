using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed partial class Town
        {
            // The town goes on while a guest rewinds. Only a server-confirmed mark can be recalled,
            // and the owner motor's warp number resets prediction at the saved footprints.
            const int WatchRow = 6;
            const int DialBeads = 149, ChainBeads = 74, GuestBeads = 31;
            static int[] Watches => NativeCabaretClient.Client?.CurrentRoom?.CustomProperties["StarlightCabaret.glass.time"] as int[];
            int marked, returned, ticked;
            float watchReady, teachUntil, watchSent, expiredUntil, shownAge, backAge;
            Vector3 remembered;
            ParticleSystem dials;
            AudioSource watchChime;
            readonly ParticleSystem.Particle[] beads = new ParticleSystem.Particle[512];

            void ResetWatch()
            {
                marked = returned = ticked = 0;
                watchSent = expiredUntil = -100;
                shownAge = backAge = 0;
                watchReady = Time.unscaledTime + 1;
                teachUntil = watchReady + 10;
                if (watchChime) watchChime.Stop();
                if (dials) dials.gameObject.SetActive(false);
            }

            bool WatchRunning => marked != 0 && returned == 0;

            void UseWatch(bool pressed, KeyCode use, Transform eye, out string hint)
            {
                hint = "";
                if (!NativeCabaretClient.Implements("glass_watch") || !PlayerController.instance ||
                    StageRoles.Flying || PartyGame.Playing ||
                    (bool?)NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["tumbling"] == true) return;
                float now = Time.unscaledTime;
                if (returned != 0) { hint = L.T("Часы вернули вас на место"); return; }
                if (now < expiredUntil) { hint = L.T("Время вышло • Часы остановились"); return; }
                // State deltas and motion can arrive a few frames apart. Until the mark changes,
                // a second tap must never turn an in-flight save into an immediate return.
                if (now - watchSent < 1.35f)
                {
                    if (marked != 0 && NativeCabaretClient.LastErrorAt >= watchSent && NativeCabaretClient.LastError == "glass_time_taken")
                    {
                        hint = L.T("Место занято • Попробуйте ещё раз");
                        if (!pressed || now < watchReady) return;
                    }
                    else
                    {
                        hint = marked == 0 ? L.T("Заводим часы…") : L.T("Переводим стрелки назад…");
                        return;
                    }
                }
                if (marked == 0)
                {
                    if (now < watchReady) return;
                    if (eye.forward.y > -.54f)
                    {
                        if (now < teachUntil) hint = L.T("Карманные часы • Посмотрите под ноги, чтобы запомнить место");
                        return;
                    }
                    if (!NativeCabaretClient.Grounded || PlayerController.instance.Crouching)
                    {
                        hint = L.T("Встаньте в полный рост, чтобы завести часы");
                        return;
                    }
                    hint = use + L.T("   Запомнить место • На возврат есть 30 с");
                }
                else
                {
                    if (shownAge < .85f) { hint = L.T("Часы заведены • Место сохранено на 30 с"); return; }
                    if (shownAge >= 30) return;
                    int left = Mathf.CeilToInt(30 - shownAge);
                    int metres = Mathf.RoundToInt((PlayerController.instance.rb.position - remembered).magnitude);
                    hint = use + (metres < 2 ? L.F("   Вернуться по часам • Осталось {0} с", left)
                        : L.F("   Вернуться по часам • {0} м • Осталось {1} с", metres, left));
                }
                if (!pressed || now < watchReady) return;
                watchSent = now;
                watchReady = now + .85f;
                NativeCabaretClient.SendGlass("time", marked);
            }

            void WatchNote(AudioClip clip, float pitch, float volume)
            {
                if (!clip) return;
                if (!watchChime)
                {
                    watchChime = new GameObject("Pocket watch").AddMapSound();
                    watchChime.transform.SetParent(root, false);
                    watchChime.spatialBlend = 0;
                }
                watchChime.pitch = pitch;
                watchChime.PlayOneShot(clip, volume);
            }

            void WatchHands()
            {
                if (!NativeCabaretClient.Implements("glass_watch")) return;
                var rows = Watches;
                int mine = CabaretNetwork.Actor, start = 0, back = 0, n = 0;
                var eye = Camera.main;
                if (rows != null)
                {
                    // A full room still costs a single small cloud. Reserve the fine dial for the wearer.
                    for (int i = 0; i + WatchRow <= rows.Length; i += WatchRow)
                    {
                        bool own = rows[i] == mine;
                        int stamp = rows[i + 1], rewind = rows[i + 5];
                        float age = AgeOf(stamp), since = AgeOf(rewind);
                        if (own)
                        {
                            // A late pose can nudge the estimated clock backwards. Don't play a tick twice.
                            if (stamp == marked) age = Mathf.Max(shownAge, age);
                            if (rewind == returned) since = Mathf.Max(backAge, since);
                        }
                        if (rewind == 0 ? age >= 30 : since >= 1.25f) continue;
                        var centre = CabaretPlugin.Origin + GlassAt +
                            new Vector3(rows[i + 2], rows[i + 3], rows[i + 4]) * .01f - Vector3.up * .76f;
                        if (own)
                        {
                            start = stamp; back = rewind;
                            remembered = centre; shownAge = age; backAge = since;
                            if (eye && rewind == 0) n = Chain(centre, eye.transform.position, age, n);
                        }
                        else if (!eye || n + DialBeads + ChainBeads + GuestBeads > beads.Length ||
                                 (eye.transform.position - centre).sqrMagnitude > 100) continue;
                        n = Dial(centre, own, age, since, n);
                    }
                }
                if (marked != start || returned != back)
                {
                    watchSent = -100;
                    if (start != 0)
                    {
                        teachUntil = expiredUntil = 0;
                        ticked = Mathf.CeilToInt(30 - shownAge);
                        if (back != 0 && backAge < .65f) WatchNote(strike.clip, 1.38f, .36f);
                        else if (back == 0 && shownAge < 1) WatchNote(works.clip, 1.7f, .6f);
                    }
                    else if (WatchRunning && AgeOf(marked) >= 29.6f && !Riding)
                    {
                        expiredUntil = Time.unscaledTime + 1.25f;
                        WatchNote(works.clip, .83f, .35f);
                    }
                }
                marked = start;
                returned = back;
                if (WatchRunning)
                {
                    int left = Mathf.CeilToInt(30 - shownAge);
                    if (left < ticked && left <= 3) WatchNote(works.clip, 1.9f - left * .17f, .28f);
                    ticked = left;
                }
                if (n == 0)
                {
                    if (dials && dials.gameObject.activeSelf) dials.gameObject.SetActive(false);
                    return;
                }
                if (!dials) dials = Cloud("Seconds in the snow", beads.Length, 3042);
                if (!dials.gameObject.activeSelf) { dials.gameObject.SetActive(true); Rouse(dials); }
                dials.SetParticles(beads, n);
            }

            // A little pendant appears above one's own mark when the clock on the ground is too
            // foreshortened to read. Its minute hand and the full-size one keep the same time.
            int Chain(Vector3 floor, Vector3 eye, float age, int n)
            {
                var to = eye - floor;
                float fade = Mathf.SmoothStep(0, 1, (new Vector2(to.x, to.z).magnitude - 1.6f) / 1.8f)
                    * Mathf.Clamp01((30 - age) * 2);
                if (fade <= 0) return n;
                var right = Vector3.Cross(to, Vector3.up).normalized;
                var up = Vector3.Cross(right, to.normalized);
                var top = floor + Vector3.up * (1.5f + .07f * Mathf.Sin(2.5f * age));
                var gold = new Color(1, .70f, .28f, fade);
                var ice = new Color(.85f, .98f, 1, fade);
                void Dot(Vector3 p, Color c, float size)
                {
                    beads[n].position = p;
                    beads[n].startSize = size;
                    beads[n].startColor = c;
                    beads[n].remainingLifetime = beads[n].startLifetime = 1;
                    n++;
                }
                for (int i = 0; i < 36; i++)
                {
                    float a = Mathf.PI * i / 18;
                    Dot(top + .285f * (right * Mathf.Sin(a) + up * Mathf.Cos(a)), gold, i % 3 == 0 ? .139f : .083f);
                }
                float angle = age * Mathf.PI / 15;
                var hand = right * Mathf.Sin(angle) + up * Mathf.Cos(angle);
                for (int i = 0; i < 8; i++)
                {
                    float a = Mathf.PI * i / 4;
                    Dot(top + up * .376f + .075f * (right * Mathf.Sin(a) + up * Mathf.Cos(a)), gold, .085f);
                    Dot(top + hand * (.031f * i), ice, .074f);
                }
                for (int i = 0; i < 22; i++)
                {
                    float f = Mathf.Repeat(i / 22f + age * .45f, 1);
                    Dot(Vector3.Lerp(floor, top - up * .32f, f) + right * (.115f * Mathf.Sin(f * 8 + age * 3)),
                        i % 4 == 0 ? ice : gold, i % 4 == 0 ? .1f : .053f);
                }
                return n;
            }

            // Thirty seconds around the rim wink out in pairs. The seconds hand doubles back on recall,
            // lifting the snow into two helices that fall inward round the guest.
            int Dial(Vector3 centre, bool own, float age, float since, int n)
            {
                const float turn = Mathf.PI * 2;
                bool rewinding = since < 1.25f;
                float back = rewinding ? since / 1.25f : 0;
                float fade = rewinding ? 1 - back * back : Mathf.Clamp01((30 - age) * 2);
                float radius = (own ? .66f : .46f) * (.55f + .45f * Mathf.SmoothStep(0, 1, age * 2)) * (1 + back);
                float second = age / 30 - 2 * back * back;
                var rim = own ? new Color(1, .73f, .31f) : new Color(.43f, .81f, 1);
                var ice = new Color(.86f, .98f, 1);
                Vector3 Radial(float t) => new(Mathf.Sin(t * turn), 0, Mathf.Cos(t * turn));
                void Spark(Vector3 p, Color color, float size, float alpha)
                {
                    color.a = alpha * fade;
                    beads[n].position = centre + p;
                    beads[n].startSize = size;
                    beads[n].startColor = color;
                    beads[n].remainingLifetime = beads[n].startLifetime = 1;
                    n++;
                }
                int ticks = own ? 60 : 12;
                for (int j = 0; j < ticks; j++)
                {
                    float f = (float)j / ticks;
                    var axis = Radial(f);
                    bool hour = j % (ticks / 12) == 0;
                    Spark(axis * radius, hour ? rim : ice, hour ? .129f : .066f, hour || f >= second ? .94f : .14f);
                    if (hour && own) Spark(axis * (radius - .086f), rim, .083f, .85f);
                }
                Spark(default, rim, .145f, 1);
                for (int k = 1; k <= (own ? 11 : 6); k++)
                {
                    float f = k / (own ? 12f : 7f);
                    Spark(Radial(second) * radius * f, ice, .087f, 1);
                    if (own) Spark(Radial(second * 5 + .3f) * radius * f * .58f, rim, .076f, .95f);
                }
                int flakes = own ? 54 : 12;
                for (int j = 0; j < flakes; j++)
                {
                    float u = Mathf.Repeat(j * .381966f + age * .48f, 1);
                    var radial = Radial(j * .5f + u * .62f + age * .18f - back * 1.5f);
                    float height = rewinding ? 2.1f * u : (.29f + .3f * Mathf.Max(0, 1 - age)) * u;
                    Spark(radial * radius * (1 + u * .21f - back * .7f) + Vector3.up * height,
                        j % 2 == 0 ? rim : ice, rewinding ? .112f : .065f, Mathf.Sin(u * Mathf.PI) * .86f);
                }
                return n;
            }
        }
    }
}
