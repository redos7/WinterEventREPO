using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using Photon.Realtime;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    // Only an explicit save starts a transfer. Keep the compressed bytes, not a
    // reference to the portrait texture that the booth releases on walking away.
    internal sealed class PhotoUpload
    {
        const string Key = "StarlightCabaret.photo.upload";
        const int Chunk = 2700, Limit = 512 * 1024, Capacity = 3;
        const double Interval = 1d / 6, Timeout = 65;

        sealed class Job
        {
            internal byte[] Jpeg;
            internal int Stamp, Parts, Sent;
            internal double Deadline;
        }

        readonly List<Job> queue = new List<Job>(Capacity);
        Room room;
        int actor;
        string actorKey, notice;
        double next, until;

        internal bool Available => NativeCabaretClient.Active && NativeCabaretClient.World?["photo_archive"] is JObject;

        // A new join creates a new Room, even for the same name and actor number.
        bool SameSession => Available && ReferenceEquals(room, CabaretNetwork.Room) && actor == CabaretNetwork.Actor;

        internal bool Start(Texture2D portrait, int stamp, JArray heads)
        {
            if (!SameSession) Cancel();
            if (!Available || stamp == 0 || !portrait) return false;
            room = CabaretNetwork.Room;
            actor = CabaretNetwork.Actor;
            actorKey = actor.ToString(CultureInfo.InvariantCulture);
            foreach (var job in queue) if (job.Stamp == stamp) return true;
            if (queue.Count >= Capacity)
            {
                Notify(L.T("Очередь снимков на сервер заполнена"));
                return false;
            }
            var bytes = Encode(portrait);
            if (bytes != null)
            {
                var job = new Job {
                    Jpeg = bytes, Stamp = stamp, Parts = (bytes.Length + Chunk - 1) / Chunk,
                    Deadline = Time.realtimeSinceStartupAsDouble + Timeout
                };
                // Part zero must arrive during this shutter's review window.
                if (Send(job, heads))
                {
                    queue.Add(job);
                    notice = null;
                    return true;
                }
            }
            Notify(L.T("Не удалось отправить снимок на сервер"));
            return false;
        }

        byte[] Encode(Texture2D portrait)
        {
            if (portrait.width != 1600 || portrait.height != 1200) return null;
            // Budget the outstanding parts against this shot's deadline, allowing
            // five seconds for frame pacing and the server's write receipt.
            int parts = (int)((Timeout - 5) / Interval);
            foreach (var job in queue) parts -= job.Parts - job.Sent;
            int maxBytes = Math.Min(Limit, parts * Chunk);
            try
            {
                for (int quality = 86; quality >= 26; quality -= 15)
                {
                    var bytes = portrait.EncodeToJPG(quality);
                    if (bytes == null || bytes.Length == 0) break;
                    if (bytes.Length <= maxBytes) return bytes;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Photo encoding failed: " + e.GetType().Name); }
            return null;
        }

        bool Send(Job job, JArray heads = null)
        {
            if (!SameSession) return false;
            int offset = job.Sent * Chunk;
            // 2700 bytes give exactly 3600 base64 characters. Only the last part has padding.
            var data = Convert.ToBase64String(job.Jpeg, offset, Math.Min(Chunk, job.Jpeg.Length - offset));
            var value = new JObject { ["part"] = job.Sent, ["parts"] = job.Parts, ["data"] = data };
            try
            {
                // Only the initial request carries positions. The server supplies
                // names from its own roster. Even with twelve signed 32-bit actor
                // IDs and a full chunk, the compact action is at most 4045 bytes.
                if (job.Sent == 0 && heads != null)
                {
                    var points = new JArray();
                    foreach (var head in heads)
                    {
                        if (head is not JArray p || p.Count != 3 || p[0].Type != JTokenType.Integer ||
                            p[1].Type != JTokenType.Integer || p[2].Type != JTokenType.Integer) continue;
                        long id = (long)p[0], x = (long)p[1], y = (long)p[2];
                        if (id < int.MinValue || id > int.MaxValue || x < 0 || x >= 1600 || y < 0 || y >= 1200) continue;
                        points.Add(new JArray(id, x, y));
                        if (points.Count == 12) break;
                    }
                    value["heads"] = points;
                }
                if (!NativeCabaretClient.Change(new Props { { Key, value } }, new Props { { Key, job.Stamp } })) return false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Starlight Cabaret] Photo transfer failed: " + e.GetType().Name);
                return false;
            }
            if (++job.Sent == job.Parts) job.Jpeg = null;
            next = Time.realtimeSinceStartupAsDouble + Interval;
            return true;
        }

        internal void Tick()
        {
            if (room == null) return;
            if (!SameSession) { Cancel(); return; }
            double now = Time.realtimeSinceStartupAsDouble;
            if (queue.Count == 0)
            {
                if (now >= until) Cancel();
                return;
            }
            var ack = NativeCabaretClient.World["photo_archive"][actorKey];
            var first = queue[0];
            if (first.Sent == first.Parts && ack?.Type == JTokenType.Integer && (long)ack == first.Stamp)
            {
                queue.RemoveAt(0);
                Notify(L.T("Снимок сохранён на сервере"));
            }
            while (queue.Count > 0 && now >= queue[0].Deadline)
            {
                queue.RemoveAt(0);
                Notify(L.T("Сервер не подтвердил сохранение снимка"));
            }
            if (now < next || !NativeCabaretClient.CanSendPhoto) return;
            // The archive publishes one stamp per actor. While waiting for the
            // receipt, send the next photo up to, but excluding, its last part.
            for (int i = 0; i < queue.Count; i++)
            {
                var job = queue[i];
                if (job.Sent == job.Parts || (i > 0 && job.Sent == job.Parts - 1)) continue;
                if (!Send(job))
                {
                    queue.RemoveAt(i);
                    Notify(L.T("Не удалось отправить снимок на сервер"));
                }
                break;
            }
        }

        void Notify(string text)
        {
            notice = text;
            until = Time.realtimeSinceStartupAsDouble + 3;
        }

        internal void Draw()
        {
            if (Event.current.type != EventType.Repaint || room == null) return;
            string label = Time.realtimeSinceStartupAsDouble < until ? notice : null;
            if (label == null)
            {
                if (queue.Count == 0) return;
                var first = queue[0];
                label = first.Sent == first.Parts ? L.T("Ждём подтверждения сервера…") :
                    L.F("Отправка снимка на сервер • {0}%", first.Sent * 100 / first.Parts);
            }
            float width = Mathf.Min(364, Screen.width - 16);
            // Leave room for the item hint and the framed portrait on short screens.
            float y = Screen.height >= 540 ? Screen.height - 118 : 8;
            GUI.Box(new Rect((Screen.width - width) * .5f, y, width, 27), label);
        }

        internal void Cancel()
        {
            queue.Clear();
            room = null;
            actorKey = notice = null;
            next = until = 0;
        }
    }
}
