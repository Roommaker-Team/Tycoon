using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        private readonly Transform root, mappedEstate, street;
        private readonly Vector3 gate;
        private readonly TycoonFacadeReflections reflections;
        private readonly List<Object> assets = new();
        private readonly Material asphalt, paving, curb, paint, yellow, planting, darkGlass, metal, granite, concrete, lightStone;
        private readonly Material glass, shadedGlass, gardenGlass;
        private readonly Material distantGlass, distantLight, distantStone, distantTrim;
        private readonly Material masonry, brick, slate, greenRoof, dustyRoof, redReflector;
        internal const string NeighbourhoodRoofName = "Neighbourhood roof surface";
        private readonly Dictionary<(Material material, bool snowRoof), Surface> surfaces = new();

        public TycoonStreetGeometry(TycoonOperationConfig config, Transform parent, Vector3 gate, int cullingMask)
        {
            this.gate = TycoonSitePlan.StreetLocal(gate);
            root = new GameObject("Samil-daero and Seoul skyline").transform;
            root.SetParent(parent, true);
            mappedEstate = Group("Mapped frontage and neighbourhood");
            mappedEstate.localPosition = TycoonSitePlan.MapOffset;
            street = SurveyGroup("Samil-daero map frame");
            street.SetPositionAndRotation(TycoonSitePlan.StreetPoint(Vector3.zero), TycoonSitePlan.StreetRotation);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            asphalt = Material(lit, "Samil-daero asphalt", "#98999B", config.StreetAsphalt);
            paving = Material(lit, "Concrete sidewalk blocks", "#958F86", config.StreetPavers);
            curb = Material(lit, "Curb granite", "#9C9A91");
            paint = Material(lit, "Weathered white road paint", "#D3CFC0");
            yellow = Material(lit, "Road and tactile yellow", "#D4A752");
            planting = Material(lit, "Distant urban ground", "#64685D");
            glass = Window(config.FacadeGlassShader, lit, "Blue-grey facade glass", "#3C5867", .63f, 1.12f);
            shadedGlass = Window(config.FacadeGlassShader, lit, "Smoked facade glass", "#233945", .50f, 1.72f);
            gardenGlass = Window(config.FacadeGlassShader, lit, "Campus and arcade glass", "#344852", .53f, 1.56f);
            darkGlass = Material(lit, "Dark painted metal", "#232E35", smoothness: .31f);
            metal = Material(lit, "Facade and street metal", "#596067");
            granite = Material(lit, "Warm stone facade", "#B9A597", config.FacadeGranite,
                smoothness: .24f, normal: config.FacadeGraniteNormal);
            concrete = Material(lit, "Precast concrete facade", "#DBD8D5", config.PrecastPanels,
                normal: config.PrecastPanelsNormal);
            lightStone = Material(lit, "Mineral plaster facade", "#E4D5BF", config.MineralPlaster,
                smoothness: .08f, normal: config.MineralPlasterNormal);
            masonry = Material(lit, "Urban granite cladding", "#C1BDB9", config.FacadeGranite,
                smoothness: .22f, normal: config.FacadeGraniteNormal);
            brick = Material(lit, "Sienna street masonry", "#E4D8CF", config.ClayBrick,
                smoothness: .09f, normal: config.ClayBrickNormal);
            slate = Material(lit, "Slate roofs", "#585D64");
            greenRoof = Material(lit, "Green roof membrane", "#4D6459");
            dustyRoof = Material(lit, "Weathered red roofs", "#866E62");
            redReflector = Material(lit, "Red signal lens", "#963E35", smoothness: .55f);
            distantGlass = Material(lit, "Distant glass", "#73848C");
            distantLight = Material(lit, "Distant pale cladding", "#9CA5A7");
            distantStone = Material(lit, "Distant stone cladding", "#8B8E90");
            distantTrim = Material(lit, "Distant facade bands", "#65747C");

            BuildRoad(config);
            BuildOppositeBuildings();
            BuildUrbanBlocks();
            BuildDirectionalLandmarks();
            BuildSurveyTerrain(config);
            BuildGardenWalk(config);
            BuildSurveyBoundary();
            var surveyWood = config.PalaceTimber;
            BuildSurveyDetails(config, surveyWood);
            BuildEntranceCourt(config);
            BuildEntryBuildings(config);
            BuildIrodangPassage(config, surveyWood);
            BuildSkyline();
            BuildNamsan(config);
            if (config.FacadeGlassShader != null && config.FacadeGlassShader.isSupported)
                reflections = new TycoonFacadeReflections(root, cullingMask, glass, shadedGlass, gardenGlass, entranceGlass);
        }

        public void TickReflections() => reflections?.Tick();
        public void RefreshReflections() => reflections?.Refresh();

        public void Dispose()
        {
            RestoreSurveyBoundary();
            reflections?.Dispose();
            Object.Destroy(root.gameObject);
            foreach (var asset in assets) Object.Destroy(asset);
        }

        private void BuildRoad(TycoonOperationConfig config)
        {
            var section = StreetGroup("Samil-daero roadway and sidewalks");
            const float crossingZ = AngukCrossingZ, halfCrossing = 1.9f;
            var slabs = Material(asphalt.shader, "Palace sidewalk granite slabs", "#EAE9E4", config.PalaceSidewalkGranite);
            var roadway = new Surface();
            RoadBand(roadway, RoadSouthEnd, RoadNorthEnd, WestCurb, EastCurb, .014f, .014f);
            AddTerrainSurface(section, "Samil-daero road surface", roadway, asphalt);

            // The two one-way carriageways end at Yulgok-ro's angled three-way junction.
            var crossStreet = new Surface();
            const float west = -147f, east = 22f;
            Vector3 Junction(float x, float offset, float y) => new Vector3(x, y, YulgokZ(x) + offset);
            crossStreet.Face(Junction(west, -8f, .017f), Junction(west, 8f, .017f),
                Junction(east, 8f, .017f), Junction(east, -8f, .017f), 1);
            AddTerrainSurface(section, "Yulgok-ro", crossStreet, asphalt);
            var farWalk = new Surface();
            farWalk.Face(Junction(west, 8f, .155f), Junction(west, 13f, .155f),
                Junction(east, 13f, .155f), Junction(east, 8f, .155f), 1);
            AddTerrainSurface(section, "Yulgok-ro north sidewalk", farWalk, paving);

            PassageSidewalk(section, paving, false);
            PassageSidewalk(section, slabs, true);
            RoadBand(SurfaceFor(planting), RoadSouthEnd, AngukCrossingZ, z => -151f, WestBack, -.010f, -.010f);
            // Rigid building entrances meet the varying back of the sidewalk on a continuous stone apron.
            var forepavement = new Surface();
            RoadBand(forepavement, RoadSouthEnd, AngukCrossingZ, z => -99f, WestBack, .14f, .14f);
            AddTerrainSurface(section, "Opposite frontage apron", forepavement, paving);
            for (float x = WestCurb(crossingZ) + .65f; x < EastCurb(crossingZ) - .5f; x += .84f)
                Line(paint, x, crossingZ, .026f, .40f, halfCrossing * 2f);

            PlantedIsland(section, "South planted central island", new Vector2[] {
                new(-17.24f,-23.20f), new(-18.01f,-24.28f), new(-16.30f,-87.99f), new(-16.06f,-93.90f),
                new(-15.05f,-94.92f), new(-13.73f,-94.75f), new(-12.86f,-93.91f), new(-14.86f,-24.48f), new(-15.56f,-23.14f)
            });
            PlantedIsland(section, "Gate planted central island", new Vector2[] {
                new(-18.13f,66.87f), new(-19.47f,66.84f), new(-19.59f,64.32f), new(-17.55f,-6.33f),
                new(-17.12f,-7.80f), new(-16.08f,-7.84f), new(-15.44f,-6.59f), new(-17.77f,64.47f)
            });
            // The turning gap is south of the entrance; the planted island is continuous opposite the gate.
            for (float z = FirstIslandEnd + 1.1f; z + 1.2f < SecondIslandStart; z += 2.3f)
                RoadStroke(yellow, TycoonSitePlan.MedianEdgeX(z, false), z,
                    TycoonSitePlan.MedianEdgeX(z + 1.1f, true), z + 1.1f, .11f);

            foreach (bool northbound in new[] { true, false })
            {
                float CurbAt(float z) => TycoonSitePlan.CurbX(z, northbound);
                float InnerAt(float z) => TycoonSitePlan.MedianEdgeX(z, northbound);
                for (float z = RoadSouthEnd + 1f; z < crossingZ - 7f; z += 8f)
                {
                    for (int divider = 1; divider <= 2; divider++)
                    {
                        float fraction = divider / 3f;
                        float x0 = Mathf.Lerp(CurbAt(z), InnerAt(z), fraction);
                        float x1 = Mathf.Lerp(CurbAt(z + 3.15f), InnerAt(z + 3.15f), fraction);
                        RoadStroke(paint, x0, z, x1, z + 3.15f, .105f);
                    }
                }
                float inset = northbound ? -.20f : .20f;
                RoadBand(SurfaceFor(yellow), RoadSouthEnd, crossingZ - halfCrossing,
                    z => CurbAt(z) + inset - .055f, z => CurbAt(z) + inset + .055f, .026f, .026f);
                float arrowZ = northbound ? 76f : 33f;
                RoadArrow(TycoonSitePlan.LaneX(arrowZ, northbound, 1), arrowZ, northbound ? 1f : -1f);
            }
            float stopZ = crossingZ - 3.85f;
            RoadStroke(paint, TycoonSitePlan.MedianEdgeX(stopZ, true), stopZ, EastCurb(stopZ) - .25f, stopZ, .29f);

            // Gameplay positions are estate coordinates. Their lines follow the curb in the street frame.
            float queueLength = (config.QueueCapacity + 1) * TycoonVisitors.QueueSpacing;
            var queue = TycoonSitePlan.StreetLocal(config.QueueHead);
            var parking = TycoonSitePlan.StreetLocal(config.DeliveryParking);
            Line(curb, queue.x + .44f, queue.z - queueLength / 2f, .161f, .065f, queueLength);
            for (int i = 0; i < config.QueueCapacity; i++)
                Line(granite, queue.x - .38f, queue.z - i * TycoonVisitors.QueueSpacing, .161f, .30f, .075f);
            const float bayLength = 8.6f, bayWidth = 2.78f;
            foreach (float side in new[] { -1f, 1f })
            {
                Line(paint, parking.x + side * bayWidth / 2f, parking.z, .026f, .085f, bayLength);
                Line(paint, parking.x, parking.z + side * bayLength / 2f, .026f, bayWidth, .085f);
            }

            foreach (float z in new[] { -59f, -28f, 39f, 67f, 95f })
            {
                StreetLamp(EastCurb(z) + 1.25f, z, -1f);
                StreetLamp(WestCurb(z + 1.8f) - 6.6f, z + 1.8f, 1f);
            }
            TrafficSignals(crossingZ);
            BuildAngukWayfinding(section);
            Flush(section);
            BuildStreetPlanting(config);
            BuildSchoolFrontage(slabs);
        }

        private void TrafficSignals(float crossingZ)
        {
            // Korean urban intersections use horizontal, road-facing signal heads.
            float east = EastCurb(crossingZ), west = WestCurb(crossingZ);
            SignalArm(east + .13f, crossingZ - 3.18f, -1f);
            SignalArm(west - .28f, crossingZ + 3.18f, 1f);
            Box(metal, east + .65f, .17f, crossingZ + 2.18f, .12f, 2.86f, .12f);
            Box(metal, west - .65f, .17f, crossingZ - 2.18f, .12f, 2.86f, .12f);
            Box(darkGlass, east + .51f, 2.56f, crossingZ + 2.18f, .16f, .37f, .30f);
            Box(darkGlass, west - .51f, 2.56f, crossingZ - 2.18f, .16f, .37f, .30f);
            Box(yellow, east + .42f, 2.71f, crossingZ + 2.18f, .023f, .12f, .14f);
            Box(yellow, west - .42f, 2.71f, crossingZ - 2.18f, .023f, .12f, .14f);
        }

        private void SignalArm(float x, float z, float direction)
        {
            Box(metal, x, .15f, z, .19f, 5.91f, .19f);
            Box(metal, x + 2.75f * direction, 5.94f, z, 5.50f, .12f, .12f);
            float signalX = x + 4.74f * direction;
            Box(darkGlass, signalX, 5.57f, z, 1.16f, .30f, .26f);
            for (int lamp = -1; lamp <= 1; lamp++)
            {
                Box(lamp == -1 ? redReflector : (lamp == 0 ? yellow : greenRoof),
                    signalX + lamp * .31f, 5.63f, z - direction * .14f, .18f, .16f, .044f);
                Box(metal, signalX + lamp * .31f, 5.79f, z - direction * .19f, .22f, .032f, .16f);
            }
        }


        private void StreetLamp(float x, float z, float side)
        {
            Box(metal, x, .155f, z, .42f, .22f, .42f);
            Box(metal, x, .155f, z, .13f, 6.3f, .13f);
            Box(metal, x + side * .92f, 6.35f, z, 1.95f, .095f, .095f);
            Box(metal, x + side * 1.84f, 6.31f, z, .45f, .10f, .24f);
            Box(paint, x + side * 1.84f, 6.29f, z, .33f, .035f, .17f);
        }

        private void BuildOppositeBuildings()
        {
            // These are interpreted street facades, placed on the surveyed west side.
            BuildSkHub();
            BuildWelfareCenter();
            NearBuilding("Suun Hall-inspired office facade", -104.6f, -44f, 35f, 31f, 9, concrete, 2);

            var block = StreetGroup("Street block edges");
            block.localPosition = Vector3.right * (WestCurb(gate.z) + 70f);
            Box(planting, -90f, -.65f, -310f, 690f, .36f, 925f);
            Span(block, paving, -151f, -77.7f, 19.9f, 23.6f, .125f, .21f);
            foreach (float z in new[] { -74f, -63f, 56f, 64f })
            {
                Box(granite, -84f, 0f, z, 12f, .65f, 5.1f);
                Box(planting, -84f, .65f, z, 11.55f, .09f, 4.62f);
            }
            Box(granite, -126f, 0f, -79f, 24f, 14.2f, 20f);
            Flush(block);
        }

        private void NearBuilding(string label, float x, float z, float depth, float width, int floors,
            Material cladding, int style, float facing = 1f)
        {
            var block = StreetGroup(label);
            if (facing > 0f) block.localPosition = Vector3.right * (WestCurb(z) + 70f);
            const float floorHeight = 3.24f;
            float height = 4.2f + (floors - 1) * floorHeight;
            float front = x + facing * depth / 2f;
            Box(cladding, x, .13f, z, depth, height, width, block);
            Box(concrete, x - 1f, height + .13f, z, depth - 6f, .95f, width - 4f);
            Box(metal, x - depth * .26f, height + .99f, z, depth * .24f, 1.56f, width * .3f);
            int bayCount = Mathf.RoundToInt(width / (style == 2 ? 2.7f : 3.25f));
            float bayWidth = width / bayCount;
            for (int floor = 0; floor < floors; floor++)
            {
                float bottom = floor == 0 ? .38f : 4.25f + (floor - 1) * floorHeight;
                float windowHeight = floor == 0 ? 3.20f : style == 1 ? 1.70f : 2.17f;
                Box(style == 0 ? metal : concrete, front + facing * .08f, bottom - .23f, z, .19f, .19f, width + .15f);
                for (int bay = 0; bay < bayCount; bay++)
                {
                    float bayZ = z - width / 2f + (bay + .5f) * bayWidth;
                    float openingWidth = bayWidth * (style == 1 ? .68f : .83f);
                    Box(metal, front + facing * .035f, bottom, bayZ, .10f, windowHeight, openingWidth);
                    Box((floor + bay * 3) % 5 < 2 ? shadedGlass : glass, front + facing * .094f, bottom + .065f, bayZ,
                        .05f, windowHeight - .14f, openingWidth - .14f);
                    Box(metal, front + facing * .128f, bottom + .04f, bayZ, .04f, windowHeight - .07f, .064f);
                }
                Box(glass, x, bottom + .3f, z - width / 2f - .019f, depth - 2.8f, windowHeight * .70f, .043f);
                Box(shadedGlass, x, bottom + .3f, z + width / 2f + .019f, depth - 2.8f, windowHeight * .70f, .043f);
                for (float sideBay = -depth / 2f + 2.1f; sideBay < depth / 2f - 1.9f; sideBay += 2.4f)
                {
                    Box(cladding, x + sideBay, bottom + .23f, z - width / 2f - .045f, .20f, windowHeight * .78f, .09f);
                    Box(cladding, x + sideBay, bottom + .23f, z + width / 2f + .045f, .20f, windowHeight * .78f, .09f);
                }
            }
            Box(metal, front + facing * .95f, 3.34f, z, 2.2f, .29f, width * (style == 2 ? .28f : .46f));
            Box(granite, front + facing * 1.04f, .115f, z, 2.2f, .115f, width * .52f, block);
            Flush(block);
        }

        private void BuildSkyline()
        {
            // Keep surveyed towers at their map distances so their bearings remain stable across the grounds.
            Tower("Centropolis A", 211f, 560f, 110f, 32f, 30f, distantGlass, 3);
            Tower("Centropolis B", 204f, 560f, 110f, 31f, 30f, distantLight, 3);
            Tower("Jongno Tower", 206f, 640f, 104f, 32f, 28f, distantLight, 1);
            Tower("Samil Building", 177f, 810f, 107f, 33f, 25f, distantTrim, 2);
            Tower("Center 1 west", 190f, 960f, 121f, 34f, 32f, distantGlass, 0);
            Tower("Center 1 east", 187f, 970f, 119f, 33f, 34f, distantLight, 0);
            Tower("Twintree B", 264f, 550f, 92f, 32f, 27f, distantGlass, 4);
            Tower("Twintree A", 265f, 620f, 100f, 32f, 29f, distantLight, 4);
            Tower("Orakai", 171f, 330f, 64f, 24f, 23f, distantStone, 2);
            Tower("Gwanghwamun D Tower", 231f, 880f, 104f, 52f, 35f, distantGlass, 3);
            Tower("Ferrum Tower", 194f, 1020f, 99f, 27f, 24f, distantGlass, 4);
            Tower("Insa-dong west block", 230f, 245f, 36f, 41f, 28f, distantStone, 2);
            Tower("Jongno north block", 215f, 316f, 42f, 35f, 31f, distantLight, 0);
            Tower("Jongno northeast block", 146f, 570f, 53f, 40f, 30f, distantStone, 2);
        }

        private void Tower(string label, float bearing, float meters, float height, float width, float depth,
            Material cladding, int shape)
        {
            const float detailUnit = 1f / .34f; // Facade trim dimensions were authored on a reduced model.
            Vector3 position = gate + Bearing(bearing) * meters;
            const float x = 0f, z = 0f;
            height /= detailUnit;
            width /= detailUnit;
            depth /= detailUnit;
            var tower = StreetGroup(label);
            tower.localPosition = position;
            tower.localScale = Vector3.one * detailUnit;
            float shaft = shape == 1 ? height * .72f : height;
            float lower = shape == 4 ? shaft * .63f : shaft;
            Box(cladding, x, -1.2f, z, depth, lower + 1.2f, width);
            if (shape == 4)
                Box(cladding, x + depth * .10f, lower, z - width * .10f, depth * .80f, shaft - lower, width * .80f);
            Box(distantLight, x, .01f, z, depth + 1.06f, 2.4f, width + 1.36f);
            for (float y = 2.45f; y < shaft - .7f; y += 1.12f)
            {
                bool upper = y >= lower;
                float bandX = upper ? x + depth * .10f : x;
                float bandZ = upper ? z - width * .10f : z;
                float taper = upper ? .80f : 1f;
                Box(shape == 2 ? distantGlass : distantTrim, bandX, y, bandZ,
                    depth * taper + .065f, .18f, width * taper + .065f);
            }
            if (shape == 1)
            {
                foreach (float pier in new[] { -.36f, .36f })
                    Box(distantTrim, x + depth * pier, shaft - .16f, z, .74f, height * .24f, 1.18f);
                Box(distantGlass, x, shaft - .12f, z, depth * .26f, height * .24f, width * .48f);
                Box(distantGlass, x, height * .90f, z, depth * 1.29f, height * .10f, width * 1.33f);
                Box(distantLight, x, height - .29f, z, depth * 1.34f, .47f, width * 1.37f);
            }
            else
            {
                float offsetX = shape == 4 ? depth * .10f : 0f;
                float offsetZ = shape == 4 ? -width * .10f : 0f;
                Box(distantTrim, x + offsetX, height, z + offsetZ, depth * .71f, .59f, width * .70f);
                if (shape == 3)
                {
                    for (float rib = -.40f; rib <= .41f; rib += .20f)
                    {
                        Box(distantLight, x + depth * rib, 2.45f, z + width / 2f, .24f, height - 2.45f, .16f);
                        Box(distantGlass, x + depth * rib, 2.45f, z - width / 2f, .24f, height - 2.45f, .16f);
                    }
                }
            }
            Flush(tower);
        }

        private void BuildNamsan(TycoonOperationConfig config)
        {
            if (config.NamsanElevation == null || config.NamsanShader == null) return;
            var material = Material(config.NamsanShader, "Namsan terrain", "#FFFFFF");
            var mesh = TycoonNamsan.Build(config.NamsanElevation, gate);
            assets.Add(mesh);
            var terrain = StreetGroup("Namsan DEM ridgeline");
            AddMesh(terrain, mesh, material, false);
            var tower = StreetGroup("N Seoul Tower");
            Vector3 center = TycoonNamsan.Position(gate, 177.2f, 2750f, 243f);
            float x = center.x, z = center.z;
            Box(distantLight, x, center.y - 2f, z, 8.75f, 142f, 8.75f);
            Box(distantTrim, x, center.y + 140f, z, 26.25f, 16.5f, 26.25f);
            Box(distantLight, x, center.y + 156.5f, z, 24.25f, 6f, 24.25f);
            Box(distantLight, x, center.y + 162.5f, z, 4.5f, 49f, 4.5f);
            Box(granite, x, center.y + 211.5f, z, 2.65f, 25.2f, 2.65f);
            Flush(tower);
        }

        internal static Vector3 Bearing(float trueBearing)
        {
            float yaw = (trueBearing + 15f) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
        }

        private Transform Group(string label) => GroupUnder(root, label);
        private Transform SurveyGroup(string label) => GroupUnder(mappedEstate, label);
        private Transform StreetGroup(string label) => GroupUnder(street, label);

        private static Transform GroupUnder(Transform parent, string label)
        {
            var group = new GameObject(label).transform;
            group.SetParent(parent, false);
            return group;
        }

        private Material Window(Shader shader, Shader fallback, string label, string tint, float reflection, float mip)
        {
            if (shader == null || !shader.isSupported)
                return Material(fallback, label, tint, smoothness: .77f);

            var window = Material(shader, label, tint);
            window.SetFloat("_Reflectivity", reflection);
            window.SetFloat("_ReflectionMip", mip);
            return window;
        }

        private Material Material(Shader shader, string label, string hex, Texture2D texture = null,
            float smoothness = .13f, Texture2D normal = null)
        {
            var material = new Material(shader) { name = label };
            ColorUtility.TryParseHtmlString(hex, out var color);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (texture != null) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", .64f);
                material.EnableKeyword("_NORMALMAP");
            }
            assets.Add(material);
            return material;
        }

        private void Span(Transform parent, Material material, float minX, float maxX, float minZ, float maxZ,
            float top, float thickness) => Box(material, (minX + maxX) / 2f, top - thickness, (minZ + maxZ) / 2f,
                maxX - minX, thickness, maxZ - minZ, parent);

        private void Line(Material material, float x, float z, float top, float width, float length) =>
            Box(material, x, top - .006f, z, width, .006f, length);

        private void Box(Material material, float x, float bottom, float z, float width, float height, float depth,
            Transform collision = null, bool snowRoof = false)
        {
            var size = new Vector3(width, height, depth);
            var center = new Vector3(x, bottom + height / 2f, z);
            SurfaceFor(material, snowRoof).Box(center - size / 2f, center + size / 2f);
            if (collision == null) return;
            var collider = collision.gameObject.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
        }

        private Surface SurfaceFor(Material material, bool snowRoof = false)
        {
            var key = (material, snowRoof);
            if (!surfaces.TryGetValue(key, out var surface))
            {
                surface = new Surface();
                surfaces.Add(key, surface);
            }
            return surface;
        }
        private void Flush(Transform parent)
        {
            foreach (var entry in surfaces)
            {
                var mesh = entry.Value.Mesh();
                if (entry.Key.material.IsKeywordEnabled("_NORMALMAP")) mesh.RecalculateTangents();
                assets.Add(mesh);
                AddMesh(parent, mesh, entry.Key.material, true, entry.Key.snowRoof ? NeighbourhoodRoofName : null);
            }
            surfaces.Clear();
        }

        private static void AddMesh(Transform parent, Mesh mesh, Material material, bool shadows, string name = null)
        {
            var child = new GameObject(name ?? material.name);
            child.transform.SetParent(parent, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = shadows;
        }

        private sealed class Surface
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<Vector2> uvs = new();
            private readonly List<int> indices = new();

            public void Box(Vector3 min, Vector3 max)
            {
                var a = new Vector3(min.x, min.y, min.z);
                var b = new Vector3(max.x, min.y, min.z);
                var c = new Vector3(max.x, min.y, max.z);
                var d = new Vector3(min.x, min.y, max.z);
                var e = new Vector3(min.x, max.y, min.z);
                var f = new Vector3(max.x, max.y, min.z);
                var g = new Vector3(max.x, max.y, max.z);
                var h = new Vector3(min.x, max.y, max.z);
                Face(e, h, g, f, 1);
                Face(a, b, c, d, 1);
                Face(a, e, f, b, 2);
                Face(d, c, g, h, 2);
                Face(a, d, h, e, 0);
                Face(b, f, g, c, 0);
            }

            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int axis)
            {
                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                uvs.Add(Uv(a, axis));
                uvs.Add(Uv(b, axis));
                uvs.Add(Uv(c, axis));
                uvs.Add(Uv(d, axis));
                indices.Add(start);
                indices.Add(start + 1);
                indices.Add(start + 2);
                indices.Add(start);
                indices.Add(start + 2);
                indices.Add(start + 3);
            }

            public void FaceToward(Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d, int axis)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
                    Face(d, c, b, a, axis);
                else
                    Face(a, b, c, d, axis);
            }

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, int axis)
            {
                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                uvs.Add(Uv(a, axis));
                uvs.Add(Uv(b, axis));
                uvs.Add(Uv(c, axis));
                indices.Add(start);
                indices.Add(start + 1);
                indices.Add(start + 2);
            }
            private static Vector2 Uv(Vector3 point, int axis) => (axis == 0
                ? new Vector2(point.z, point.y)
                : new Vector2(point.x, axis == 1 ? point.z : point.y)) / 3f;

            public Mesh Mesh()
            {
                var mesh = new Mesh { name = "Batched street geometry" };
                if (vertices.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }
    }
}
