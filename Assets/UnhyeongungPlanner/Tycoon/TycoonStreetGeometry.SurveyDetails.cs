using System.Collections.Generic;
using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        // The two field views (7995 and 8038) look along the same wall in opposite directions.
        // A specimen pine stands on the yard side of the decorated run, with a grove behind it.
        private const float CourtFront = 23.3f, CourtBack = 32.35f;
        private const float CourtWest = -17.612f, CourtEast = 18.933f;
        private const float GateOneEast = -14.290f, GateTwoWest = 5.644f, GateTwoEast = 8.966f;
        private const float PassageWest = 8.60f, PassageEast = 17.66f, PassageX = 14.25f;
        private const float PassageZ = 50.90f, LandingBack = 59.85f, GateHalfBay = 1.661f;
        private const float ReturnWest = 3.80f, ReturnFront = 55.45f;
        private readonly List<GameObject> surveyFrontSections = new();
        private BoxCollider formerFrontCollider;

        internal float ForecourtInteriorDistance(Vector3 feet)
        {
            if (formerFrontCollider == null || formerFrontCollider.enabled) return float.NegativeInfinity;
            // Overlap the original court through the gates so the street mix does not rise at the seam.
            float along = Mathf.Min(feet.x - CourtWest, CourtEast - feet.x);
            float across = Mathf.Min(feet.z + 21f, CourtBack - feet.z);
            float east = Mathf.Lerp(CourtEast, PassageEast, Mathf.InverseLerp(CourtBack, PassageZ, feet.z));
            float extension = Mathf.Min(Mathf.Min(feet.x - PassageWest, east - feet.x),
                Mathf.Min(feet.z - CourtFront, LandingBack - feet.z));
            float galleryReturn = Mathf.Min(Mathf.Min(feet.x - ReturnWest, PassageEast - feet.x),
                Mathf.Min(feet.z - ReturnFront, LandingBack - feet.z));
            return Mathf.Max(Mathf.Min(along, across), Mathf.Max(extension, galleryReturn));
        }

        private void BuildSurveyDetails(TycoonOperationConfig config, Texture2D woodGrain)
        {
            BuildRetainingDoorAndBench(config, woodGrain);
            var frontage = GameObject.Find("/Environment/Estate Perimeter/Street frontage");
            if (frontage == null || !frontage.TryGetComponent<BoxCollider>(out var original)) return;
            var sample = frontage.GetComponentInChildren<MeshRenderer>();
            if (sample == null) return;
            var tileMesh = config.CourtyardWallTile != null ? config.CourtyardWallTile :
                sample.GetComponent<MeshFilter>().sharedMesh;

            var court = Group("Surveyed forecourt");
            var boundary = new GameObject("Estate Perimeter").transform;
            boundary.SetParent(court, false);
            var wallMaterial = sample.sharedMaterial;
            // Replace only complete tile bays. Keep the grey wall at either end of the flower wall.
            foreach (Transform tile in frontage.transform)
            {
                float edge = tile.localPosition.x;
                if (edge <= CourtWest + .02f || edge > CourtEast + .02f || !tile.gameObject.activeSelf) continue;
                surveyFrontSections.Add(tile.gameObject);
                tile.gameObject.SetActive(false);
            }
            var originalBounds = original.bounds;
            if (original.enabled)
            {
                formerFrontCollider = original;
                original.enabled = false;
                StopWall(originalBounds.min.x, CourtWest, CourtFront, originalBounds.max.y);
                StopWall(CourtEast, originalBounds.max.x, CourtFront, originalBounds.max.y);
            }
            var positiveX = Vector3.right;
            TileRun(new Vector3(GateOneEast, 0f, CourtFront), positiveX, GateTwoWest - GateOneEast, 1.32f);
            TileRun(new Vector3(GateTwoEast, 0f, CourtFront), positiveX, CourtEast - GateTwoEast, 1.32f);
            StopWall(GateOneEast, GateTwoWest, CourtFront, 1.94f);
            StopWall(GateTwoEast, CourtEast, CourtFront, 1.94f);

            TileRun(new Vector3(CourtWest, 0f, CourtBack), positiveX, PassageWest - CourtWest, 1.32f);
            StopWall(CourtWest, PassageWest, CourtBack, 1.94f);
            foreach (float x in new[] { CourtWest, CourtEast })
            {
                bool decorated = x == CourtEast;
                TileRun(new Vector3(x, 0f, CourtFront), Vector3.forward, CourtBack - CourtFront, decorated ? 1.32f : 1f);
                var side = boundary.gameObject.AddComponent<BoxCollider>();
                float height = decorated ? 1.95f : 1.48f;
                side.center = new Vector3(x, height / 2f - .01f, (CourtFront + CourtBack) * .5f);
                side.size = new Vector3(.28f, height, CourtBack - CourtFront + .24f);
            }
            var elbow = new Vector3(CourtEast, 0f, CourtBack);
            var gateRight = new Vector3(PassageEast, 0f, PassageZ);
            var gateLeft = new Vector3(PassageWest, 0f, PassageZ);
            var eastRun = (gateRight - elbow).normalized;
            var eastInward = Vector3.Cross(eastRun, Vector3.up);
            WallRun(elbow, gateRight, true);
            var returnCorner = new Vector3(PassageWest, 0f, ReturnFront);
            WallRun(new Vector3(PassageWest, 0f, CourtBack), returnCorner, false);
            WallRun(new Vector3(ReturnWest, 0f, ReturnFront), returnCorner, false);
            WallRun(new Vector3(ReturnWest, 0f, ReturnFront), new Vector3(ReturnWest, 0f, LandingBack), false);
            WallRun(gateLeft, new Vector3(PassageX - GateHalfBay, 0f, PassageZ), true);
            WallRun(new Vector3(PassageX + GateHalfBay, 0f, PassageZ), gateRight, true);
            WallRun(gateRight, new Vector3(PassageEast, 0f, LandingBack), false);
            WallRun(new Vector3(ReturnWest, 0f, LandingBack), new Vector3(PassageEast, 0f, LandingBack), false);
            BuildCourtGround(court, config);
            var mortar = Material(granite.shader, "Flower wall lime mortar", "#E3D4B9", config.MineralPlaster);
            var stone = Material(granite.shader, "Flower wall granite plinth", "#DBD6C5", config.FacadeGranite);
            var timber = Material(granite.shader, "Gate weathered posts", "#B9A08C", woodGrain);
            timber.SetTextureScale("_BaseMap", new Vector2(3.8f, 1.55f));
            var channel = Material(granite.shader, "Flower wall channel bed", "#39372F");
            var patterned = Material(granite.shader, "Terracotta and lime flower wall panels", "#FFFFFF",
                MakeFlowerWallTexture(), .09f);
            DressWall(GateOneEast, GateTwoWest);
            DressWall(GateTwoEast, CourtEast);
            // IMG_8038 looks towards geographic north (6°). The inner faces of the eastern
            // and northern returns lead the eye toward Gye-dong across the planted boundary.
            DressReturn(new Vector3(CourtEast, 0f, CourtFront), Vector3.forward, Vector3.left, CourtBack - CourtFront);
            DressReturn(new Vector3(PassageWest, 0f, CourtBack), Vector3.left, Vector3.back, PassageWest - CourtWest);
            DressReturn(elbow, eastRun, eastInward, Vector3.Distance(elbow, gateRight));
            DressReturn(new Vector3(PassageX - GateHalfBay, 0f, PassageZ), Vector3.left, Vector3.back,
                PassageX - GateHalfBay - PassageWest, true);
            DressReturn(gateRight, Vector3.left, Vector3.back, PassageEast - PassageX - GateHalfBay, true);
            BuildForecourtDrain(new Vector3(CourtEast, 0f, CourtFront), elbow, Vector3.left, stone, channel);
            BuildForecourtDrain(elbow, gateRight, eastInward, stone, channel);
            BuildCourtGate(boundary, (CourtWest + GateOneEast) * .5f, timber, stone);
            BuildCourtGate(boundary, (GateTwoWest + GateTwoEast) * .5f, timber, stone);
            Flush(boundary);
            var passage = new GameObject("Flower wall north passage").transform;
            passage.SetParent(court, false);
            BuildCourtGate(passage, PassageX, timber, stone, PassageZ, 1);
            BuildPassageThreshold(passage, timber, woodGrain);
            Flush(passage);
            BuildRearPassageGallery(court, stone, woodGrain);
            BuildFlowerWallGrove(config, court);
            BuildForecourtSpecimenPine(config, court, stone);

            void DressReturn(Vector3 start, Vector3 along, Vector3 inward, float length, bool slateBay = false)
            {
                int sections = Mathf.Max(1, Mathf.RoundToInt(length / 3.32227f));
                float width = length / sections;
                for (int i = 0; i < sections; i++)
                {
                    var centre = start + along * ((i + .5f) * width) + inward * .147f;
                    var a = centre + inward * .016f - along * (width / 2f - .005f);
                    var b = a + along * (width - .010f);
                    // The design is tiled horizontally in its own UV space independent of orientation.
                    if (Vector3.Dot(Vector3.Cross(b - a, Vector3.up), inward) < 0f) (a, b) = (b, a);
                    var edge = SurfaceFor(stone);
                    var lip = inward * .025f + Vector3.up * .012f;
                    var top = Vector3.up * .185f;
                    int axis = Mathf.Abs(along.z) > Mathf.Abs(along.x) ? 0 : 2;
                    edge.Face(a + lip, b + lip, b + lip + top, a + lip + top, axis);
                    edge.Face(a + lip + top, b + lip + top, b + lip + top - inward * .065f,
                        a + lip + top - inward * .065f, 1);
                    AddPanel(a, b, slateBay ? 3 : (i + 1) % 3);
                }
            }

            void AddPanel(Vector3 a, Vector3 b, int design)
            {
                var panel = new Surface();
                panel.Face(a + Vector3.up * .198f, b + Vector3.up * .198f,
                    b + Vector3.up * 1.335f, a + Vector3.up * 1.335f, 2);
                var mesh = panel.Mesh();
                const float inset = .0007f;
                float u1 = design * .25f + inset, u2 = (design + 1) * .25f - inset;
                mesh.uv = new[] {new Vector2(u1,0),new Vector2(u2,0),new Vector2(u2,1),new Vector2(u1,1)};
                assets.Add(mesh);
                AddMesh(boundary, mesh, patterned, true, design == 3 ? "Slate flower wall panel" : "Red flower wall panel");
            }

            void DressWall(float start, float end)
            {
                const float width = 3.32227f;
                float face = CourtFront + .14f;
                int count = Mathf.RoundToInt((end - start) / width);
                for (int i = 0; i < count; ++i)
                {
                    float a = Mathf.Lerp(start, end, (float)i / count), b = Mathf.Lerp(start, end, (float)(i + 1) / count);
                    Box(stone, (a+b)/2, .012f, face - .013f, b-a-.007f, .185f, .061f);
                    Box(mortar, (a+b)/2, .198f, face - .009f, b-a, 1.137f, .031f);
                    // The panel immediately beside each gate is grey. Terracotta begins one bay beyond it.
                    int design = i == 0 ? 3 : i % 3;
                    AddPanel(new Vector3(a,0,face+.009f), new Vector3(b,0,face+.009f), design);
                }
                // Pairs of small apertures follow the outer toe of the wall, ending at each gate.
                float drainZ = CourtFront + .54f;
                Box(channel,(start+end)*.5f,.0125f,drainZ,end-start,.0065f,.34f);
                var lids = SurfaceFor(stone);
                int slabCount = Mathf.RoundToInt((end-start)/.76f);
                float slabWidth = (end-start)/slabCount;
                for (int slab=0; slab<slabCount; ++slab)
                    for (int col=0; col<2; ++col)
                        foreach (float dz in new[] { -.085f,.085f })
                            DrainOpening(lids,start+(slab+col*.5f+.25f)*slabWidth,
                                drainZ+dz,slabWidth*.25f-.003f,.085f);
            }
            void TileRun(Vector3 from, Vector3 along, float length, float heightScale)
            {
                const float modelLength = 3.36f, pivotToCentre = .41456f;
                int count = Mathf.Max(1, Mathf.RoundToInt(length / modelLength));
                float bay = length / count;
                var rotation = Quaternion.LookRotation(Vector3.Cross(along,Vector3.up),Vector3.up);
                for (int i=0;i<count;++i)
                {
                    var tile = new GameObject("Tiled stone wall · survey courtyard",typeof(MeshFilter),typeof(MeshRenderer));
                    tile.transform.SetParent(boundary,false);
                    tile.transform.localRotation = rotation;
                    tile.transform.localPosition = from + along * ((i+1)*bay) + rotation * Vector3.forward * pivotToCentre +
                        Vector3.down * .01f;
                    tile.transform.localScale = new Vector3(bay / modelLength,heightScale,1);
                    tile.GetComponent<MeshFilter>().sharedMesh=tileMesh;
                    tile.GetComponent<MeshRenderer>().sharedMaterial=wallMaterial;
                }
            }
            void StopWall(float from,float to,float z,float height)
            {
                var stop=boundary.gameObject.AddComponent<BoxCollider>();
                stop.center=new Vector3((from+to)*.5f,height*.5f-.005f,z);
                stop.size=new Vector3(to-from,height+.01f,.28f);
            }
            void WallRun(Vector3 from, Vector3 to, bool decorated)
            {
                var delta = to - from;
                var along = delta.normalized;
                float height = decorated ? 1.94f : 1.48f;
                TileRun(from, along, delta.magnitude, decorated ? 1.32f : 1f);
                var seam = new GameObject("Estate Perimeter");
                seam.transform.SetParent(boundary, false);
                seam.transform.localPosition = (from + to) * .5f + Vector3.up * (height * .5f - .005f);
                seam.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up));
                seam.AddComponent<BoxCollider>().size = new Vector3(delta.magnitude + .04f, height + .01f, .28f);
            }
        }

        private void BuildFlowerWallGrove(TycoonOperationConfig config, Transform court)
        {
            var group = new GameObject("Flower wall pine grove").transform;
            group.SetParent(court, false);
            var grove = new PineStand(this, config);
            // Three infill trunks in the existing raised promenade beds, inside their granite curbs.
            GardenPine(-2.2f, 19.54f, 6.0f, 2.9f, 111);
            GardenPine(3.83f, 19.82f, 5.25f, 2.53f, 307);
            GardenPine(16.5f, 19.89f, 6.61f, 2.85f, 445);
            // The next layer stands in front of and beside the Yeongnodang wing. The last trees
            // sit behind it, framing the office's high windows at the NNE bearing.
            grove.Add(new Vector3(1.85f, .04f, 39.35f), 8031, 7.55f, 3.35f);
            grove.Add(new Vector3(7.35f, .04f, 33.12f), 8032, 5.80f, 2.9f);
            grove.Add(new Vector3(19.95f, .04f, 37.75f), 8033, 5.30f, 2.55f);
            grove.Add(new Vector3(20.85f, .04f, 28.30f), 8034, 6.85f, 3.30f);
            grove.Add(new Vector3(21.45f, .04f, 34.45f), 8035, 7.15f, 2.95f);
            grove.Add(new Vector3(29.55f, .04f, 31.04f), 8036, 8.32f, 3.52f);
            grove.Add(new Vector3(7.86f, .04f, 44.20f), 8037, 8.80f, 3.64f);
            grove.Add(new Vector3(26.40f, .04f, 48.55f), 8038, 9.55f, 4.21f);
            grove.Add(new Vector3(20.2f, .04f, 56.6f), 7993, 7.65f, 3.16f);
            grove.Finish(group);

            void GardenPine(float x, float z, float height, float radius, int seed)
            {
                float soil = Mathf.Lerp(.235f, .105f, Mathf.Abs(z - 18.75f) / 1.67f);
                var rootPoint = new Vector3(x, soil, z);
                grove.Add(rootPoint, seed, height, radius);
                var trunk = group.gameObject.AddComponent<CapsuleCollider>();
                trunk.center = rootPoint + Vector3.up * .79f;
                trunk.height = 1.66f;
                trunk.radius = height * .043f;
            }
        }

        private Texture2D MakeFlowerWallTexture()
        {
            // One atlas, with separate panels for the diamond, basket and diagonal fret brickwork.
            // Top and bottom meanders continue across bays, as on the broad-yard face in photo 8038.
            const int width=448, height=160, atlasWidth=4*width;
            var pixels=new Color32[atlasWidth*height];
            var random=new System.Random(8038);
            var chalk=new Color32(220,202,170,255);
            for(int tile=0;tile<4;++tile)
            {
                var baseColor = tile==3 ? new Color32(111,107,97,255) :
                    new Color32((byte)(175+tile*4),(byte)(99+tile*3),(byte)(69+tile),255);
                for(int y=0;y<height;++y)
                    for(int x=0;x<width;++x)
                    {
                        int grain=random.Next(-7,8)+(int)((Mathf.PerlinNoise(x*.085f,y*.085f)-.5f)*16);
                        pixels[y*atlasWidth+tile*width+x]=new Color32((byte)(baseColor.r+grain),
                            (byte)(baseColor.g+grain),(byte)(baseColor.b+grain),255);
                    }
                for(int band=0;band<2;++band)
                {
                    int y=band==0?4:height-28;
                    Line(0,y,width-1,y,1.8f);
                    Line(0,y+24,width-1,y+24,1.8f);
                    for(int x=-4;x<width;x+=28)
                    {
                        Line(x,y+5,x,y+19,1.8f);
                        Line(x,y+19,x+19,y+19,1.8f);
                        Line(x+19,y+19,x+19,y+9,1.8f);
                        Line(x+19,y+9,x+9,y+9,1.8f);
                        Line(x+9,y+9,x+9,y+14,1.8f);
                        Line(x+4,y+5,x+28,y+5,1.8f);
                    }
                }
                Frame(3,32,width-5,height-33);
                Frame(10,38,width-11,height-39);
                const int left=14, right=width-15, bottom=41, top=height-42;
                // Use a clipped drawing rectangle so the centre motif does not cross its two frames.
                for(int y=bottom;y<=top;++y)
                    for(int x=left;x<=right;++x)
                    {
                        float ax=x-left, ay=y-bottom;
                        float diagonalA=ax+ay, diagonalB=ax-ay;
                        float d;
                        if(tile==0 || tile==3)
                        {
                            const float pitch=44;
                            float diamonds=Mathf.Min(RepeatDistance(diagonalA,pitch),RepeatDistance(diagonalB,pitch));
                            float small=Mathf.Abs(Mathf.Max(RepeatDistance(diagonalA-pitch*.5f,pitch),
                                RepeatDistance(diagonalB-pitch*.5f,pitch))-8f);
                            d=Mathf.Min(diamonds,small)*.7071f;
                        }
                        else if(tile==1)
                        {
                            const int pitch=28;
                            bool vertical=(((int)ax/pitch+(int)ay/pitch)&1)==0;
                            float across=(vertical?ax:ay)%pitch, along=(vertical?ay:ax)%pitch;
                            d=Mathf.Min(Mathf.Abs(across-7),Mathf.Abs(across-20));
                            if(along<4 || along>25) d=99;
                        }
                        else
                        {
                            const float pitch=23;
                            float column=Mathf.Floor(diagonalA/pitch);
                            float stepped=diagonalB+((int)column&1)*pitch*.5f;
                            float along=Mathf.Repeat(stepped,pitch*2f);
                            d=RepeatDistance(stepped,pitch*2f);
                            if(along<pitch*.58f) d=Mathf.Min(d,RepeatDistance(diagonalA,pitch));
                            d*=.7071f;
                        }
                        Paint(x,y,Mathf.Clamp01(2.4f-d));
                    }
                // The pale vertical separators have narrow closed geometric frames.
                for(int end=0;end<2;++end)
                {
                    int x=end==0?0:width-2;
                    Line(x,29,x,height-29,2f);
                }
                void Frame(int x1,int y1,int x2,int y2)
                {
                    Line(x1,y1,x2,y1,1.6f);Line(x2,y1,x2,y2,1.6f);
                    Line(x2,y2,x1,y2,1.6f);Line(x1,y2,x1,y1,1.6f);
                }
                void Line(int x1,int y1,int x2,int y2,float radius)
                {
                    for(int y=Mathf.Max(0,Mathf.Min(y1,y2)-3);y<=Mathf.Min(height-1,Mathf.Max(y1,y2)+3);++y)
                        for(int x=Mathf.Max(0,Mathf.Min(x1,x2)-3);x<=Mathf.Min(width-1,Mathf.Max(x1,x2)+3);++x)
                        {
                            float a=Mathf.Max(Mathf.Min(x1,x2)-x,x-Mathf.Max(x1,x2),0);
                            float b=Mathf.Max(Mathf.Min(y1,y2)-y,y-Mathf.Max(y1,y2),0);
                            Paint(x,y,Mathf.Clamp01(radius+.5f-Mathf.Sqrt(a*a+b*b)));
                        }
                }
                void Paint(int x,int y,float opacity)
                {
                    if(opacity<=0)return;
                    int pos=y*atlasWidth+tile*width+x;
                    pixels[pos]=Color32.Lerp(pixels[pos],chalk,opacity*.95f);
                }
            }
            var atlas=new Texture2D(atlasWidth,height,TextureFormat.RGBA32,true)
                {name="Surveyed terracotta inlay panels",wrapMode=TextureWrapMode.Clamp,
                    filterMode=FilterMode.Trilinear,anisoLevel=8};
            atlas.SetPixels32(pixels);
            atlas.Apply(true,true);
            assets.Add(atlas);
            return atlas;

            static float RepeatDistance(float x,float pitch) =>
                Mathf.Abs(Mathf.Repeat(x+pitch*.5f,pitch)-pitch*.5f);
        }

        private void BuildCourtGround(Transform court, TycoonOperationConfig config)
        {
            var ground = GameObject.Find("Heritage Ground");
            var renderer = ground != null ? ground.GetComponent<MeshRenderer>() : null;
            var floor = renderer != null ? renderer.sharedMaterial :
                Material(granite.shader, "Compacted forecourt sand", "#FAF5E8", config.CourtyardSand);
            var top = new Surface();
            GroundBay(CourtWest - .12f, PassageWest - .12f, PassageWest - .12f, CourtFront - .24f, CourtBack);
            GroundBay(PassageWest - .12f, CourtEast + .12f, CourtEast + .12f, CourtFront - .24f, CourtBack);
            GroundBay(PassageWest - .12f, CourtEast + .12f, PassageEast + .12f, CourtBack, PassageZ);
            GroundBay(PassageWest - .12f, PassageEast + .12f, PassageEast + .12f, PassageZ, LandingBack + .12f);
            GroundBay(ReturnWest - .12f, PassageWest - .12f, PassageWest - .12f, ReturnFront, LandingBack + .12f);
            Mesh mesh = AddTerrainSurface(court,"Open forecourt sand",top,floor);
            if (renderer != null) MatchCourtyardProjection(court,mesh,ground.GetComponent<MeshFilter>());

            void GroundBay(float left, float nearRight, float farRight, float fromZ, float toZ)
            {
                top.Face(new Vector3(left, .012f, fromZ), new Vector3(left, .012f, toZ),
                    new Vector3(farRight, .012f, toZ), new Vector3(nearRight, .012f, fromZ), 1);
            }
        }

        private void BuildCourtGate(Transform boundary, float x, Material timber, Material footing,
            float gateZ = CourtFront, int openSide = -1)
        {
            foreach (int side in new[] {-1,1})
            {
                float px=x+side*1.42f;
                Box(footing,px,.008f,gateZ,.34f,.23f,.40f,boundary);
                Box(timber,px,.23f,gateZ,.21f,1.91f,.24f,boundary);
                Box(timber,px,1.96f,gateZ,.39f,.16f,.46f);
                // Paired timber leaves held open behind the posts on the garden side.
                Box(timber,px,.14f,gateZ+openSide*.57f,.09f,1.70f,1.09f,boundary);
                foreach(float h in new[] {.37f,1.19f})
                    Box(metal,px-side*.052f,h,gateZ+openSide*.57f,.025f,.049f,.93f);
            }
            Box(timber,x,2.05f,gateZ,3.45f,.22f,.33f,boundary);
            Box(timber,x,2.25f,gateZ,3.62f,.13f,.67f);
            var roof=SurfaceFor(slate,snowRoof:true);
            var underside=SurfaceFor(timber);
            var down=Vector3.down*.085f;
            const int strips=36;
            for(int col=0;col<strips;++col)
                foreach(int side in new[]{-1,1})
                    for(int row=0;row<3;++row)
                    {
                        var a=RoofPoint(col,row,side);var b=RoofPoint(col+1,row,side);
                        var c=RoofPoint(col+1,row+1,side);var d=RoofPoint(col,row+1,side);
                        if(side<0)roof.Face(a,d,c,b,1);else roof.Face(a,b,c,d,1);
                        if(side<0)underside.Face(b+down,c+down,d+down,a+down,1);
                        else underside.Face(d+down,c+down,b+down,a+down,1);
                        if(col%3==0)
                        {
                            var bottom=down+Vector3.down*.045f;
                            var width=Vector3.right*.07f;
                            underside.Face(a+down,a+bottom,d+bottom,d+down,0);
                            underside.Face(a+bottom,a+bottom+width,d+bottom+width,d+bottom,1);
                            underside.Face(d+down+width,d+bottom+width,a+bottom+width,a+down+width,0);
                        }
                        if(col==0)underside.Face(a,d,d+down,a+down,0);
                        if(col==strips-1)underside.Face(c,b,b+down,c+down,0);
                        if(row==0)
                        {
                            if(side<0)roof.Face(b,a,a+down,b+down,2);else roof.Face(a,b,b+down,a+down,2);
                        }
                    }
            Box(slate,x,2.90f,gateZ,3.74f,.12f,.23f,snowRoof:true);
            Vector3 RoofPoint(int col,int row,int side)
            {
                float s=(float)col/strips*2f-1f,t=row/3f;
                return new Vector3(x+s*(2.03f-.22f*t),2.30f+.64f*t*t+.13f*Mathf.Pow(Mathf.Abs(s),4)*(1-t)+
                    (col%2)*.045f,gateZ+side*(1-t)*1.12f);
            }
        }

        private void BuildRetainingDoorAndBench(TycoonOperationConfig config, Texture2D woodGrain)
        {
            const float doorX=38.55f, benchX=36.08f;
            float wall=SurveyWallZ(doorX), floor=WalkY(doorX);
            var details=Group("Irodang retaining wall service door");
            var surround = BankGranite(config, "Service doorway dressed granite", "#E8E1D2");
            var dark=Material(granite.shader,"Door reveal and iron fittings","#302D29");
            var wood=Material(granite.shader,"Dark weathered timber","#B1A294",woodGrain);
            var second=Material(granite.shader,"Sun-worn door boards","#C5B0A0",woodGrain);
            wood.SetTextureScale("_BaseMap",new Vector2(3.8f,1.55f));
            second.SetTextureScale("_BaseMap",new Vector2(3.8f,1.55f));
            Box(dark,doorX,floor,wall+.045f,.93f,1.67f,.028f);
            const int boards=7;
            for(int i=0;i<boards;++i)
            {
                Box(i%3==1?second:wood,doorX+(i-3)*.119f,floor+.035f,wall+.066f,.114f,1.55f,.024f);
                foreach(float h in new[]{.20f,1.39f})
                    Box(dark,doorX+(i-3)*.119f,floor+h,wall+.08f,.013f,.014f,.008f);
            }
            Box(surround,doorX,floor-.025f,wall+.09f,1.19f,.069f,.23f);
            foreach(int sign in new[]{-1,1})
                Box(surround,doorX+sign*.507f,floor+.044f,wall+.073f,.15f,1.61f,.16f);
            Box(surround,doorX,floor+1.65f,wall+.073f,1.18f,.185f,.16f);
            Box(dark,doorX+.28f,floor+.79f,wall+.085f,.047f,.155f,.028f);
            Box(metal,doorX+.28f,floor+.82f,wall+.106f,.033f,.081f,.029f);
            Flush(details);
            var bench=Group("Stone bench by retaining door");
            float z=SurveyWallZ(benchX)+.38f, ground=WalkY(benchX)-.019f;
            var slab=Material(granite.shader,"Worn dark bench slab","#69645A",config.FacadeGranite,.13f);
            foreach(int sign in new[]{-1,1})
                Box(surround,benchX+sign*.94f,ground-.015f,z,.24f,.35f,.29f,bench);
            Box(slab,benchX,ground+.33f,z,2.65f,.125f,.42f,bench);
            Flush(bench);
        }

        private void RestoreSurveyDetails()
        {
            if(formerFrontCollider!=null)formerFrontCollider.enabled=true;
            foreach(var tile in surveyFrontSections)
                if(tile!=null)tile.SetActive(true);
        }
    }
}
