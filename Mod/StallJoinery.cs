using UnityEngine;

namespace StarlightCabaret
{
    // All fixed carving and hardware share the estate's board palette and one batch.
    internal static class StallJoinery
    {
        internal static TMPro.TextMeshPro Build(Transform cabin, StaticGltf source)
        {
            var batch = new FestiveLettering.Batch(cabin, "Winter market joinery") { Merge = false };
            var m = batch.Geometry;
            void Rail(string paint, float x, float y, float z, float width, float height, float depth)
                => m.Box(paint, new Vector3(x, y, z), new Vector3(width, height, depth));

            // Crossed ridge beams, carved brackets and two recessed counter panels.
            m.Star("Cranberry", new Vector3(0, 3.287f, -.787f), .195f, .024f, 0);
            m.Star("Star", new Vector3(0, 3.287f, -.813f), .146f, .012f, 0);
            Rail("Honey", 0, .678f, -1.543f, 2.8f, .018f, .023f);
            Rail("Honey", 0, .124f, -1.542f, 2.8f, .018f, .021f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6;
                var p = new Vector3(.145f * Mathf.Cos(a), .426f + .145f * Mathf.Sin(a), -1.603f);
                m.Blob(i % 3 == 0 ? "Star" : "Cranberry", p, .017f);
            }
            m.Bow("Cranberry", new Vector3(0, .296f, -1.62f), .19f);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * .87f;
                Rail("Wine", x, .4f, -1.513f, .775f, .416f, .019f);
                foreach (int edge in new[] { -1, 1 })
                {
                    Rail("Honey", x, .4f + edge * .182f, -1.526f, .733f, .012f, .009f);
                    Rail("Honey", x + edge * .36f, .4f, -1.526f, .012f, .354f, .009f);
                    m.Star("Honey", new Vector3(x + edge * .235f, .4f, -1.526f), .047f, .009f, 0);
                }
                m.Snowflake("Ivory", new Vector3(x, .4f, -1.534f), .148f, 30);
                m.Blob("Star", new Vector3(x, .4f, -1.55f), .028f);
                m.Bar("Chestnut", new Vector3(side * 1.44f, 1.59f, -1.47f),
                    new Vector3(side * 1.16f, 1.89f, -1.47f), .081f, .084f);
                foreach (float y in new[] { .82f, 1.59f })
                {
                    Rail("Wine", side * 1.44f, y, -1.47f, .143f, .101f, .143f);
                    Rail("Honey", side * 1.44f, y, -1.47f, .15f, .024f, .15f);
                    m.Blob("Brass", new Vector3(side * 1.44f, y, -1.552f), .024f);
                }
            }

            // The crate is open. The first stop in StallCat.json is on the folded blanket.
            m.Pose = Matrix4x4.TRS(new Vector3(-1.9f, .38f, -.88f), Quaternion.Euler(0, -15, 0), Vector3.one);
            Rail("Chestnut", 0, -.085f, 0, .48f, .09f, .413f);
            Rail("Wine", 0, -.018f, 0, .46f, .044f, .466f);
            Rail("Wine", 0, -.071f, -.222f, .26f, .145f, .031f);
            foreach (float y in new[] { -.115f, -.094f })
                Rail("Honey", 0, y, -.241f, .259f, .009f, .008f);
            for (int i = -5; i <= 5; i++)
                Rail("Ivory", i * .023f, -.153f, -.229f, .01f, .035f, .012f);
            m.Pose = Matrix4x4.identity;

            // Suspensions reach the first loop of each moving model.
            Rail("Chestnut", 0, 2.193f, -.36f, 2.18f, .046f, .07f);
            foreach (float x in new[] { -.95f, -.75f, .75f, .95f })
                Rail("Brass", x, 2.158f, -.36f, .012f, .065f, .012f);
            Rail("Brass", .25f, 2.169f, .45f, .014f, .254f, .014f);
            Rail("Honey", 0, 1.849f, -1.409f, 2.54f, .01f, .01f);
            foreach (int side in new[] { -1, 1 })
                Rail("Brass", side * 1.26f, 1.865f, -1.426f, .018f, .05f, .056f);

            // Side rails and a raised lip keep the bright edge out of the chalk area.
            var at = KitNodes.At(source, "menu_face");
            var normal = KitNodes.Normal(source, "menu_face");
            if (at.HasValue && normal.HasValue)
            {
                m.Pose = Matrix4x4.TRS(at.Value, Quaternion.LookRotation(-normal.Value), Vector3.one);
                Rail("Slate", 0, 0, -.002f, .579f, .79f, .012f);
                foreach (int side in new[] { -1, 1 })
                {
                    Rail("Honey", side * .282f, 0, -.014f, .009f, .778f, .008f);
                    Rail("Honey", 0, side * .385f, -.014f, .571f, .009f, .008f);
                    Rail("Chestnut", 0, side * .42f, .078f, .608f, .05f, .12f);
                    m.Blob("Brass", new Vector3(side * .315f, .42f, -.022f), .019f);
                    m.Blob("Brass", new Vector3(side * .315f, -.42f, -.022f), .019f);
                }
                m.Star("Star", new Vector3(0, .42f, -.026f), .038f, .01f, 0);
                Rail("Ivory", -.16f, -.465f, -.025f, .076f, .012f, .012f);
            }
            var sign = KitNodes.At(source, "sign_face");
            var facing = KitNodes.Normal(source, "sign_face");
            if (sign.HasValue && facing.HasValue)
            {
                var size = KitNodes.Size(source, "sign_face", new Vector2(1.36f, .34f));
                batch.Sign(new FestiveLettering.SignSpec
                {
                    Id = "stall sign_face", T = Treatment.Gingerbread, Text = MarketStallLife.Title,
                    At = sign.Value + facing.Value * .006f, Normal = facing.Value,
                    Width = size.x, Height = size.y, Depth = .012f
                }, "Stall lettering sign_face");
            }
            batch.Finish();
            if (!at.HasValue || !normal.HasValue) return null;
            var area = KitNodes.Size(source, "menu_face", new Vector2(.538f, .746f));
            var menu = FestiveLettering.Letter(cabin, "Stall lettering menu_face", Treatment.Chalk,
                FestiveLettering.Seed("stall menu_face"), area, "", 40f, new Color(1f, .99f, .94f));
            menu.transform.localPosition = at.Value + normal.Value * .016f;
            menu.transform.localRotation = Quaternion.LookRotation(-normal.Value, Vector3.up);
            return menu;
        }
    }
}
