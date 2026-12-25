using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class QuestRooms
    {
        readonly Dictionary<string,AudioClip> recordings = new();
        QuestReplaceKit.Emitter controls;
        JObject lastState;
        View lastRoom;
        ulong lastStart;
        internal static bool ByEar;

        // These recordings and the emitters using them have the lifetime of the wing.
        internal AudioClip Sound(string name)
        {
            if (!recordings.TryGetValue(name, out var clip) || !clip)
                recordings[name] = clip = EventFoley.Effect(name, owned);
            return clip;
        }

        void OnDisable()
        {
            if (Instance == this) CabaretPlugin.Active?.Foley?.QuestExit();
            Clear();
        }

        void ClearSound()
        {
            recordings.Clear();
            controls = null;
            lastRoom = null;
            lastState = null;
            ByEar = false;
        }

        static ulong StartTick(JObject run) => (ulong?)run?["begun"] ?? (ulong?)run?["started"] ?? 0;

        // Use the same clock as the server's countdown without the penalty offset.
        static float Elapsed(JObject run)
        {
            if (run == null) return 0;
            ulong now = NativeCabaretClient.FestiveTick, start = StartTick(run);
            return now > start ? (now - start) / NativeCabaretClient.TickHz : 0;
        }

        void RoomSound(View room, JObject run)
        {
            string type = room?.Type;
            ByEar = (type == "simon" || type == "safe") && !(run?["finale"] is JObject);
            CabaretPlugin.Active?.Foley?.QuestMix(room != null,
                type == "simon" || type == "voyage" || run?["finale"] is JObject, type, Elapsed(run));
            var state = run?["state"] as JObject;
            // Both full frames and room patches replace a room as a unit.
            if (ReferenceEquals(lastState, state) && lastRoom == room) return;
            ulong start = StartTick(run);
            var previous = room == lastRoom && lastStart == start ? lastState : null;
            lastRoom = room;
            lastState = state;
            lastStart = start;
            if (previous == null || state == null || room == null) return;

            // Play only confirmed changes visible to the team. Never infer a button
            // position or a pitch from a code, a hidden symbol or a target.
            void At(AudioClip clip, float gain, Vector3 position)
            {
                controls ??= new QuestReplaceKit.Emitter(holder, Vector3.zero, 18);
                controls.Play(clip, gain, position);
            }
            void Desk(string clip, float gain) => At(Sound(clip), gain, room.BoardAt);
            bool Rose(string field) => (int?)state[field] > (int?)previous[field];
            Vector3 Zone(string field)
            {
                var zone = room.Def["puzzle"][field];
                return (V(zone["min"]) + V(zone["max"])) * .5f;
            }
            switch (type)
            {
                case "sequence": case "cellar": case "voyage":
                    if (Rose("entered")) At(Sound(type == "cellar" ? "bolt" : "safe"), .76f,
                        type == "voyage" && room.Points.Length > 0 ? room.Points[0] : room.BoardAt);
                    break;
                case "reach":
                    if ((bool?)state["pressed"] == true && (bool?)previous["pressed"] != true)
                        At(Sound("bolt"), .85f, room.Points[0]);
                    break;
                case "deliver":
                    if (Rose("placed")) At(Sound("thud"), .48f, Zone("zone"));
                    break;
                case "order":
                    if (Rose("done")) At(Sound("knock"), .70f, Zone("zone"));
                    break;
                case "gather":
                    if (Rose("inside")) At(Sound("creak1"), .42f, Zone("goal"));
                    break;
                case "sort":
                    if (Rose("placed")) Desk("page", .8f);
                    break;
                case "relay":
                    if (Rose("streak")) Desk("flap", .82f);
                    break;
                case "toss":
                    if (Rose("hit")) Desk("pok", .44f);
                    break;
                case "wardrobe" when room.Tailor!=null:
                    var was=(JObject)previous["photo"];
                    var photo=(JObject)state["photo"];
                    if((bool)photo["placed"] && !(bool)was["placed"])Desk("seal",.72f);
                    else if((bool)photo["found"] && !(bool)was["found"])Desk("flap",.8f);
                    else if((int)photo["entered"]>(int)was["entered"])
                        Desk((int)photo["entered"]==(int)photo["need"]?"bolt":"safe",.76f);
                    else if((int)photo["attempt"]!=(int)was["attempt"])
                    {
                        for(int i=0;i<((JArray)photo["searched"]).Count;i++)
                            if((int)photo["searched"][i]>(int)was["searched"][i])
                                At(Sound("page"),.82f,room.Points[i]);
                    }
                    break;
                case "wardrobe": case "memory": case "pipes": case "mirrors": case "boiler":
                    JArray Values(JObject s) => (type switch
                    {
                        "wardrobe" => (s["photo"] as JObject)?["searched"],
                        "memory" => s["drawers"],
                        "pipes" => s["turn"],
                        "mirrors" => s["angle"],
                        _ => s["pressure"]
                    }) as JArray;
                    var before = Values(previous);
                    var after = Values(state);
                    if (before == null || after == null) break;
                    for (int i = 0; i < room.Points.Length && i < before.Count && i < after.Count; i++)
                    {
                        int a = (int)before[i], b = (int)after[i];
                        if (a == b) continue;
                        var at = room.Points[i];
                        switch (type)
                        {
                            case "wardrobe": At(Sound("page"), .82f, at); break;
                            case "memory": At(Sound(b < 0 ? "knock" : "creak0"), .53f, at); break;
                            case "pipes": At(Sound("joint"), .66f, at); break;
                            case "mirrors": At(CabaretPlugin.Active?.Foley?.WinterCue("places-dial"), .8f, at); break;
                            // Pressure climbs continuously. Only a release gets the short hiss.
                            case "boiler": if (a - b >= 5) At(Sound("puff"), .59f, at); break;
                        }
                    }
                    break;
            }
        }
    }
}
