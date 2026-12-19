using UnityEngine;

namespace StarlightCabaret
{
    // All fixed carving and hardware share the estate's board palette and one batch.
    internal static class StallJoinery
    {
        // FX_WARM in the estate lettering shader lifts the unlit cloth and inlays.
        const int Warm = 11;

        // Each display sample can sell out or rock independently. Keep its trim
        // on the same transform and leave the shared pickup meshes untouched.
        internal static void DressSample(Transform sample, int kind, float bottom)
        {
            var batch = new FestiveLettering.Batch(sample, "Sample trim") { Merge = false };
            var m = batch.Geometry;
            // Measure upward from the foot, even on the inverted popper.
            Quaternion upright = Quaternion.Inverse(sample.localRotation);
            var foot = Matrix4x4.TRS(upright * (Vector3.up * bottom), upright, Vector3.one);
            m.Pose = foot;
            m.Fx(Warm);
            switch (kind)
            {
                case 0: // Foil stamp follows the slope of the popper.
                    m.Pose = foot * Matrix4x4.TRS(new Vector3(0, .098f, -.038f),
                        Quaternion.Euler(10, 0, 0), Vector3.one);
                    m.Star("Honey", Vector3.zero, .029f, .003f, 12);
                    m.Blob("Cranberry", Vector3.back * .004f, .006f);
                    break;
                case 1: // Three unlit sparklers under one tie.
                    foreach (int side in new[] { -1, 1 })
                    {
                        var stem = new Vector3(.024f * side, .168f, 0);
                        var tip = new Vector3(.047f * side, .274f, 0);
                        m.Bar("Brass", new Vector3(0, .111f, 0), stem, .005f, .005f);
                        m.Bar("Ivory", stem, tip, .011f, .011f);
                        m.Star("Ivory", tip, .018f, .004f, 15 * side);
                    }
                    m.Star("Star", new Vector3(0, .294f, -.009f), .029f, .004f, 0);
                    m.Blob("Honey", new Vector3(0, .294f, -.014f), .007f);
                    m.Bow("Berry", new Vector3(0, .116f, 0), .079f);
                    m.Blob("Honey", new Vector3(0, .116f, -.022f), .01f);
                    break;
                case 2: // Folded paper and the wax seal above the printed snowflake.
                    m.Box("Honey", new Vector3(0, .138f, -.011f), new Vector3(.102f, .009f, .006f));
                    m.Blob("Berry", new Vector3(0, .13f, -.019f), .02f);
                    m.Star("Ivory", new Vector3(0, .13f, -.038f), .011f, .002f, 0);
                    break;
                case 3: // Chocolate eyes, sugar cheeks and a ribbon on the skewer.
                    foreach (int side in new[] { -1, 1 })
                    {
                        m.Blob("Black glass", new Vector3(.003f + side * .016f, .355f, -.048f), .0065f);
                        m.Blob("Berry", new Vector3(.003f + side * .026f, .34f, -.042f), .006f);
                        m.Bar("Walnut", new Vector3(.003f, .329f, -.051f),
                            new Vector3(.003f + side * .01f, .334f, -.05f), .004f, .003f);
                    }
                    m.Bow("Berry", new Vector3(0, .267f, 0), .084f);
                    m.Blob("Honey", new Vector3(0, .267f, -.022f), .01f);
                    break;
            }
            batch.Finish();
        }

        // Follow the thirteen cloth scallops in MarketStall, just behind the fir
        // rope. Keep the contrasting hem above the gingerbread string.
        static void Valance(FestiveLettering.Mesher m)
        {
            const int panels = 13, steps = 6;
            const float span = 3.16f, depth = -1.768f;
            m.Fx(Warm);
            for (int i = 0; i < panels; i++)
            {
                string cloth = i % 2 == 0 ? "Cranberry" : "Fresh snow";
                Vector3 Edge(int k)
                {
                    float t = k / (float)steps;
                    float curve = Mathf.Sin(Mathf.PI * t);
                    return new Vector3(span * ((i + t) / panels - .5f),
                        1.86f - .055f * curve, depth - .016f * curve);
                }
                for (int j = 0; j < steps; j++)
                {
                    Vector3 a = Edge(j), b = Edge(j + 1);
                    var seam = Vector3.up * .012f;
                    m.Quad("Honey", a, b, b + seam, a + seam, Vector3.back);
                    Vector3 top = new Vector3(a.x, 2.005f, depth);
                    var normal = Vector3.Cross(top - a, b - a).normalized;
                    m.Quad(cloth, a + seam, b + seam, new Vector3(b.x, 2.005f, depth), top, normal);
                }
            }
            foreach (int side in new[] { -1, 1 })
            {
                var end = new Vector3(side * 1.58f, 1.982f, -1.83f);
                m.Bow("Cranberry", end, .203f);
                m.Blob("Honey", end + Vector3.back * .036f, .027f);
            }
            m.Plain();
        }

