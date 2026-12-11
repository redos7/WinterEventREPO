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
        static readonly string[] PropKinds = { "festive_popper", "festive_sparkler", "festive_confetti", "festive_marshmallow" };
        readonly int[] stockTotal = new int[4], stockUsed = new int[4];

        internal void ShowStock()
        {
            if (!display) return;
            var festive = NativeCabaretClient.Festive; int props = NativeProps.Count;
            for (int k = 0; k < 4; k++) { stockTotal[k] = 0; stockUsed[k] = 0; }
            if (festive != null && props > 0)
            {
                for (int i = 0; i < props; i++) { int k = System.Array.IndexOf(PropKinds, NativeProps.KindOf(i)); if (k >= 0) stockTotal[k]++; }
                if (festive["items"] is JArray items)
                    foreach (var item in items) { int k = (int?)item["kind"] ?? -1; if (k >= 0 && k < 4) stockUsed[k]++; }
            }
            for (int k = 0; k < 4; k++)
            {
                int left = stockTotal[k] == 0 ? 2 : Mathf.Max(0, stockTotal[k] - stockUsed[k]);
                for (int row = 0; row < 2; row++)
                {
                    var goods = displayGoods[row, k];
                    bool show = left >= (row == 0 ? 1 : 2);
                    if (goods && goods.activeSelf != show) goods.SetActive(show);
                }
            }
        }
        /// A sample on the counter's display (row 0 low, 1 high), for the stall to rock when the counter is hit.
        internal GameObject DisplayGoods(int row, int kind) => row >= 0 && row < 2 && kind >= 0 && kind < 4 ? displayGoods[row, kind] : null;
        internal int StockLeft(int kind) => kind < 0 || kind > 3 || stockTotal[kind] == 0 ? -1 : Mathf.Max(0, stockTotal[kind] - stockUsed[kind]);
    }
}
