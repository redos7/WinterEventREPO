using UnityEngine;

namespace StarlightCabaret
{
    // A folded postcard: one of six pictures of the estate on its cover, a greeting and the giver's own words inside. The leaf
    // bends as it is turned and springs back when it stops; the foil catches whatever light there is.
    internal sealed class PostcardLook
    {
        internal const int Pictures = 6; internal const float Wide = .156f, High = .110f;
        static readonly int Open = Shader.PropertyToID("_Open"), Flex = Shader.PropertyToID("_Flex"), Sag = Shader.PropertyToID("_Sag"), Main = Shader.PropertyToID("_MainTex"), Glow = Shader.PropertyToID("_Glow");
        internal readonly GameObject Root; internal readonly Transform Page; readonly MeshRenderer card; readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        int picture = -1; float open, speed, flex, bend;
        internal float Opened => open;

        internal PostcardLook(Transform parent)
        {
            Root = new GameObject("Postcard"); Root.transform.SetParent(parent, false); Root.layer = parent ? parent.gameObject.layer : 0;
            card = ShowArt.Part(Root.transform, "Card", "Postcard", ShowArt.Paint("ShowCard", "postcard", m => { m.SetTexture("_Inside", ShowArt.Sheet("card-inside.jpg", false, true)); m.SetTexture("_Back", ShowArt.Sheet("card-back.jpg", false, true)); m.SetTexture("_Foil", ShowArt.Sheet("card-foil.png", true, true)); var grain = ShowArt.Tile("paper"); if (grain) m.SetTexture("_Grain", grain); }));
            card.localBounds = new Bounds(Vector3.zero, new Vector3(.36f, .13f, .36f));
            // The page one writes on: the right one, its middle, a hair over the paper, looking at the reader.
            Page = new GameObject("Written").transform; Page.SetParent(Root.transform, false); Page.localPosition = new Vector3(Wide / 2, 0, -.0022f);
        }
        /// For a picture of it on a card: closed, and no larger than it is.
        internal void Still() => card.localBounds = new Bounds(new Vector3(Wide / 2, 0, 0), new Vector3(Wide, High, .012f));
        internal static Texture2D Picture(int k) => ShowArt.Sheet("card-" + (1 + Mathf.Clamp(k, 0, Pictures - 1)) + ".jpg", false, true);

        /// wants: 0 closed, 1 open. The leaf is thrown over by a hand, and paper has weight: it runs on a spring.
        internal void Draw(int shown, float wants, float dt, float glow)
        {
            if (shown != picture) picture = shown;
            for (int n = 0; n < 4; n++)
            {
                float h = Mathf.Min(dt, .1f) / 4; speed += ((wants - open) * 46 - speed * 9.5f) * h; open += speed * h; if (open < 0) { open = 0; speed = Mathf.Abs(speed) * .12f; } if (open > 1) { open = 1; speed = -Mathf.Abs(speed) * .18f; }
                bend += ((-speed * .30f - flex) * 210 - bend * 13) * h; flex += bend * h;
            }
            block.Clear(); block.SetTexture(Main, Picture(picture)); block.SetFloat(Open, open); block.SetFloat(Flex, Mathf.Clamp(flex, -1.1f, 1.1f)); block.SetFloat(Sag, .10f * (1 - open)); block.SetFloat(Glow, glow); card.SetPropertyBlock(block);
        }
        internal void Drop() { if (Root) { Root.SetActive(false); Object.Destroy(Root); } }
    }
}
