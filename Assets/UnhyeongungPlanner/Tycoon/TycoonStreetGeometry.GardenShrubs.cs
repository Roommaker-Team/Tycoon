using UnityEngine;
using Random = System.Random;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private GameObject gardenDeciduousShrubs;
        private Material gardenOliveFoliage, gardenCopperFoliage;

        private void SetGardenShrubSeason(TycoonDayConditions.Season season)
        {
            if (gardenDeciduousShrubs == null) return;
            bool winter = season == TycoonDayConditions.Season.Winter;
            gardenDeciduousShrubs.SetActive(!winter);
            if (winter) return;

            bool spring = season == TycoonDayConditions.Season.Spring;
            bool autumn = season == TycoonDayConditions.Season.Autumn;
            gardenOliveFoliage.color = autumn ? new Color(.62f, .59f, .38f)
                : spring ? new Color(.69f, .79f, .44f) : new Color(.44f, .63f, .32f);
            gardenCopperFoliage.color = autumn ? new Color(.71f, .47f, .32f)
                : spring ? new Color(.72f, .78f, .48f) : new Color(.53f, .67f, .33f);
        }

        // Branches stay below the crowns and remain visible when the deciduous leaves fall.
        // The whole garden uses four renderers regardless of how many shrubs the beds contain.
        private sealed class GardenShrubArt
        {
            private readonly TycoonStreetGeometry geometry;
            private readonly TycoonOperationConfig config;
            private readonly PlantMesh timber = new(), evergreenLeaves = new(), olive = new(), copper = new();

            public GardenShrubArt(TycoonStreetGeometry geometry, TycoonOperationConfig config)
            {
                this.geometry = geometry;
                this.config = config;
            }

            public void Add(Vector3 feet, float radiusX, float radiusZ, float height, int seed, bool evergreen)
            {
                var random = new Random(seed);
                bool full = evergreen || random.NextDouble() < .62;
                var spread = new Vector3(radiusX * (full ? 1.15f : .96f), height, radiusZ);
                Vector3 Point(Vector3 unitPoint) => feet + Vector3.Scale(unitPoint, spread);
                float phase = Variation(random, 0f, 6.28f);
                var mainColor = random.Next(5) < 2 ? olive : copper;
                float twigWidth = Mathf.Clamp(height * .017f, .008f, .021f);
                int stems = full ? random.Next(9, 12) : random.Next(5, 8);
                var lean = new Vector3(Mathf.Cos(phase), 0f, Mathf.Sin(phase)) * Variation(random, .07f, .15f);

                for (int i = 0; i < stems; i++)
                {
                    float angle = phase + i * 2.40f + Variation(random, -.16f, .16f);
                    var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    var tangent = new Vector3(-radial.z, 0f, radial.x);
                    // Shorter outside canes and taller inner leaders make an uneven, pruned crown.
                    float reach = i % 3 == 0 ? Variation(random, .19f, .53f) : Variation(random, .54f, .85f);
                    float rise = 1.03f - reach * Variation(random, .24f, full ? .75f : .57f);
                    var origin = radial * Variation(random, .07f, full ? .39f : .25f);
                    var offset = tangent * Variation(random, -.15f, .15f);
                    var knee = origin + radial * (reach * .12f) + offset + Vector3.up * rise * Variation(random, .18f, .41f);
                    var fork = radial * reach * .67f + lean + offset * .58f
                        + Vector3.up * rise * Variation(random, .47f, .71f);
                    timber.Limb(Point(origin), Point(knee), twigWidth, twigWidth * .71f);
                    timber.Limb(Point(knee), Point(fork), twigWidth * .73f, twigWidth * .42f);

                    // Horizontal shoots lower down fill out dense individuals. On the airier forms,
                    // only the odd surviving shoot breaks up the line of exposed grey canes.
                    if (full || i % 3 == 0)
                    {
                        int side = i % 2 == 0 ? 1 : -1;
                        var basePoint = Vector3.Lerp(knee, fork, Variation(random, .13f, .64f));
                        var end = basePoint + radial * Variation(random, .10f, .23f)
                            + tangent * (side * Variation(random, .17f, .32f)) + Vector3.up * Variation(random, .035f, .16f);
                        timber.Limb(Point(basePoint), Point(end), twigWidth * .45f, twigWidth * .13f);
                        int count = full ? 5 : 3;
                        for (int shoot = 0; shoot < count; shoot++)
                        {
                            var start = Vector3.Lerp(basePoint, end, (shoot + 1f) / count);
                            LeafSprig(start, angle + side * (shoot - 1) * .64f, .94f);
                        }
                    }

                    for (int arm = -1; arm <= 1; arm++)
                    {
                        var tip = radial * reach + tangent * (arm * Variation(random, .12f, .30f)) + lean
                            + Vector3.up * (rise * Variation(random, .76f, .99f));
                        timber.Limb(Point(fork), Point(tip), twigWidth * .43f, twigWidth * .14f);
                        for (int shoot = 0; shoot < 4; shoot++)
                        {
                            float direction = angle + (shoot - 1.5f) * .99f + Variation(random, -.42f, .42f);
                            var start = Vector3.Lerp(fork, tip, .19f + shoot * .225f);
                            LeafSprig(start, direction, full ? 1.13f : .88f);
                        }
                    }
                }

                void LeafSprig(Vector3 start, float direction, float scale)
                {
                    var outwards = new Vector3(Mathf.Cos(direction), 0f, Mathf.Sin(direction));
                    var growth = outwards * Variation(random, .13f, .24f) + Vector3.up * Variation(random, .08f, .24f);
                    var blade = Vector3.Scale(growth, spread) * scale;
                    float width = (.16f * (radiusX + radiusZ) + .11f * height) * Variation(random, .82f, 1.19f) * scale;
                    var color = evergreen ? evergreenLeaves : random.Next(6) == 0 ? olive : mainColor;
                    color.Spray(Point(start), blade, width, direction + Variation(random, .70f, 1.55f));
                }
            }

            public void Finish(Transform garden)
            {
                var wood = geometry.Material(geometry.planting.shader, "Garden shrub branches", "#A29583", config.MineralPlaster);
                var texture = MakeSpray();
                geometry.assets.Add(texture);
                var evergreen = geometry.LeafSpray(geometry.planting.shader, texture, "Garden evergreen leaves", "#67814E");
                geometry.gardenOliveFoliage = geometry.LeafSpray(geometry.planting.shader, texture, "Garden shrub olive foliage", "#ACA15B");
                geometry.gardenCopperFoliage = geometry.LeafSpray(geometry.planting.shader, texture, "Garden shrub copper foliage", "#CA754F");
                geometry.gardenDeciduousShrubs = new GameObject("Garden deciduous shrubs");
                var seasonal = geometry.gardenDeciduousShrubs.transform;
                seasonal.SetParent(garden, false);
                FinishMesh(timber, wood, garden);
                FinishMesh(evergreenLeaves, evergreen, garden);
                FinishMesh(olive, geometry.gardenOliveFoliage, seasonal);
                FinishMesh(copper, geometry.gardenCopperFoliage, seasonal);
                geometry.SetGardenShrubSeason(TycoonDayConditions.Season.Autumn);
            }

            private void FinishMesh(PlantMesh batch, Material material, Transform parent)
            {
                var mesh = batch.Create(material.name);
                geometry.assets.Add(mesh);
                AddMesh(parent, mesh, material, true);
            }

            // A single shared cutout. Elliptical pointed leaves grow in pairs on three sprays;
            // the lighter centre vein and the darker underside keep individual leaves legible up close.
            private static Texture2D MakeSpray()
            {
                const int size = 128;
                var pixels = new Color32[size * size];
                System.Array.Fill(pixels, new Color32(150, 151, 130, 0));
                var random = new Random(8002);
                var root = new Vector2(62f, 4f);
                Shoot(root, new Vector2(65f, 120f), 7, 1f);
                Shoot(new Vector2(63f, 30f), new Vector2(18f, 86f), 5, .83f);
                Shoot(new Vector2(64f, 45f), new Vector2(113f, 92f), 5, .86f);
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
                {
                    name = "Palace garden small-leaved twig", wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear, anisoLevel = 2
                };
                texture.SetPixels32(pixels);
                texture.Apply(true, true);
                return texture;

                void Shoot(Vector2 from, Vector2 to, int pairs, float scale)
                {
                    var axis = (to - from).normalized;
                    var sideways = new Vector2(-axis.y, axis.x);
                    PaintBlade(from, to, 1.25f * scale, .53f, false);
                    for (int leaf = 0; leaf < pairs; leaf++)
                    {
                        float t = .14f + leaf * .72f / (pairs - 1);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            var basePoint = Vector2.Lerp(from, to, t + Variation(random, -.035f, .035f));
                            float length = (1f - t * .43f) * scale * Variation(random, 18f, 26f);
                            var direction = (axis * Variation(random, .40f, .95f) + sideways * side).normalized;
                            PaintBlade(basePoint, basePoint + direction * length,
                                length * Variation(random, .18f, .25f), Variation(random, .65f, .99f), true);
                        }
                    }
                }

                void PaintBlade(Vector2 from, Vector2 to, float halfWidth, float shade, bool leaf)
                {
                    var axis = to - from;
                    float length = axis.magnitude;
                    axis /= length;
                    var across = new Vector2(-axis.y, axis.x);
                    int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(from.x, to.x) - halfWidth - 1f));
                    int right = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(from.x, to.x) + halfWidth + 1f));
                    int bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(from.y, to.y) - halfWidth - 1f));
                    int top = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(from.y, to.y) + halfWidth + 1f));
                    for (int y = bottom; y <= top; y++)
                    for (int x = left; x <= right; x++)
                    {
                        var offset = new Vector2(x, y) - from;
                        float t = Vector2.Dot(offset, axis) / length;
                        if (t < 0f || t > 1f) continue;
                        float side = Vector2.Dot(offset, across);
                        float width = leaf ? halfWidth * Mathf.Sin(Mathf.PI * t) : halfWidth * (1f - .64f * t);
                        float opacity = Mathf.Clamp01(width - Mathf.Abs(side) + .65f);
                        if (opacity <= 0f) continue;
                        float light = shade * (side < 0f ? .86f : 1f);
                        if (leaf && Mathf.Abs(side) < .68f) light = Mathf.Min(1f, light * 1.2f);
                        int i = y * size + x;
                        var tint = new Color32((byte)(245f * light), (byte)(248f * light), (byte)(219f * light), 255);
                        var color = Color32.Lerp(pixels[i], tint, opacity);
                        color.a = (byte)Mathf.Max(pixels[i].a, Mathf.RoundToInt(255f * opacity));
                        pixels[i] = color;
                    }
                }
            }
        }
    }
}