        internal static TMPro.TextMeshPro Build(Transform cabin, StaticGltf source)
        {
            var batch = new FestiveLettering.Batch(cabin, "Winter market joinery") { Merge = false };
            var m = batch.Geometry;
            void Rail(string paint, float x, float y, float z, float width, float height, float depth)
                => m.Box(paint, new Vector3(x, y, z), new Vector3(width, height, depth));

            // Crossed ridge beams, carved brackets and two recessed counter panels.
            Valance(m);
            Rail("Chestnut", 0, 3.302f, -.789f, .085f, .102f, .106f);
            m.Star("Cranberry", new Vector3(0, 3.302f, -.84f), .195f, .024f, 0);
            m.Star("Star", new Vector3(0, 3.302f, -.863f), .146f, .012f, 0);
            Rail("Honey", 0, .678f, -1.543f, 2.8f, .018f, .023f);
            Rail("Honey", 0, .124f, -1.542f, 2.8f, .018f, .021f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6;
                var p = new Vector3(.153f * Mathf.Cos(a), .416f + .153f * Mathf.Sin(a), -1.609f);
                m.Blob(i % 3 == 0 ? "Star" : "Cranberry", p, .019f);
            }
            m.Fx(Warm);
            m.Bow("Cranberry", new Vector3(0, .266f, -1.618f), .21f);
            m.Bell("Honey", new Vector3(0, .235f, -1.646f), .049f);
            m.Plain();
            foreach (int side in new[] { -1, 1 })
            {
                m.Bar("Honey", new Vector3(side * .11f, 3.17f, -.747f),
                    new Vector3(side * 1.71f, 2.362f, -.747f), .019f, .014f);
                // Snowflake relief on each side of the name plate.
                m.Fx(Warm);
                m.Snowflake("Fresh snow", new Vector3(side * .963f, 2.51f, -.464f), .102f, 30);
                m.Plain();
                m.Blob("Honey", new Vector3(side * .963f, 2.51f, -.474f), .023f);
                // Painted fall of berries, a gilded drop and a cap on each post.
                var drop = new Vector3(side*1.44f, 1.151f, -1.548f);
                m.Fx(Warm);
                m.Bar("Honey", drop + Vector3.up*.392f, drop + Vector3.up*.105f, .013f, .013f);
                m.Star("Honey", drop + Vector3.up*.043f, .083f, .016f, 0);
                m.Star("Ivory", drop + new Vector3(0,.043f,-.017f), .046f, .009f, 0);
                m.Bell("Brass", drop - Vector3.up*.105f, .059f);
                m.Bow("Berry", drop - Vector3.up*.039f, .136f);
                for (int j=0; j<3; ++j)
                    m.Blob("Cranberry", drop + new Vector3((j-1)*.031f,.294f-.017f*(j%2),-.014f),.019f);
                m.Plain();
                float x = side * .87f;
                Rail("Wine", x, .4f, -1.513f, .775f, .416f, .019f);
                foreach (int edge in new[] { -1, 1 })
                {
                    Rail("Honey", x, .4f + edge * .182f, -1.526f, .733f, .012f, .009f);
                    Rail("Honey", x + edge * .36f, .4f, -1.526f, .012f, .354f, .009f);
                    m.Star("Honey", new Vector3(x + edge * .235f, .4f, -1.526f), .047f, .009f, 0);
                }
                m.Fx(Warm);
                m.Snowflake("Fresh snow", new Vector3(x, .4f, -1.534f), .148f, 30);
                m.Plain();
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

            // The red tie faces the open left side of the shop.
            m.Pose = Matrix4x4.TRS(new Vector3(.70f, .871f, 1.04f), Quaternion.Euler(0, 32, 0), Vector3.one);
            m.Bow("Cranberry", new Vector3(0, 0, -.044f), .112f);
            m.Blob("Honey", new Vector3(0, 0, -.068f), .013f);
            m.Pose = Matrix4x4.identity;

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
                var face = sign.Value + facing.Value * .012f + Vector3.down * .028f;
                m.Pose = Matrix4x4.TRS(face, Quaternion.LookRotation(-facing.Value), Vector3.one);
                foreach (int side in new[] { -1, 1 })
                    m.Blob("Honey", new Vector3(side * (size.x * .5f + .044f), -.05f, .005f), .021f);
                batch.Sign(new FestiveLettering.SignSpec
                {
                    Id = "stall sign_face", T = Treatment.Gingerbread, Text = MarketStallLife.Title,
                    At = face, Normal = facing.Value,
                    Width = size.x, Height = size.y, Depth = .024f, TextScale = 1.09f,
                    Board = FestiveLettering.Shape.Rounded, Deco = Ornament.None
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
