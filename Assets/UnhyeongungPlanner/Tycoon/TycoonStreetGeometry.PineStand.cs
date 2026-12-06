using UnityEngine;
using Random = System.Random;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private Material standBark, standOldNeedles, standNewNeedles;

        // Adjacent trees share their draw calls and foliage texture. No solid canopy volumes:
        // the outline, the distant view through the needles, and the cast shadows use the same shoots.
        private sealed class PineStand
        {
            private readonly TycoonStreetGeometry owner;
            private readonly Transform parent;
            private readonly PlantMesh wood = new(), shaded = new(), tips = new();

            public PineStand(TycoonStreetGeometry owner, TycoonOperationConfig config, Transform parent)
            {
                this.owner = owner;
                this.parent = parent;
                if (owner.standBark != null) return;
                var lit = owner.planting.shader;
                var scales = BarkScales();
                owner.assets.Add(scales);
                owner.standBark = owner.Material(lit, "Garden red pine scales", "#FFF3DF", scales, .06f);
                if (config.StreetBark != null)
                {
                    owner.standBark.SetTexture("_DetailAlbedoMap", config.StreetBark);
                    owner.standBark.SetTextureScale("_DetailAlbedoMap", new Vector2(2.0f, 1.40f));
                    owner.standBark.SetFloat("_DetailAlbedoMapScale", .12f);
                    owner.standBark.EnableKeyword("_DETAIL_SCALED");
                }
                var spray = NeedleSpray();
                owner.assets.Add(spray);
                owner.standOldNeedles = owner.LeafSpray(lit, spray, "Deep green pine sprays", "#A4B693");
                owner.standNewNeedles = owner.LeafSpray(lit, spray, "Sunlit pine tips", "#C1CDA1");
                owner.standOldNeedles.SetFloat("_Cutoff", .26f);
                owner.standNewNeedles.SetFloat("_Cutoff", .26f);
            }

            public void Add(Vector3 feet, int seed, float height, float spread, bool specimen = false)
            {
                var random = new Random(seed);
                float phase = Variation(random, 0f, 6.28f);
                Vector3 Axis(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 lean = Axis(phase) * spread * Variation(random, .27f, .64f);
                float girth = specimen ? height * .76f : height;
                float bend = specimen ? .44f : 1f;
                var trunk = new Vector3[7];
                for (int i = 0; i < trunk.Length; i++)
                {
                    float t = i / 6f;
                    trunk[i] = feet + Vector3.up * (height * t)
                        + lean * bend * (t + .33f * Mathf.Sin(t * 6f))
                        + Axis(phase + 1.61f) * (bend * spread * .21f * Mathf.Sin(t * 7.1f));
                    if (i > 0) Limb(trunk[i - 1], trunk[i], girth * (.044f - .0058f * (i - 1)),
                        girth * (.044f - .0058f * i));
                    if (i > 0 && trunk[i - 1].y < feet.y + 2.25f)
                    {
                        var section = new GameObject(specimen ? "Forecourt pine trunk" : "Pine trunk").transform;
                        section.SetParent(parent, false);
                        var segment = trunk[i] - trunk[i - 1];
                        section.localPosition = (trunk[i] + trunk[i - 1]) * .5f;
                        section.localRotation = Quaternion.FromToRotation(Vector3.up, segment);
                        var capsule = section.gameObject.AddComponent<CapsuleCollider>();
                        capsule.radius = girth * (.044f - .0058f * (i - .5f));
                        capsule.height = segment.magnitude + capsule.radius * 2f;
                    }
                }

                // A sun-grown Korean red pine has irregular layered boughs and needles at their ends.
                for (int bough = 0; bough < 16; bough++)
                {
                    float t = (specimen ? .40f + bough * .037f : .30f + bough * .044f)
                        + Variation(random, -.024f, .024f);
                    float angle = phase + bough * 2.40f + Variation(random, -.36f, .36f);
                    var axis = Axis(angle);
                    var side = Axis(angle + 1.571f);
                    float reach = spread * (.35f + .65f * Mathf.Sin((t - .18f) / .85f * Mathf.PI))
                        * Variation(random, .79f, 1.18f);
                    var origin = Vector3.Lerp(trunk[(int)(t * 6f)], trunk[(int)(t * 6f) + 1], t * 6f % 1f);
                    var knee = origin + axis * (reach * .39f) + side * Variation(random, -.25f, .25f)
                        + Vector3.up * (reach * Variation(random, -.14f, .11f));
                    Limb(origin, knee, girth * (.021f - .010f * t), reach * .022f);
                    for (int fan = -1; fan <= 1; fan++)
                    {
                        var elbow = knee + (axis * .30f + side * (fan * .21f)) * reach
                            + Vector3.up * (reach * Variation(random, .00f, .14f));
                        Limb(knee, elbow, reach * .024f, reach * .013f);
                        for (int twig = -1; twig <= 1; twig++)
                        {
                            var tip = elbow + (axis * Variation(random, .20f, .43f)
                                + side * (.22f * twig + .10f * fan)) * reach
                                + Vector3.up * (reach * Variation(random, .09f, .30f));
                            Limb(elbow, tip, reach * .014f, .009f);
                            float breadth = Mathf.Clamp(spread * Variation(random, .19f, .32f), .34f, 1.34f);
                            var pad = Vector3.Lerp(elbow, tip, .78f);
                            // Several sloping shoots make one rounded tuft, with a darker under-side.
                            for (int shoot = 0; shoot < 11; shoot++)
                            {
                                float a = angle + shoot * 2.40f + Variation(random, -.33f, .33f);
                                var radial = Axis(a);
                                var direction = (radial * Variation(random, .48f, .98f)
                                    + Vector3.up * Variation(random, -.22f, .72f)) * breadth;
                                var start = pad + radial * (breadth * Variation(random, .03f, .32f))
                                    + Vector3.up * (breadth * Variation(random, -.08f, .16f));
                                var foliage = direction.y > .24f * breadth && random.Next(3) != 0 ? tips : shaded;
                                foliage.Spray(start, direction, breadth * Variation(random, .73f, 1.09f), a + 1.57f);
                            }
                        }
                    }
                }
            }

            private void Limb(Vector3 a, Vector3 b, float ra, float rb)
            {
                var axis = (b - a).normalized;
                wood.Limb(a - axis * (.28f * ra), b + axis * (.30f * rb), ra, rb);
            }

            public void Finish()
            {
                Emit(wood, owner.standBark);
                Emit(shaded, owner.standOldNeedles);
                Emit(tips, owner.standNewNeedles);
                void Emit(PlantMesh batch, Material material)
                {
                    var mesh = batch.Create(material.name);
                    owner.assets.Add(mesh);
                    AddMesh(parent, mesh, material, true);
                }
            }

            private static Texture2D NeedleSpray()
            {
                const int size = 160;
                var pixels = new Color32[size * size];
                System.Array.Fill(pixels, new Color32(73, 92, 49, 0));
                var random = new Random(8038);
                var brown = new Color32(115, 90, 53, 255);
                var dark = new Color32(68, 91, 49, 255);
                var light = new Color32(170, 184, 110, 255);
                var root = new Vector2(80f, 5f);
                Shoot(root, new Vector2(79, 137), 1f);
                Shoot(new Vector2(77, 39), new Vector2(33, 98), .86f);
                Shoot(new Vector2(80, 57), new Vector2(124, 114), .89f);
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
                {
                    name = "Paired red pine needles", wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear, anisoLevel = 2
                };
                tex.SetPixels32(pixels);
                tex.Apply(true, true);
                return tex;

                void Shoot(Vector2 from, Vector2 to, float scale)
                {
                    var direction = (to - from).normalized;
                    var side = new Vector2(-direction.y, direction.x);
                    Stroke(from, to, brown, 1.35f);
                    for (int j = 0; j < 10; j++)
                    {
                        float t = .10f + j * .091f;
                        float sign = j % 2 == 0 ? 1f : -1f;
                        var fork = Vector2.Lerp(from, to, t);
                        var node = fork + side * (sign * (1f - .52f*t) * 19f * scale) + direction * (6.7f * scale);
                        Stroke(fork, node, brown, .92f);
                        // A pair of needles shares a fascicle. Project small, radiating fans around
                        // each bud, some seen in profile, rather than a flat row of leaf blades.
                        for (int pair = 0; pair < 30; pair++)
                        {
                            float angle = Variation(random, -2.65f, 2.65f);
                            float length = Variation(random, 12f, 30f) * scale;
                            var origin = Vector2.Lerp(fork, node, Variation(random, .34f, 1f));
                            var tone = Color32.Lerp(dark, light, Variation(random, .08f, .99f));
                            for (int needle = 0; needle < 2; needle++)
                            {
                                float a = angle + needle * .19f;
                                var axis = side * (Mathf.Sin(a)*sign) + direction * Mathf.Cos(a);
                                var mid = origin + axis * (length * .56f) + direction * 1.1f;
                                var end = origin + axis * length + direction * 3.1f + side * (sign * 3.8f);
                                Stroke(origin, mid, tone, .76f);
                                Stroke(mid, end, tone, .55f);
                            }
                        }
                    }
                }

                void Stroke(Vector2 from, Vector2 to, Color32 tint, float radius)
                {
                    int n = Mathf.CeilToInt(Vector2.Distance(from, to) * 1.25f);
                    for (int step = 0; step <= n; step++)
                    {
                        float fraction = (float)step / n;
                        var p = Vector2.Lerp(from, to, fraction);
                        int cx = Mathf.RoundToInt(p.x), cy = Mathf.RoundToInt(p.y);
                        for (int y = Mathf.Max(0, cy - 1); y <= Mathf.Min(size - 1, cy + 1); y++)
                        for (int x = Mathf.Max(0, cx - 1); x <= Mathf.Min(size - 1, cx + 1); x++)
                        {
                            float coverage = Mathf.Clamp01(radius * (1f - .27f * fraction) + .46f
                                - Vector2.Distance(p, new Vector2(x, y)));
                            if (coverage <= 0f) continue;
                            int index = y * size + x;
                            var c = Color32.Lerp(pixels[index], tint, coverage);
                            c.a = (byte)Mathf.Max(pixels[index].a, Mathf.RoundToInt(coverage * 255f));
                            pixels[index] = c;
                        }
                    }
                }
            }

            private static Texture2D BarkScales()
            {
                const int width = 128, height = 256;
                var pixels = new Color32[width * height];
                var crack = new Color32(90, 77, 62, 255);
                var old = new Color32(141, 128, 105, 255);
                var warm = new Color32(178, 129, 91, 255);
                var random = new Random(221);
                // Cylindrical noise coordinates make the circumference tile without a vertical seam.
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float angle = 2f * Mathf.PI * x / width;
                    float vy = y / (float)height;
                    float contour = Mathf.PerlinNoise(13f + Mathf.Cos(angle) * 1.9f + vy * 4f,
                        7f + Mathf.Sin(angle) * 1.9f + vy * 7.1f);
                    float fissures = Mathf.Abs(Mathf.Sin(9f*angle + 8.2f*contour
                        + 1.8f*Mathf.Sin(vy*6.28f + 2f*angle)));
                    float wear = Mathf.PerlinNoise(4f + Mathf.Cos(angle)*3.6f + vy*5.8f,
                        12f + Mathf.Sin(angle)*3.6f + vy*7.3f);
                    var scale = Color32.Lerp(old, warm, Mathf.Clamp01(4f * (wear-.37f)));
                    var tone = Color32.Lerp(crack, scale, Mathf.SmoothStep(0f, 1f, fissures * 3.2f));
                    int grain = random.Next(-9, 10);
                    tone.r = (byte)(tone.r + grain); tone.g = (byte)(tone.g + grain); tone.b = (byte)(tone.b + grain);
                    pixels[y*width+x] = tone;
                }
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
                    { name = "Grey and russet pine bark scales", wrapMode = TextureWrapMode.Repeat, anisoLevel = 2 };
                texture.SetPixels32(pixels);
                texture.Apply(true, true);
                return texture;
            }
        }
    }
}
