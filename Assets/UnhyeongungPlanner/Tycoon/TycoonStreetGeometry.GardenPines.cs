using UnityEngine;
using Random = System.Random;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private void AddGardenPine(Transform walk, Vector3 feet, int seed, float yaw, float scale,
            Material bark, Material needles)
        {
            var tree = new GameObject("Palace garden tree").transform;
            tree.SetParent(walk, false);
            tree.localPosition = feet;
            tree.localRotation = Quaternion.Euler(0, yaw, 0);
            tree.localScale = Vector3.one * scale;
            var wood = new PlantMesh();
            var foliage = new PlantMesh();
            var random = new Random(seed);
            float turn = Variation(random, -.72f, .78f);
            var baseFoot = new Vector3(0, -.04f, 0);
            var lower = new Vector3(-.10f, 1.36f, -.14f);
            var fork = new Vector3(.35f + turn * .3f, 2.72f, -.84f);
            var shoulder = new Vector3(1.14f + turn, 3.68f, -1.02f);
            var crook = new Vector3(1.61f + turn, 4.59f, -.57f);
            var leader = new Vector3(1.35f + turn, 5.68f, -.89f);
            var top = new Vector3(1.93f + turn, 6.86f, -1.27f);
            Limb(baseFoot, lower, .42f, .32f);
            Limb(lower, fork, .33f, .28f);
            Limb(fork, shoulder, .28f, .23f);
            Limb(shoulder, crook, .24f, .18f);
            Limb(crook, leader, .19f, .13f);
            Limb(leader, top, .14f, .054f);

            // Keep the low trunk solid in the raised bed. The walk starts below the spreading boughs.
            var solid = tree.gameObject.AddComponent<CapsuleCollider>();
            solid.center = (baseFoot + lower) * .5f;
            solid.height = 1.85f;
            solid.radius = .33f;
            var upper = new GameObject("Leaning pine trunk").transform;
            upper.SetParent(tree, false);
            upper.localPosition = (lower + shoulder) * .5f;
            upper.localRotation = Quaternion.FromToRotation(Vector3.up, shoulder - lower);
            var upperSolid = upper.gameObject.AddComponent<CapsuleCollider>();
            upperSolid.height = Vector3.Distance(lower, shoulder) + .4f;
            upperSolid.radius = .26f;

            // The two low, nearly horizontal limbs in the field views cast long shadows with gaps
            // between them. The remaining crown grows in shorter tiers around the higher trunk.
            Bough(fork, -83f, 5.22f, .21f);
            Bough(shoulder, -132f, 4.08f, .18f);
            Bough(shoulder,  94f, 3.22f, .17f);
            Bough(crook,   -29f, 3.76f, .16f);
            Bough(crook,   168f, 3.62f, .14f);
            Bough(leader,   48f, 3.07f, .13f);
            Bough(leader, -105f, 2.75f, .12f);
            Bough(top,     -15f, 1.66f, .085f);
            Bough(top,     147f, 1.58f, .074f);
            var timber = wood.Create("Crooked red pine trunk and boughs");
            var sprays = foliage.Create("Red pine needle clusters");
            assets.Add(timber);
            assets.Add(sprays);
            AddMesh(tree, timber, bark, true);
            AddMesh(tree, sprays, needles, true);

            void Limb(Vector3 start, Vector3 end, float radius, float endRadius)
            {
                var direction = (end - start).normalized;
                wood.Limb(start - direction * radius * .22f, end + direction * endRadius * .35f, radius, endRadius);
            }

            void Bough(Vector3 origin, float bearing, float reach, float radius)
            {
                float angle = (bearing + Variation(random, -8f, 8f)) * Mathf.Deg2Rad;
                var axis = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var side = new Vector3(-axis.z, 0f, axis.x);
                var bend = origin + axis * (reach * .42f) + side * Variation(random, -.39f, .39f)
                           + Vector3.up * Variation(random, .03f, .43f);
                Limb(origin, bend, radius, radius * .70f);
                for (int arm = -1; arm <= 1; arm++)
                {
                    var elbow = bend + axis * (reach * Variation(random, .20f, .31f))
                                + side * (arm * reach * .23f) + Vector3.up * Variation(random, .15f, .53f);
                    Limb(bend, elbow, radius * .66f, radius * .28f);
                    for (int finger = -1; finger <= 1; finger++)
                    {
                        var tip = elbow + axis * (reach * Variation(random, .22f, .35f))
                                  + side * ((finger * .20f + arm * .11f) * reach)
                                  + Vector3.up * Variation(random, .29f, .80f);
                        Limb(elbow, tip, radius * .30f, .015f);
                        var lateral = Vector3.Lerp(elbow, tip, .54f);
                        var smallFork = lateral + side * Variation(random, -.49f, .49f) + Vector3.up * .26f;
                        Limb(lateral, smallFork, .028f, .009f);
                        NeedleCluster(smallFork, .71f);
                        NeedleCluster(tip, 1f);
                    }
                }
            }

            void NeedleCluster(Vector3 twigTip, float size)
            {
                float phase = Variation(random, 0f, Mathf.PI * 2f);
                for (int shoot = 0; shoot < 9; ++shoot)
                {
                    float a = phase + shoot * 2.40f;
                    var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var direction = radial * Variation(random, .42f, .90f) + Vector3.up * Variation(random, -.16f, .57f);
                    foliage.Spray(twigTip - direction * (.13f * size), direction * size,
                        Variation(random, .54f, .81f) * size, a + Variation(random, .70f, 1.43f));
                }
            }
        }

        // A small, shared cutout depicts a woody shoot with paired needles. Its transparent spaces
        // are used by the same URP shadow pass as the visible crown.
        private Texture2D PineSprig()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            var transparent = new Color32(65, 83, 41, 0);
            System.Array.Fill(pixels, transparent);
            var random = new Random(8002);
            var twig = new Color32(108, 82, 50, 255);
            var deep = new Color32(43, 63, 34, 255);
            var sunlit = new Color32(144, 155, 81, 255);
            var basePoint = new Vector2(62, 2);
            var end = new Vector2(67, 118);
            Draw(basePoint, end, twig, 1.28f);
            for (int i = 0; i < 13; i++)
            {
                float t = .07f + i * .063f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var origin = Vector2.Lerp(basePoint, end, t + Variation(random, -.026f, .026f));
                    float spread = (1f - t * .82f) * Variation(random, 28f, 45f);
                    var bud = origin + new Vector2(side * spread, Variation(random, 9f, 18f));
                    Draw(origin, bud, twig, .85f);
                    for (int j = 0; j < 15; ++j)
                    {
                        var node = Vector2.Lerp(origin, bud, Variation(random, .16f, 1f));
                        float length = Mathf.Lerp(17f, 8f, t) * Variation(random, .77f, 1.17f);
                        float angle = Variation(random, -.38f, 1.57f);
                        var colour = Color32.Lerp(deep, sunlit, Variation(random, .06f, .90f));
                        for (int pair = 0; pair < 2; pair++)
                        {
                            var direction = new Vector2(side * Mathf.Cos(angle), Mathf.Sin(angle));
                            Draw(node, node + direction * length, colour, .78f);
                            angle += .26f;
                        }
                    }
                }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
                { name = "Red pine needle shoot", wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear, anisoLevel = 2 };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            assets.Add(texture);
            return texture;

            void Draw(Vector2 from, Vector2 to, Color32 color, float radius)
            {
                int samples = Mathf.CeilToInt(Vector2.Distance(from, to) * 1.4f);
                for (int i = 0; i <= samples; ++i)
                {
                    var p = Vector2.Lerp(from, to, (float)i / samples);
                    int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y);
                    for (int y = cy - 1; y <= cy + 2; y++)
                    for (int x = cx - 1; x <= cx + 2; x++)
                    {
                        if (x < 0 || y < 0 || x >= size || y >= size) continue;
                        float coverage = Mathf.Clamp01(radius + .5f - Vector2.Distance(p, new Vector2(x, y)));
                        if (coverage <= 0) continue;
                        int idx = y * size + x;
                        var c = Color32.Lerp(pixels[idx], color, coverage);
                        c.a = (byte)Mathf.Max(pixels[idx].a, Mathf.RoundToInt(255f * coverage));
                        pixels[idx] = c;
                    }
                }
            }
        }
    }
}
