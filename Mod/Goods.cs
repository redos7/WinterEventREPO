using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    /// One of the newer goods of the stall as the world tells of it (Server/src/goods.rs): in a hand or worn.
    internal sealed class GoodsOne
    {
        internal int Kind, Uses, Phase, From; internal ulong Id, Since, Born, Hold; internal uint Which; internal string Words = "";
        internal static GoodsOne Read(JToken t) => t is not JArray a || a.Count < 9 ? null : new GoodsOne
        {
            Kind = (int)a[0], Id = (ulong)a[1], Uses = (int)a[2], Phase = (int)a[3], Since = (ulong)a[4], Born = (ulong)a[5], Which = (uint)a[6],
            Hold = (ulong)a[7], From = (int)a[8], Words = a.Count > 9 ? (string)a[9] : ""
        };
    }
    /// What a guest has of them.
    internal sealed class GoodsOf
    {
        internal JToken Told; internal GoodsOne Hand; internal readonly List<GoodsOne> Worn = new();
        /// Kind: how many in the bag, and how many of them begun.
        internal readonly SortedDictionary<int, (int all, int begun)> Bag = new();
        internal void Read(JToken t)
        {
            Told = t; Hand = null; Worn.Clear(); Bag.Clear();
            if (t is not JArray a || a.Count < 3) return;
            Hand = GoodsOne.Read(a[0]);
            foreach (var w in a[1]) if (GoodsOne.Read(w) is { } one) Worn.Add(one);
            foreach (var b in a[2]) Bag[(int)b[0]] = ((int)b[1], (int)b[2]);
        }
    }
    /// Something that happens with one, for everybody near.
    internal sealed class GoodsDid
    {
        internal const int Bite = 1, Pass = 2, Fly = 3, Burst = 4, Out = 5, Cue = 6;
        internal ulong Id, Start, Until; internal int What, Kind, Actor, Other; internal uint V; internal bool Placed; internal Vector3 At, Way;
        internal GoodsView View;
        internal static GoodsDid Read(JArray a)
        {
            var d = new GoodsDid { Id = (ulong)a[0], What = (int)a[1], Kind = (int)a[2], Actor = (int)a[3], Other = (int)a[4], Start = (ulong)a[5], V = (uint)a[7] };
            d.Until = d.Start + (ulong)a[6];
            if (a.Count > 13) { d.Placed = true; d.At = new Vector3((int)a[8], (int)a[9], (int)a[10]) * .01f; d.Way = new Vector3((int)a[11], (int)a[12], (int)a[13]) * .01f; }
            return d;
        }
    }
    /// Where a thing is held this frame, and by whom.
    internal struct GoodsHand
    {
        internal int Actor; internal bool Own;
        /// The hand, and which way a thing in it stands (up is up out of the fist).
        internal Vector3 Grip; internal Quaternion Turn;
        internal Vector3 Mouth; internal Quaternion Face;
        /// Before the lips, where a bite is taken (`Mouth` is where a drink goes: inside the head).
        internal Vector3 Lips;
        /// The middle of the ledge on which the jaw stands, 27 cm from every side of it; the drum of the body below is 29 cm wide each way.
        internal Vector3 Neck; internal Quaternion Body; internal float Scale;
        /// Seconds of the world's clock, smooth; and of this frame.
        internal double Now; internal float Dt;
        /// From the eyes of whoever looks.
        internal float Far;
    }
    /// One drawn: in a hand, worn, on the counter, flying, in a picture. It is made once and lives as long as the thing does.
    internal abstract class GoodsView
    {
        internal GameObject Root; internal GoodsOne One; internal int Actor; internal GoodsStage Stage;
        /// Every frame while it is held or worn.
        internal abstract void Frame(in GoodsHand h);
        /// What stands or rises by itself (`d.What` Out): every frame until its time is over.
        internal virtual void Stand(GoodsDid d, Vector3 eye) { }
        /// A bite, a cue: with this thing, by `d.Other`.
        internal virtual void Did(GoodsDid d) { }
        /// The world has taken it away: whether there is still something to see of it.
        internal virtual bool Lingers => false;
        internal virtual void Dispose() { if (Root) UnityEngine.Object.Destroy(Root); }
    }
    /// A kind of thing: one class a kind, one line in Goods.All.
    internal abstract class GoodsKind
    {
        internal readonly int Kind; readonly string name; readonly bool dated; string said; int year;
        /// What bears the year has it in its name, as {0} (TheYear.cs).
        internal string Name { get { if (!dated) return name; if (year != TheYear.Shown) { year = TheYear.Shown; said = name.Replace("{0}", TheYear.Word); } return said; } }
        protected GoodsKind(int kind, string name) { Kind = kind; this.name = name; dated = name != null && name.Contains("{0}"); }
        /// Half a line for the card at the stall: what one does with it.
        internal abstract string Line { get; }
        /// `one`: what it is (a colour, a picture), null for one that has no guest.
        internal abstract GoodsView View(GoodsStage stage, Transform parent, GoodsOne one);
        /// What the use key does with it: tapped, held; with a friend before one; and with a friend's own. Null: nothing.
        internal virtual string Tap(GoodsOne s) => null;
        internal virtual string Hold(GoodsOne s) => null;
        /// Held means as long as it is held (whistling), not once (putting on).
        internal virtual bool HoldLasts => false;
        internal virtual bool Throws(GoodsOne s) => false;
        internal virtual string Offer(GoodsOne s) => null;
        /// (Not asked any more: with a friend before one the key does what the thing is for, and held it gives, whatever it is.)
        internal virtual bool GivesHeld(GoodsOne s) => true;
        internal virtual string Beg(GoodsOne s) => null;
        /// Words instead of a key, while there is nothing to press.
        internal virtual string Note(GoodsOne s) => null;
        /// The key does something here first (a card is written at a desk, not in the world). True: that is all.
        internal virtual bool Does(GoodsOne s) => false;
        internal virtual bool DoesHeld(GoodsOne s) => false;
        /// With empty hands, near one of these that stands about: what the key would do. Null: nothing.
        internal virtual string Near(GoodsStage stage) => null;
        internal virtual void DoNear() { }
        /// A cue that is not about the thing in a hand (a bubble popped, a bauble touched). True: that was all.
        internal virtual bool Heard(GoodsStage stage, GoodsDid d) => false;
        /// Its own to do once a frame for all that lies about (stains, crumbs).
        internal virtual void World(GoodsStage stage, GoodsDid d, bool fresh) { }
        /// The picture for the stall: how it stands, and how it is dressed for it.
        internal virtual Quaternion Portrait => Quaternion.Euler(12, -14, -8);
        internal virtual GoodsOne Sample => new() { Kind = Kind, Uses = 1, Id = 1 };
    }

    internal static class Goods
    {
        internal const int First = 20, Mandarin = 20, Cookie = 21, Lollipop = 22, Sushki = 23, Chestnuts = 24, Lantern = 25, Fountain = 26, Glasses = 27, Postcard = 28, Wine = 29, Bubbles = 30, Bauble = 31, Ornament = 32;
        /// The list that grows. The world says which of them are sold (`goods_prices`), what it does not know is not shown.
        internal static readonly GoodsKind[] All =
        {
            new ClassicKind(Classic.Popper, FestiveShop.Names[0], L.T("дёрнуть за верёвочку: бумажный салют"), L.T("Дёрнуть хлопушку")), new SparklerKind(L.T("горит двенадцать секунд, можно воткнуть в снег")),
            new ClassicKind(Classic.Confetti, FestiveShop.Names[2], L.T("горсть снежинок над головой"), L.T("Рассыпать конфетти"), Quaternion.Euler(8, -24, -10)), new MarshmallowKind(L.T("подрумянить у огня")),
            new DrinkKind(0), new DrinkKind(1), new DrinkKind(2), new DrinkKind(3), new DrinkKind(4), new DrinkKind(5),
            new CrackerKind(L.T("поджечь от огня и бросить")), new ClassicKind(Classic.Ticket, FestiveShop.TicketName, L.T("место в экспрессе"), L.T("Использовать билет и сесть в поезд"), Quaternion.Euler(0, 180, 8)),
            new ClassicKind(Classic.Kit, L.T("Набор для костра"), L.T("развести на улице, горит пять минут"), L.T("Развести костёр"), Quaternion.Euler(-18, 24, 62)), new ClassicKind(Classic.Treat, L.T("Кошачье печенье"), L.T("угостить кота у лавки"), L.T("Угостить кота"), Quaternion.Euler(6, -14, 22)),
            new MandarinKind(), new CookieKind(), new LollipopKind(), new SushkiKind(), new ChestnutsKind(), new LanternKind(), new FountainKind(), new GlassesKind(), new PostcardKind(), new WineKind(), new BubblesKind(), new BaubleKind(), new OrnamentKind(),
            SaluteTime.Kinds[0], SaluteTime.Kinds[1], SaluteTime.Kinds[2], SaluteTime.Kinds[3], SaluteTime.Kinds[4], SaluteTime.Kinds[5], SaluteTime.Kinds[6], SaluteTime.Kinds[7], SaluteTime.Kinds[8],
            // What the bar pours: never on sale.
            new CocktailKind(0), new CocktailKind(1), new CocktailKind(2), new CocktailKind(3), new CocktailKind(4), new CocktailKind(5), new CocktailKind(6), new CocktailKind(7), new CocktailKind(8), new CocktailKind(9), new CocktailKind(10), new CocktailKind(11),
        };
        internal static GoodsKind Of(int kind) { foreach (var k in All) if (k.Kind == kind) return k; return null; }
        internal static bool Supported => NativeCabaretClient.Implements("goods") && NativeCabaretClient.Implements("one_bag");

        static JToken pricesFrom; static readonly Dictionary<int, (int coins, int uses)> prices = new();
        static void ReadPrices()
        {
            var told = NativeCabaretClient.World?["goods_prices"]; if (ReferenceEquals(told, pricesFrom)) return;
            pricesFrom = told; prices.Clear();
            if (told is JArray rows) foreach (var r in rows) prices[(int)r[0]] = ((int)r[1], (int)r[2]);
        }
        /// Kinds on sale here, in the order of the list.
        internal static IEnumerable<GoodsKind> OnSale { get { if (!Supported) return Array.Empty<GoodsKind>(); ReadPrices(); return All.Where(k => k.Kind >= First && prices.ContainsKey(k.Kind)); } }
        internal static int Price(int kind) { ReadPrices(); return prices.TryGetValue(kind, out var p) ? p.coins : 0; }
        internal static int Whole(int kind) { ReadPrices(); return prices.TryGetValue(kind, out var p) ? p.uses : CocktailKind.Is(kind) ? CocktailKind.Gulps : 1; }
        internal static bool Sold(int kind) { ReadPrices(); return Supported && prices.ContainsKey(kind); }
        internal static string Name(int kind) => Of(kind)?.Name;
        internal static Texture2D Picture(int kind) => GoodsStage.Picture(kind);

        // (A refusal within three seconds is said in the old shop's words: «Таких подарков сейчас слишком много…».) // loc:keep
        static void Say(JObject k) { FestiveShop.Asked(); NativeCabaretClient.QuestAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "goods" }, { "k", k } } } }); }
        internal static void Buy(int kind) => Say(new JObject { { "op", "buy" }, { "kind", kind } });
        internal static void Take(int kind) { if (Classic.IsDrink(kind) || CocktailKind.Is(kind) && BarGlasses.Supported) FestiveShop.ExpectCup(); Say(new JObject { { "op", "take" }, { "kind", kind } }); }
        internal static void Stow() => Say(new JObject { { "op", "stow" } });
        internal static void Use() => Say(new JObject { { "op", "use" } });
        internal static void Hold(bool on) => Say(new JObject { { "op", "hold" }, { "on", on } });
        internal static void Keep() { FestiveShop.LetCup(); Say(new JObject { { "op", "keep" } }); }
        /// The cocktail in the hand: `real`, out of the bag's keeping into the world, a glass in the grabber; else what the grabber holds into its cell and at once in the hand as a good.
        internal static void Glass(bool real) { if (real) { FestiveShop.ExpectCup(); BarGlasses.Asks(); } else FestiveShop.LetCup(); Say(new JObject { { "op", "glass" }, { "real", real } }); }
        internal static void Plant() => Say(new JObject { { "op", "plant" } });
        internal static void Pop(ulong id, int n) => Say(new JObject { { "op", "pop" }, { "id", id & 0xffffff }, { "n", n } });
        internal static void Hang(int seat) => Say(new JObject { { "op", "hang" }, { "seat", seat } });
        internal static void Unhang(int seat) => Say(new JObject { { "op", "unhang" }, { "seat", seat } });
        internal static void Touch(int seat) => Say(new JObject { { "op", "touch" }, { "seat", seat } });
        internal static void Light() => Say(new JObject { { "op", "light" } });
        internal static void Give(int to) => Say(new JObject { { "op", "give" }, { "to", to } });
        internal static void Ask(int of, int kind) => Say(new JObject { { "op", "ask" }, { "of", of }, { "kind", kind } });
        internal static void Set(uint n, string text) => Say(new JObject { { "op", "set" }, { "n", n }, { "text", text ?? "" } });
        internal static void Throw(float strength, Vector3 way)
        {
            float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, pitch = -Mathf.Asin(Mathf.Clamp(way.normalized.y, -1, 1)) * Mathf.Rad2Deg;
            Say(new JObject { { "op", "throw" }, { "strength", Mathf.Clamp01(strength) }, { "aim", new JArray(yaw, pitch) } });
        }
    }
}
