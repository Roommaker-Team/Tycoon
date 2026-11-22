using TMPro;
using Unhyeongung.Placement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private Material entranceGlass;

        private Material EntranceGlazing()
        {
            if (entranceGlass != null) return entranceGlass;
            entranceGlass = new Material(glass) { name = "Ground-floor entrance glass" };
            assets.Add(entranceGlass);
            if (entranceGlass.HasProperty("_PaneOpacity"))
            {
                entranceGlass.SetFloat("_PaneOpacity", .43f);
                entranceGlass.SetFloat("_Reflectivity", .76f);
                entranceGlass.SetFloat("_ReflectionMip", .65f);
            }
            else
            {
                // The URP Lit fallback keeps the lobby visible if the capture shader is unavailable.
                Color tint = entranceGlass.GetColor("_BaseColor");
                tint.a = .43f;
                entranceGlass.SetColor("_BaseColor", tint);
                entranceGlass.SetFloat("_Surface", 1f);
                entranceGlass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            entranceGlass.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            entranceGlass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            entranceGlass.SetInt("_ZWrite", 0);
            entranceGlass.SetOverrideTag("RenderType", "Transparent");
            entranceGlass.renderQueue = (int)RenderQueue.Transparent;
            return entranceGlass;
        }

        private void BuildSkHub()
        {
            var block = Group("SK Hub-inspired mixed-use facade");
            const float front = -81.2f, z = -7f, width = 25f;
            const float floorHeight = 2.92f;
            const int floors = 11;
            float parapet = 4.22f + floors * floorHeight;
            var pale = Material(concrete.shader, "SK Hub ivory spandrels", "#DDDCDC");
            var teal = Material(metal.shader, "SK Hub teal core", "#338B8C", smoothness: .31f);

            // A setback leaves a real lobby behind the clear street-level glazing.
            Box(granite, front - 17.4f, .12f, z, 31.2f, 4.1f, width, block);
            Box(granite, front - 16.5f, 3.45f, z, 33f, .77f, width);
            Box(pale, front - 16.5f, 4.22f, z, 33f, floors * floorHeight, width, block);
            Box(pale, front - 17.5f, parapet, z, 27f, 1.25f, width - 3f);
            for (int floor = 0; floor < floors; floor++)
            {
                float sill = 4.22f + floor * floorHeight;
                Box(shadedGlass, front + .015f, sill + .95f, z, .07f, 1.56f, width - .55f);
                Box(pale, front - 16.46f, sill, z, 33.9f, .97f, width + .8f);
                Box(metal, front + .23f, sill + .89f, z, .48f, .072f, width + .81f);
                for (int bay = 1; bay < 10; bay++)
                    Box(pale, front + .093f, sill + .94f, z - width / 2f + bay * width / 10f, .13f, 1.6f, .15f);
                foreach (int side in new[] { -1, 1 })
                {
                    float sideZ = z + side * (width / 2f + .03f);
                    Box(glass, front - 16.6f, sill + .94f, sideZ, 31.5f, 1.52f, .075f);
                    for (int bay = 1; bay < 9; bay++)
                        Box(pale, front - bay * 3.6f, sill + .92f, sideZ + side * .06f, .20f, 1.56f, .12f);
                }
            }
            Box(teal, front + .24f, 3.65f, z - 6.6f, .96f, parapet - 2.4f, 3.40f);
            Box(teal, front + .40f, 3.65f, z - 6.6f, .97f, parapet - 2.5f, 2.30f);
            Box(teal, front + .54f, 3.65f, z - 6.6f, .88f, parapet - 2.6f, 1.4f);
            Span(block, granite, front - 2.3f, -77.69f, z - width / 2f, z + width / 2f, .16f, .20f);
            for (int bay = 0; bay < 8; bay++)
            {
                float bayZ = z - width / 2f + (bay + .5f) * width / 8f;
                StreetLobbyPane(block, front - .19f, .18f, bayZ, width / 8f, 3.18f, bay == 3 || bay == 4);
            }
            Box(metal, front + .73f, 3.48f, z, 2.33f, .31f, 10.8f);
            // The lower street wing steps down between the tower and the welfare center.
            const float wingFront = -84.7f, wingZ = 11.65f, wingWidth = 12.3f;
            Box(masonry, wingFront - 7.65f, .12f, wingZ, 11.7f, 3.15f, wingWidth, block);
            Box(masonry, wingFront - 6.75f, 3.27f, wingZ, 13.5f, 4.25f, wingWidth, block);
            Box(pale, wingFront - 6.7f, 7.46f, wingZ, 13.9f, .26f, wingWidth + .24f);
            Box(shadedGlass, wingFront + .045f, 4.46f, wingZ, .12f, 1.56f, wingWidth - 1.1f);
            for (int bay = 0; bay < 4; bay++)
            {
                float bayZ = wingZ - wingWidth / 2f + (bay + .5f) * wingWidth / 4f;
                Box(metal, wingFront + .13f, 4.39f, bayZ, .08f, 1.7f, .10f);
                StreetLobbyPane(block, wingFront - .17f, .18f, bayZ, wingWidth / 4f, 3.10f, bay == 2);
            }
            Span(block, paving, wingFront - 1.84f, -77.69f, wingZ - wingWidth / 2f,
                wingZ + wingWidth / 2f, .155f, .20f);
            for (int band = 0; band < 3; band++)
                Box(concrete, wingFront + .16f, 3.38f + band * .28f, wingZ, .35f, .16f, wingWidth + .15f);
            FacadeSign(block, "SK HUB", new Vector3(front + .51f, parapet - .13f, z + 5.25f),
                9f, 1.12f, 270f, darkGlass.color);
            Flush(block);
        }

        private void BuildWelfareCenter()
        {
            var block = Group("Seoul Senior Welfare Center-inspired facade");
            const float front = -82.3f, z = 36f, width = 29f;
            const float floorHeight = 3.11f;
            const int bays = 8, upperFloors = 4;
            const float entranceZ = 42.2f;
            float height = 4.34f + upperFloors * floorHeight;
            float bayWidth = width / bays;
            var ivory = Material(concrete.shader, "Welfare center ivory floor bands", "#E2DFD4");
            var blueFrame = Material(metal.shader, "Welfare center blue enamel", "#456D79", smoothness: .37f);

            Box(lightStone, front - 12.7f, .13f, z, 20.6f, 4.21f, width, block);
            Box(granite, front - 11.5f, .13f, z, 23f, .70f, width, block);
            Box(ivory, front - 11.5f, 3.74f, z, 23f, .60f, width);
            Box(ivory, front - 11.5f, 4.34f, z, 23f, height - 4.34f, width, block);
            Box(ivory, front - 11.44f, height - .06f, z, 23.6f, .47f, width + .43f);
            Box(concrete, front - 13f, height + .4f, z + 2f, 13.5f, .95f, 16f);

            for (int floor = 0; floor < upperFloors; floor++)
            {
                float sill = 4.34f + floor * floorHeight;
                Box(ivory, front + .18f, sill - .06f, z, .56f, .59f, width + .14f);
                for (int bay = 0; bay < bays; bay++)
                {
                    float bayZ = z - width / 2f + (bay + .5f) * bayWidth;
                    Box(brick, front + .26f, sill + .53f, bayZ - bayWidth * .38f, .49f, 2.52f, bayWidth * .22f);
                    Box(blueFrame, front + .12f, sill + .55f, bayZ + .06f, .31f, 2.48f, .16f);
                    Box((bay + floor) % 3 == 0 ? glass : shadedGlass,
                        front + .047f, sill + .74f, bayZ + .51f, .08f, 2.14f, bayWidth * .56f);
                    Box(ivory, front + .13f, sill + 1.30f, bayZ + .51f, .13f, .11f, bayWidth * .58f);
                    Box(metal, front + .12f, sill + .74f, bayZ + .92f, .09f, 2.14f, .06f);
                }
                foreach (int side in new[] { -1, 1 })
                {
                    float edge = z + side * width / 2f;
                    Box(shadedGlass, front - 11.5f, sill + .91f, edge + side * .03f, 21.5f, 1.78f, .08f);
                    for (int i = 1; i <= 7; i++)
                        Box(brick, front - i * 2.86f, sill + .53f, edge + side * .11f, .53f, 2.52f, .27f);
                }
            }

            Span(block, paving, front - 2.4f, -77.69f, 21.5f, 50.5f, .155f, .21f);
            for (int bay = 0; bay < bays; bay++)
            {
                float bayZ = z - width / 2f + (bay + .5f) * bayWidth;
                Box(brick, front + .12f, .59f, bayZ - bayWidth / 2f, .51f, 3.74f, .62f);
                StreetLobbyPane(block, front - .085f, .83f, bayZ, bayWidth - .40f, 2.91f, bay == 5 || bay == 6);
            }
            const float landing = .83f;
            Span(block, granite, front - .2f, -79.09f, 38.9f, 46.3f, landing, landing);
            Box(blueFrame, front + 1.12f, 3.92f, entranceZ, 3.0f, .40f, 9.1f);
            foreach (float postZ in new[] { 38.1f, 46.2f })
                Box(blueFrame, -79.22f, landing, postZ, .17f, 3.1f, .17f, block);
            FacadeSign(block, "서울노인복지센터", new Vector3(front + 2.635f, 4.12f, entranceZ),
                7.7f, .48f, 270f, Color.white);
            Flush(block);

            // Mesh and collider live in the same tilted frame. The ends meet the paving and landing.
            const float startZ = 27.2f, run = 11.7f, clearWidth = 2.17f;
            float rise = landing - .155f;
            float length = Mathf.Sqrt(run * run + rise * rise);
            var ramp = new GameObject("Welfare center approach ramp").transform;
            ramp.SetParent(block, false);
            ramp.localPosition = new Vector3(-80.19f, .155f, startZ);
            ramp.localRotation = Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0, 0);
            Box(granite, 0, -.20f, length / 2f, clearWidth, .20f, length, ramp);
            foreach (float edge in new[] { -.99f, .99f })
            {
                Box(metal, edge, .85f, length / 2f, .065f, .07f, length, ramp);
                Box(metal, edge, .55f, length / 2f, .045f, .05f, length);
                for (int i = 0; i <= 6; i++)
                    Box(metal, edge, .01f, .07f + (length - .14f) * i / 6f, .055f, .86f, .055f);
            }
            Flush(ramp);
        }

        private void StreetLobbyPane(Transform block, float x, float sill, float z, float width, float height, bool door)
        {
            float half = width * .5f;
            var pane = SurfaceFor(EntranceGlazing());
            pane.Face(new Vector3(x, sill, z - half), new Vector3(x, sill + height, z - half),
                new Vector3(x, sill + height, z + half), new Vector3(x, sill, z + half), 0);
            Box(metal, x + .025f, sill, z - half, .13f, height, .10f);
            Box(metal, x + .025f, sill, z, .10f, height, .07f);
            Box(darkGlass, x + .03f, sill + height * .78f, z, .10f, .075f, width);
            Box(metal, x + .03f, sill, z, .10f, .08f, width);
            Box(metal, x + .03f, sill + height - .075f, z, .12f, .075f, width);
            // Lit interior surfaces and the secondary partitions show parallax through the entrance.
            Box(masonry, x - 1.0f, sill - .17f, z, 2.28f, .17f, width);
            Box(lightStone, x - 1.04f, sill + height, z, 2.2f, .15f, width);
            Box(door ? metal : lightStone, x - 1.5f, sill, z - half + .16f, .63f, height, .23f);
            if (door)
            {
                Box(metal, x + .14f, sill + .80f, z - .17f, .07f, .47f, .05f);
                Box(metal, x + .14f, sill + .80f, z + .17f, .07f, .47f, .05f);
            }
            else
            {
                Box(granite, x - 1.07f, sill + .66f, z, .73f, .17f, width * .72f);
                Box(darkGlass, x - 1.08f, sill + .05f, z, .42f, .63f, width * .50f);
            }
            var stop = block.gameObject.AddComponent<BoxCollider>();
            stop.center = new Vector3(x, sill + height / 2f, z);
            stop.size = new Vector3(.10f, height, width);
        }

        private void FacadeSign(Transform parent, string caption, Vector3 center, float width, float height,
            float yaw, Color ink)
        {
            var planner = root.GetComponentInParent<RoomPlannerUI>();
            if (planner == null || planner.Font == null) return;
            var sign = new GameObject(caption, typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            sign.transform.SetParent(parent, false);
            sign.transform.localPosition = center;
            sign.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            sign.font = planner.Font;
            sign.text = caption;
            sign.alignment = TextAlignmentOptions.Center;
            sign.enableAutoSizing = true;
            sign.fontSizeMin = 1;
            sign.fontSizeMax = 24;
            sign.textWrappingMode = TextWrappingModes.NoWrap;
            sign.rectTransform.sizeDelta = new Vector2(width, height);
            sign.color = ink;
        }

        private void BuildUrbanBlocks()
        {
            NearBuilding("Seoul Building - north of the gate", -30.5f, 69.5f, 18.5f, 16.8f, 6, masonry, 1, -1f);
            BuildDuksungCampus();
            BuildWesternHouse();
            BuildNakwonArcade();

            BuildDistrict("Ikseon-dong low roofs", 63f, -112f, 61f, 47f, 1, 7.1f);
            BuildDistrict("Insa-dong low street blocks", -100f, -88f, 58f, 53f, 2, 7.7f);
            BuildDistrict("Jongno and Cheonggyecheon street wall", -12f, -161f, 111f, 62f, 3, 8.5f);
            BuildDistrict("Jonggak and Gwancheol-dong", -124f, -188f, 80f, 81f, 4, 14.7f);
            BuildDistrict("Eastern Jongno streets", 77f, -165f, 87f, 78f, 5, 13.7f);
            BuildDistrict("Euljiro shops below the skyline", -27f, -250f, 177f, 73f, 6, 15.8f);
            BuildDistrict("Anguk west of Samil-daero", -112f, 122f, 69f, 44f, 7, 12.3f);
            BuildDistrict("Anguk east of Samil-daero", -23f, 122f, 46f, 44f, 10, 11.8f);
            BuildDistrict("Unni-dong and Yulgok-ro", 49f, 82f, 95f, 56f, 8, 14.5f);
            BuildDistrict("West of Samil-daero", -150f, 14f, 59f, 100f, 9, 14.2f);
        }

        private void BuildDuksungCampus()
        {
            var campus = Group("Duksung Unhyeon campus and Kyungwoon School");
            Span(campus, paving, -19f, 73f, -86f, -32f, .05f, .34f);
            CampusWing(campus, 3.4f, -50f, 24.5f, 13.8f, 4, masonry);
            CampusWing(campus, -10.5f, -57f, 12.6f, 14.6f, 3, lightStone);
            CampusWing(campus, 64.8f, -91f, 22.5f, 15f, 3, brick);
            CampusWing(campus, 73.2f, -62f, 22.5f, 15f, 3, masonry);

            // The open campus yard keeps a layered view between the two wings.
            Span(campus, planting, 19.6f, 35.4f, -61.5f, -37.4f, .125f, .26f);
            Span(campus, granite, 19.15f, 19.6f, -62f, -37f, .27f, .33f);
            Span(campus, granite, 35.4f, 35.85f, -62f, -37f, .27f, .33f);
            Span(campus, granite, 19.6f, 35.4f, -62f, -61.55f, .27f, .33f);
            Box(slate, 39.5f, .05f, -74f, 8.9f, 2.8f, 4.96f);
            Roof(greenRoof, 39.5f, 2.85f, -74f, 9.36f, 5.3f, .64f);
            for (int index = 0; index < 8; index++)
            {
                float x = -9.8f + index * 4.9f;
                Box(granite, x, -.02f, -33.2f, .23f, 1.07f, .23f, campus);
                if (index == 7 || index == 2) continue;
                Box(metal, x + 2.43f, .45f, -33.2f, 4.65f, .083f, .055f);
                Box(metal, x + 2.43f, .86f, -33.2f, 4.65f, .083f, .055f);
            }
            Flush(campus);
        }

        private void CampusWing(Transform campus, float x, float z, float width, float depth, int floors, Material walls)
        {
            float height = floors * 2.85f + .23f;
            float front = z + depth / 2f;
            Box(walls, x, -.08f, z, width, height, depth, campus);
            Box(concrete, x, height - .10f, z, width + .23f, .39f, depth + .25f);
            Box(metal, x + width * .29f, height, z - depth * .16f, width * .22f, .8f, depth * .51f);
            for (int floor = 0; floor < floors; floor++)
            {
                float bottom = .9f + floor * 2.85f;
                for (float bay = -width / 2f + 1.45f; bay < width / 2f - .9f; bay += 2.75f)
                {
                    Box(gardenGlass, x + bay, bottom, front + .04f, 1.92f, 1.32f, .10f);
                    Box(concrete, x + bay, bottom - .09f, front + .09f, 2.05f, .12f, .16f);
                    Box(metal, x + bay, bottom, front + .10f, .06f, 1.32f, .035f);
                }
            }
            Box(granite, x, .15f, front + .65f, width * .30f, .16f, 1.54f);
            Box(metal, x, 2.75f, front + .71f, width * .27f, .24f, 1.58f);
        }

        private void BuildWesternHouse()
        {
            var house = Group("Unhyeongung Western House");
            Span(house, paving, 55f, 82f, 2f, 26f, .05f, .34f);
            const float x = 68.5f, z = 14f, width = 13.5f, length = 18.5f, height = 7.18f;
            float front = x - width / 2f;
            Box(granite, x, .05f, z, width + .35f, .48f, length + .40f, house);
            Box(lightStone, x, .52f, z, width, height - .52f, length, house);
            Box(masonry, x, height - .20f, z, width + .43f, .36f, length + .48f);
            Roof(slate, x, height + .14f, z, width + .48f, length + .54f, 2.56f);
            Box(brick, x + 3.3f, height + 1.47f, z - 4.8f, .83f, 1.57f, .84f);
            Box(brick, x + 3.3f, height + 1.47f, z + 4.8f, .83f, 1.57f, .84f);
            Box(masonry, front - 1.15f, 3.93f, z, 2.4f, .25f, 12.5f);
            Box(metal, front - 2.24f, 4.18f, z, .094f, .74f, 12.32f);
            for (int bay = -3; bay <= 3; bay++)
            {
                float offset = bay * 2.28f;
                Box(masonry, front - .04f, .73f, z + offset - 1.05f, .22f, 6.20f, .18f);
                ArcadeWindow(front, 1.28f, z + offset, 1.39f, 1.49f);
                ArcadeWindow(front, 4.38f, z + offset, 1.32f, 1.39f);
            }
            Flush(house);
        }

        private void ArcadeWindow(float x, float bottom, float z, float width, float height)
        {
            Box(gardenGlass, x - .045f, bottom, z, .11f, height, width);
            Box(masonry, x - .126f, bottom - .10f, z, .18f, .12f, width + .29f);
            float radius = width / 2f;
            var center = new Vector3(x - .09f, bottom + height, z);
            var surface = SurfaceFor(gardenGlass);
            var trim = SurfaceFor(masonry);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 8f, b = (i + 1) * Mathf.PI / 8f;
                var start = new Vector3(0, Mathf.Sin(a), -Mathf.Cos(a));
                var end = new Vector3(0, Mathf.Sin(b), -Mathf.Cos(b));
                surface.Triangle(center, center + end * radius, center + start * radius, 0);
                trim.Face(center + start * radius, center + end * radius,
                    center + end * (radius + .15f), center + start * (radius + .15f), 0);
            }
        }

        private void BuildNakwonArcade()
        {
            var arcade = Group("Nakwon Arcade - raised over Samil-daero");
            const float x = -42f, z = -132f;
            Box(asphalt, -60f, -.28f, -116f, 20.0f, .26f, 44.0f);
            Line(paint, -65f, -108f, -.014f, .13f, 37.5f);
            Line(yellow, -60f, -108f, -.014f, .13f, 37.5f);
            foreach (float columnX in new[] { -72.5f, -47.5f, -34f, -21.0f, -9f })
            {
                Box(concrete, columnX, -.16f, z + 9f, 1.34f, 4.87f, 1.42f);
                Box(concrete, columnX, -.16f, z - 9f, 1.34f, 4.87f, 1.42f);
            }
            Box(masonry, x, 4.55f, z, 70f, 2.6f, 22.6f);
            Box(distantTrim, x, 5.41f, z + 11.32f, 68.5f, 1.45f, .11f);
            for (int panel = -13; panel <= 13; panel++)
                Box(metal, x + panel * 2.52f, 5.41f, z + 11.41f, .12f, 1.47f, .10f);
            Box(concrete, x, 7.03f, z, 70.6f, .36f, 23.0f);
            Box(distantLight, -17f, 7.39f, z, 24f, 5.40f, 17.2f);
            for (float y = 8.62f; y < 12.5f; y += 1.20f)
                Box(distantTrim, -17f, y, z, 24.1f, .38f, 17.3f);
            Flush(arcade);
        }

        private void BuildDistrict(string label, float centerX, float centerZ, float width, float depth, int seed,
            float maximumHeight)
        {
            var district = Group(label);
            var layout = new System.Random(seed);
            var walls = new[] { distantLight, distantStone, masonry, lightStone, concrete, granite, brick };
            var roofs = new[] { slate, greenRoof, metal, dustyRoof };
            const int columns = 5, rows = 3;
            float widthStep = width / columns, depthStep = depth / rows;
            Span(district, planting, centerX - width / 2f, centerX + width / 2f,
                centerZ - depth / 2f, centerZ + depth / 2f, -.11f, .24f);
            for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                if ((row + column * 2 + seed) % 9 == 0) continue;
                float x = centerX - width / 2f + (column + .5f) * widthStep + Variation(layout, -1.4f, 1.4f);
                float z = centerZ - depth / 2f + (row + .5f) * depthStep + Variation(layout, -1.9f, 1.9f);
                float w = widthStep * Variation(layout, .55f, .85f);
                float d = depthStep * Variation(layout, .52f, .82f);
                float h = Variation(layout, 3.65f, maximumHeight);
                Material wall = walls[layout.Next(walls.Length)];
                Material roof = roofs[layout.Next(roofs.Length)];
                Box(wall, x, -.10f, z, w, h, d);
                if ((row + column + seed) % 3 == 0)
                    Roof(roof, x, h - .1f, z, w + .32f, d + .32f, Variation(layout, .67f, 1.65f));
                else
                {
                    Box(roof, x, h - .19f, z, w + .20f, .23f, d + .20f);
                    Box(wall, x - w * .15f, h, z - d * .19f, w * .34f, .78f, d * .23f);
                }
                for (float floor = 1.15f; floor < h - .65f; floor += 2.62f)
                    for (float storefront = -w * .36f; storefront < w * .40f; storefront += 2.17f)
                    {
                        Box(distantTrim, x + storefront, floor, z + d * .5f + .028f, 1.33f, .94f, .07f);
                        Box(distantGlass, x + storefront, floor, z - d * .5f - .028f, 1.33f, .94f, .07f);
                    }
                Box(roof, x, 2.65f, z + d * .5f + .16f, w * .70f, .13f, .51f);
            }
            Flush(district);
        }

        private void Roof(Material material, float x, float y, float z, float width, float length, float rise)
        {
            var a = new Vector3(x - width / 2f, y, z - length / 2f);
            var b = new Vector3(x + width / 2f, y, z - length / 2f);
            var c = new Vector3(x + width / 2f, y, z + length / 2f);
            var d = new Vector3(x - width / 2f, y, z + length / 2f);
            var nearPeak = new Vector3(x, y + rise, z - length * .26f);
            var farPeak = new Vector3(x, y + rise, z + length * .26f);
            var surface = SurfaceFor(material);
            surface.Face(a, d, farPeak, nearPeak, 1);
            surface.Face(b, nearPeak, farPeak, c, 1);
            surface.Triangle(a, nearPeak, b, 1);
            surface.Triangle(d, c, farPeak, 1);
        }

        private static float Variation(System.Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
