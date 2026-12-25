using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // 2.25: the display on the counter shows what the stall still has. The world keeps a few units of each festive
    // kind under the stall (Server/src/festive_props.rs); a unit in use (on the counter, in a hand, in a bag) is in
    // the festive items. Two samples stand for "plenty", one for the last unit, none for sold out. A world that
    // does not say (an older one, or props not yet known) leaves the display full, as before.
    internal sealed partial class FestiveShop
    {
        static readonly string[] PropKinds = { "festive_popper", "festive_sparkler", "festive_confetti", "festive_marshmallow", "festive_firecracker" };
        readonly int[] stockTotal = new int[PropKinds.Length], stockUsed = new int[PropKinds.Length];

        // festive_gifts.rs places three gifts of each of four kinds directly before
        // the gift cups. Older rooms lack this block. Verify its layout before excluding it.
        const int GiftsPerKind = 3, GiftGoods = GiftDrink * GiftsPerKind;
        static int GiftStart()
        {
            var cups = NativeCabaretClient.Drinks;
            if (cups == null || cups.Count != 30 + CabaretDrinks.Stock + CabaretDrinks.GiftCups) return -1;
            int start = ((int?)cups[cups.Count - CabaretDrinks.GiftCups]["prop"] ?? -1) - GiftGoods;
            if (start < 0) return -1;
            for (int n = 0; n < GiftGoods; n++)
                if (NativeProps.KindOf(start + n) != PropKinds[n / GiftsPerKind]) return -1;
            return start;
        }
        internal static bool SoldOut(int kind) => PhysicalStock && shop && shop.StockLeft(kind) == 0;
        // 2.34.28: past its few physical sparklers a world with hand_sparklers sells them into the bag, without end.
        internal static bool HandSparklers => NativeCabaretClient.Implements("hand_sparklers");
        internal static bool SparklerToBag => PhysicalStock && HandSparklers && shop && shop.PhysicalLeft(1) == 0;

        internal void ShowStock()
        {
            if (!display) return;
            var festive = NativeCabaretClient.Festive; int props = NativeProps.Count;
            for (int k = 0; k < PropKinds.Length; k++) { stockTotal[k] = 0; stockUsed[k] = 0; }
            if (festive != null && props > 0)
            {
                int gifts = GiftStart();
                bool Reserved(int i) => gifts >= 0 && i >= gifts && i < gifts + GiftGoods;
                for (int i = 0; i < props; i++)
                {
                    if (Reserved(i)) continue;
                    int k = System.Array.IndexOf(PropKinds, NativeProps.KindOf(i));
                    if (k >= 0) stockTotal[k]++;
                }
                if (festive["items"] is JArray items)
                    foreach (var item in items)
                    {
                        int k = (int?)item["kind"] ?? -1;
                        if (k >= 0 && k < PropKinds.Length && !Reserved((int?)item["prop"] ?? -1)) stockUsed[k]++;
                    }
            }
            int count = DisplayKinds;
            for (int k = 0; k < 4; k++)
            {
                int left = stockTotal[k] == 0 || k == 1 && FreeSparklers ? 2 : Mathf.Max(0, stockTotal[k] - stockUsed[k]);
                for (int row = 0; row < 2; row++)
                {
                    var goods = displayGoods[row, k];
                    bool show = k < count && left >= (row == 0 ? 1 : 2);
                    if (goods && goods.activeSelf != show) goods.SetActive(show);
                }
            }
        }
        /// A sample on the counter's display (row 0 low, 1 high), for the stall to rock when the counter is hit.
        internal GameObject DisplayGoods(int row, int kind) => row >= 0 && row < 2 && kind >= 0 && kind < 4 ? displayGoods[row, kind] : null;
        internal int PhysicalLeft(int kind) => kind < 0 || kind >= PropKinds.Length || stockTotal[kind] == 0 ? -1 : Mathf.Max(0, stockTotal[kind] - stockUsed[kind]);
        // Hand sparklers never run out: the display keeps its two samples and the stall its card.
        internal int StockLeft(int kind) { int left = PhysicalLeft(kind); return left == 0 && kind == 1 && HandSparklers ? 2 : left; }
    }
}
