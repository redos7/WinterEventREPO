using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed partial class Dawn
        {
            static readonly int ShowId = Shader.PropertyToID("_Show");
            static readonly Vector3[] lightOf = {
                new(1,.25f,.08f), new(.71f,.24f,1), new(.1f,.88f,.66f),
                new(1,.24f,.44f), new(1,.59f,.14f)
            };
            readonly MaterialPropertyBlock emission = new();
            readonly Transform[] skies = new Transform[2], silk = new Transform[5], seals = new Transform[5];
            readonly Transform[] circles = new Transform[5];
            readonly Transform[,] wisps = new Transform[5, 3];
            Transform moth, leftWing, rightWing, gift, tail, ribbon, wave, cradle, drop;
            Material aurora, gleam;
            bool unfurled;

            internal bool Display(int state)
            {
                bool dressed = state != 2 && (state == 1 || unfurled);
                cradle.gameObject.SetActive(!dressed);
                drop.gameObject.SetActive(!dressed && state == 0);
                return dressed;
            }

            void MakeProcession()
            {
                aurora = new Material(night) { name = "Northern silk", renderQueue = 2870 };
                made.Add(aurora);
                aurora.SetInt("_Dst", (int)BlendMode.One);
                aurora.SetFloat("_Write", 0);
                var breeze = Paint("HighGlow", "Thermals");
                breeze.SetFloat(ShowId, .63f);
                for (int i = 0; i < skies.Length; i++)
                    skies[i] = Put("@Veil" + i, root, Vector3.zero, aurora);
                for (int i = 0; i < silk.Length; i++)
                {
                    silk[i] = Put("Lanterns", root, Vector3.zero);
                    Put("*Lanterns", silk[i], Vector3.zero);
                    float a = i * Mathf.PI * .4f;
                    seals[i] = Put("Seal", root, summit + new Vector3(Mathf.Sin(a)*1.53f,.034f,Mathf.Cos(a)*1.53f));
                    Put("*Spark", seals[i], Vector3.up * .07f);
                    circles[i] = Put("*Halo of the sun", root, buds[i] + Vector3.up * .07f, breeze);
                    for (int j = 0; j < 3; ++j) wisps[i,j] = Put("*Spark", circles[i], Vector3.zero, breeze);
                }
                moth = Put("*Spark", root, Vector3.zero);
                leftWing = Put("Wing", moth, Vector3.zero);
                rightWing = Put("Wing", moth, Vector3.zero);
                leftWing.localScale = new Vector3(-1, 1, 1);

                gift = Put("Key", root, Vector3.zero);
                cradle = Put("Cradle", root, Stand);
                drop = Put("Drop", root, Stand + Vector3.up * 1.14f);
                Put("*Motes", drop, Vector3.down*.4f);
                Put("*Spark", drop, Vector3.up*.53f);
                Put("*Motes", gift, Vector3.zero);
                Put("*Spark", gift, Vector3.up * .82f);
                tail = Put("*Ember trail", root, Vector3.zero);
                gleam = Paint("HighGlow", "Gift of the bird");
                ribbon = Put("*Ribbon", root, Stand, gleam);
                wave = Put("*Halo of the sun", root, Stand, gleam);
            }

            // Each group rises from beyond its own branch and leaves through the sky dome.
            // The clock is shared, so a late arrival sees the same lanterns, even mid-ascent.
            void ReleaseLanterns(int i, float t, float opened)
            {
                bool lit = opened >= 0;
                var group = silk[i];
                if (seals[i].gameObject.activeSelf != lit) seals[i].gameObject.SetActive(lit);
                bool rising = opened > .58f && opened < 38;
                if (group.gameObject.activeSelf != rising) group.gameObject.SetActive(rising);
                if (!lit) return;
                seals[i].localRotation = Quaternion.Euler(0, 18 * t + 72 * i, 0);
                seals[i].localScale = Vector3.one * Ease(opened * 2);
                if (!rising) return;
                var outward = new Vector3(buds[i].x, 0, buds[i].z).normalized;
                var wind = Vector3.Cross(Vector3.up, outward);
                float u = opened - .58f;
                group.localPosition = buds[i] + outward * (7 + .71f*u) + wind * (3*Mathf.Sin(.32f*u) - 6)
                    + Vector3.up * (u*1.85f - 5 + .46f*Mathf.Sin(2*t+i));
                group.localRotation = Quaternion.Euler(0, 6*t+i*72, 0);
                group.localScale = Vector3.one * (Ease(u) * Ease((38 - opened)*.36f));
            }

            // A single winged light leaves the flower on the note, crosses the bridge and
            // circles the next flower. On the last pair of bridges it pauses at the elbow.
            void Lead(float t, float elapsed, int next)
            {
                var up = Vector3.up;
                var start = next == 0 ? spawn + up*1.4f : flowers[next-1].At + up*.78f;
                var goal = next == 5 ? summit + new Vector3(-2.65f,1.29f,1.72f) : flowers[next].At + up*1.08f;
                var pad = next == 0 ? spawn : buds[next-1];
                var to = next == 0 ? buds[0] : Landing(next - 1);
                float u = Mathf.Clamp01((elapsed-.27f) / (next == 0 ? 3.4f : 4.15f));
                float v = next == 5 ? Ease((elapsed-4.42f)/2.3f) : 0;
                float glide = next == 5 ? v : u;
                var a = Vector3.Lerp(start, pad + up*1.55f, Ease(u*4));
                var b = Vector3.Lerp(to + up*1.55f, goal, next == 5 ? 0 : Ease((u-.78f)*4.55f));
                var p = Vector3.Lerp(Vector3.Lerp(a, b, u), goal, v);
                var side = Vector3.Cross(up, to-pad).normalized;
                float lean = Mathf.Sin(elapsed*4.2f);
                p += side * (.33f * lean) + up * (.14f * Mathf.Sin(5*t));
                p += new Vector3(Mathf.Cos(t*2),0,Mathf.Sin(t*2)) * (.54f * Ease(glide));
                moth.localPosition = p;
                var eye = Camera.main;
                if (eye && (eye.transform.position - moth.position).sqrMagnitude < 1.1f)
                    moth.gameObject.SetActive(false);
                moth.localRotation = Quaternion.LookRotation(Vector3.Lerp(to-pad, summit-to, v))
                    * Quaternion.Euler(-12 + 8*lean, 24*lean + 75*Mathf.Sin(2*t)*glide, 15*lean);
                float beat = 21 + 51*Mathf.Sin(23*t);
                leftWing.localRotation = Quaternion.Euler(0,0,-beat);
                rightWing.localRotation = Quaternion.Euler(0,0,beat);
                Lamp(6, p, 3.8f, new Vector3(.13f,.59f,.48f));
            }

            // As the bird bows, its breast jewel sheds the same quill that opened the door.
            // Only the wardrobe snapshot controls ownership and whether the stand is empty.
            static Vector3 Offering(float u, Vector3 target)
            {
                float arc = Mathf.Sin(u * Mathf.PI);
                return Vector3.Lerp(new Vector3(.1f,29.3f,-1.1f), target, Ease(u)) +
                    new Vector3(-1.15f * arc, 1.48f * arc + .29f * Mathf.Sin(u*12)*arc, -1.35f * arc);
            }
            void Offer(float age, float t)
            {
                int state = FineryKin.Stands(4);
                unfurled = age >= 11.94f;
                drop.localPosition = Stand + Vector3.up * (1.14f+.084f*Mathf.Sin(t*2));
                drop.localRotation = Quaternion.Euler(0, t * 48, 0);
                drop.localScale = Vector3.one * (1-Ease((age-11.63f)/.32f));
                bool falling = state == 0 && age >= 10.42f && age < 12;
                bool burst = state != 2 && age >= 11.54f && age < 13.32f;
                gift.gameObject.SetActive(falling);
                tail.gameObject.SetActive(falling);
                ribbon.gameObject.SetActive(burst);
                wave.gameObject.SetActive(burst);
                if (falling)
                {
                    var at = Stand + Vector3.up * .83f;
                    float u = Mathf.Clamp01((age-10.42f)/1.58f);
                    var p = Offering(u, at);
                    gift.localPosition = p;
                    gift.localRotation = Quaternion.Euler(16*Mathf.Sin(13*u), 43*u, 34*Mathf.Sin(9*u)-22);
                    gift.localScale = Vector3.one * (1.48f * Ease(u*7) * Ease((1-u)*9));
                    tail.localPosition = p;
                    tail.localRotation = Quaternion.LookRotation(Offering(u+.005f,at)-Offering(u-.005f,at));
                }
                float shine = burst ? Ease((age-11.54f)*2.55f) * Ease((13.32f-age)*.87f) : 0;
                if (burst)
                {
                    float u = (age-11.54f)/1.78f;
                    gleam.SetFloat(ShowId, shine);
                    ribbon.localRotation = Quaternion.Euler(0, u*480, 0);
                    ribbon.localScale = new Vector3(.82f,.2f+Ease(u*3),.82f);
                    wave.localPosition = Stand + Vector3.up * (.17f+2.1f*Ease(u*1.8f));
                    wave.localScale = Vector3.one * (.28f + .98f*Ease(u*3));
                }
                Lamp(7, Stand + Vector3.up, 3.7f, new Vector3(1,.43f,.09f) * (.16f + shine*1.49f));
            }

            void Procession(float t, int clock, int[] row, int next, float age, float dawn)
            {
                aurora.SetColor("_Tint",new Color(1,1,1,(.71f+.058f*next)*(1-dawn)));
                for (int i=0;i<skies.Length;i++)
                {
                    skies[i].localRotation = Quaternion.Euler(0, t * (i == 0 ? .81f : -.52f), 0);
                    skies[i].localPosition = Vector3.up * (1.47f*Mathf.Sin(t*.46f+i));
                }
                moth.gameObject.SetActive(age < 0);
                if (age < 0) Lead(t, next == 0 ? Time.unscaledTime-arrived : PostRules.Age(clock,row[next-1]), next);
                else Lamp(6, summit, 1, Vector3.zero);
                Offer(age, t);
            }
        }
    }
}
