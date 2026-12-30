using System;
using System.Globalization;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed partial class Road
        {
            readonly int[] joined = new int[12], freeAt = new int[12];
            int source = -1, target = -1, partner = -1, pending = -1;
            int first = -1, second = -1, firstGuest, secondGuest;
            float stoodAt, sent, togetherAt;
            Color fromTint, toTint;
            bool spent, blocked;
            static int[] SpentGuests => NativeCabaretClient.Client?.CurrentRoom?.CustomProperties[Key + ".spent"] as int[];
            bool Joined(int a, int b) => (joined[a] & (1 << b)) != 0;
            bool ReadyToDraw => source >= 0 && (Stamp(StoodRow) & (1 << source)) != 0 &&
                Time.unscaledTime - stoodAt >= .40f;
            float DuetProgress => Mathf.SmoothStep(0, 1, (Time.unscaledTime - togetherAt) / 1.6f);
            bool WasDuet(int link) => first >= 0 && (link >> 16 & 15) == Math.Min(first, second)
                && (link >> 8 & 15) == Math.Max(first, second);

            void ClearGuide()
            {
                source = target = partner = pending = first = second = -1;
                blocked = spent = false;
            }

            internal bool Weave(bool press, KeyCode key, out string hint)
            {
                hint = "";
                if (Shut || !NativeCabaretClient.Grounded || !ready) return false;
                if (linesBefore == Lines && (Finale > 90 || Finale < 4) &&
                    (Local(PlayerController.instance.rb.position) - (Vector3)Plan.Pads[1]).sqrMagnitude < 100)
                {
                    hint = L.T("Семь линий • Посмотрите вверх");
                    return true;
                }
                // The use key and the hall can update in either order on a frame.
                // Never send the previous source after stepping off the inlay.
                if (source < 0 || Finale <= 90 || StandingStar(Local(PlayerController.instance.rb.position)) != source) return false;
                if (spent)
                    hint = L.F("Созвездие {0}/7 • Перейдите на другую звезду", linesBefore);
                else if (pending >= 0)
                    hint = L.T("Проводим линию…");
                else if (partner >= 0 && target < 0)
                    hint = L.T("Постойте на звёздах вместе");
                else if (blocked)
                    hint = L.T("Эта линия уже есть • Выберите другую звезду");
                else if (target < 0)
                    hint = L.T("Посмотрите на другую звезду на полу");
                else if (!ReadyToDraw)
                    hint = L.T("Дождитесь свечения звезды");
                else
                {
                    hint = key + (target == partner ? L.T("   Соединить сразу или подождать вдвоём") : L.T("   Соединить звёзды"));
                    if (press)
                    {
                        sent = Time.unscaledTime;
                        pending = target;
                        NativeCabaretClient.AskProperty(Key + ".weave", source * 12 + target);
                    }
                }
                return true;
            }

            int StandingStar(Vector3 position)
            {
                var delta = position - (Vector3)Plan.Pads[1];
                if (Mathf.Abs(delta.y) > 2.5f) return -1;
                var flat = new Vector2(delta.x, delta.z);
                for (int k = 0; k < 12; k++) if ((Plan.Stars[k] - flat).sqrMagnitude < .64f) return k;
                return -1;
            }

            // Match the physical radius of the inlaid star even up close. A narrow
            // margin for a selected star damps camera bob without stealing a direct aim.
            int Aim(Vector3 eye, Vector3 gaze, int own, int previous)
            {
                int pick = -1;
                float best = float.PositiveInfinity;
                for (int j = 0; j < 12; j++)
                {
                    if (j == own) continue;
                    var d = StarAt(j) - eye;
                    float depth = Vector3.Dot(gaze, d);
                    if (depth <= 0) continue;
                    float miss = Mathf.Max(0, d.sqrMagnitude - depth * depth);
                    float radius = .80f + .016f * depth + (j == previous ? .14f : 0);
                    if (miss > radius * radius) continue;
                    float score = miss / d.sqrMagnitude * (j == previous ? .80f : 1);
                    if (score < best) { best = score; pick = j; }
                }
                return pick;
            }

            static Color GuestTint(int guest, Color fallback)
            {
                string code = (string)NativeCabaretClient.PlayerRow(guest)?["colors"];
                return code != null && code.Length >= 2 && byte.TryParse(code.AsSpan(0, 2), NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out byte idx) ? Color.Lerp(Robot(idx), fallback, .32f) : fallback;
            }

            // One aimed line spends only the sender's stay. The line's two ends
            // cannot tell us who is free. Count visible people, including someone
            // sharing the same star as a guest who has already drawn.
            void FindDuet(int stood, int[] used)
            {
                Array.Clear(freeAt, 0, freeAt.Length);
                foreach (var item in walkers)
                {
                    var w = item.Value;
                    if (w.Seen != Time.unscaledTime || used != null && Array.IndexOf(used, item.Key) >= 0) continue;
                    if (item.Key == CabaretNetwork.Actor && (!NativeCabaretClient.Grounded || StageRoles.Flying)) continue;
                    int k = StandingStar(w.At);
                    if (k < 0 || (stood & (1 << k)) == 0) continue;
                    if (freeAt[k] == 0 || item.Key < freeAt[k]) freeAt[k] = item.Key;
                }
                // The room considers guests in actor order. Preview one possible
                // pair, never a web between all the people on the floor.
                int a = -1, b = -1;
                for (int i = 0; i < 12; i++)
                {
                    if (freeAt[i] == 0) continue;
                    for (int j = 0; j < 12; j++)
                    {
                        if (freeAt[j] <= freeAt[i] || Joined(i, j)) continue;
                        if (a >= 0 && (freeAt[i] > freeAt[a] || freeAt[i] == freeAt[a] && freeAt[j] >= freeAt[b])) continue;
                        a = i; b = j;
                    }
                }
                if (a >= 0 && (first != a || second != b || firstGuest != freeAt[a] || secondGuest != freeAt[b]))
                {
                    firstGuest = freeAt[a]; secondGuest = freeAt[b]; togetherAt = Time.unscaledTime;
                    fromTint = GuestTint(firstGuest, new Color(.42f, .85f, 1));
                    toTint = GuestTint(secondGuest, new Color(1, .79f, .36f));
                }
                first = a; second = b;
                partner = a < 0 ? -1 : firstGuest == CabaretNetwork.Actor ? b : secondGuest == CabaretNetwork.Actor ? a : -1;
            }

            void Guide(int own, int stood, float t)
            {
                bool weave = NativeCabaretClient.Implements("star_weave") && !StageRoles.Flying;
                var used = SpentGuests;
                if (own != source || !NativeCabaretClient.Grounded)
                {
                    stoodAt = Time.unscaledTime;
                    target = pending = -1;
                }
                source = weave ? own : -1;
                spent = own >= 0 && (used != null ? Array.IndexOf(used, CabaretNetwork.Actor) >= 0 : (answered & (1 << own)) != 0);
                if (pending >= 0 && (spent || own < 0 || Joined(own, pending) || Time.unscaledTime - sent > .7f)) pending = -1;
                var cam = Camera.main;
                int aim = source >= 0 && !spent && cam && NativeCabaretClient.Grounded
                    ? Aim(Local(cam.transform.position), cam.transform.forward, source, target) : -1;
                blocked = aim >= 0 && Joined(own, aim);
                target = pending >= 0 ? pending : blocked ? -1 : aim;
                FindDuet(used != null ? stood : stood & ~answered, used);
                if (target >= 0 && (target != partner || pending >= 0))
                {
                    float u = pending >= 0 ? Mathf.Clamp01((Time.unscaledTime - sent) / .44f) : Mathf.Repeat(t * .68f, 1);
                    var gold = ReadyToDraw ? new Color(1, .76f, .31f) : new Color(.44f, .84f, 1);
                    Line(own, target, gold * 1.25f, 2, .26f);
                    var end = StarAt(target) + Vector3.up * .14f;
                    Glow(end, .52f + .08f * Mathf.Sin(t * 4), gold * 1.45f, 1);
                    Glow(Vector3.Lerp(StarAt(own) + Vector3.up * .08f, end, u), .23f, gold * 1.45f, 1);
                }
                else if (first >= 0)
                {
                    var p = StarAt(first); var q = StarAt(second);
                    float reach = Mathf.Lerp(.11f, .44f, DuetProgress);
                    float bob = Mathf.Sin(reach * Mathf.PI * 2);
                    var lift = Vector3.up * (.09f + .11f * bob);
                    Line(first, second, Color.Lerp(fromTint, toTint, .5f), 2, .22f);
                    Glow(Vector3.Lerp(p, q, reach) + lift, .25f, fromTint * 1.55f, 1);
                    Glow(Vector3.Lerp(q, p, reach) + lift, .25f, toTint * 1.55f, 1);
                }
                else if (own >= 0 && !spent && ownLast >= 0 && ownLast != own && !Joined(own, ownLast))
                    Line(ownLast, own, new Color(1, .86f, .55f), 2, .22f);
                if (own >= 0 && (spent || warm[own] >= 1)) ownNow = own;
                if (own < 0 && ownNow >= 0) { ownLast = ownNow; ownNow = -1; }
            }
        }
    }
}
