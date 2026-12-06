using System.Collections.Generic;
using UnityEngine;
using Unhyeongung.Placement;
using static Unhyeongung.Tycoon.TycoonFieldProps;
using ItemKind = Unhyeongung.Tycoon.TycoonOperationConfig.ItemKind;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonCleaning
    {
        internal enum Job { Litter, Leaves, Dirt, Bin }

        internal readonly struct GuidanceTarget
        {
            public readonly Vector3 Point;
            public readonly Vector3 Anchor;
            public readonly string Label;
            public readonly ulong Id;

            public GuidanceTarget(Object source, Vector3 point, string label)
                : this(source, point, label, point) { }

            public GuidanceTarget(Object source, Vector3 point, string label, Vector3 anchor)
            {
                Point = point;
                Anchor = anchor;
                Label = label;
                Id = EntityId.ToULong(source.GetEntityId());
            }
        }

        internal readonly struct StaffJob
        {
            public readonly Object Target;
            public readonly Vector3 Point;
            public readonly Job Kind;

            public StaffJob(Object target, Vector3 point, Job kind)
            {
                Target = target;
                Point = point;
                Kind = kind;
            }
        }

        internal sealed class LitterDrop
        {
            public Transform Item;
            public Vector3 HitPoint, Takeoff;
            public Quaternion TakeoffRotation, LandedRotation;
            public float Clearance, FlightTime;
            public bool Released;
            public TycoonLitterVisuals.Kind Kind;
            public bool AwaitingRestoredOwner;
        }

        private sealed class LeafSite
        {
            public Vector3 Point;
            public float GrowthDelay;
            public TycoonLeafPatch Patch;
        }

        private const float ThrowDuration = .53f;
        private const float SweepSeconds = .42f;
        private const float SweepCenter = .9f;
        private const float SweepRadius = 1.1f;
        private const float SweepHeight = .4f;
        private const float BagSeconds = 1.9f;
        private const int BinCapacity = 3;
        private const int SlipperCapacity = 2;
        public const float BinRadius = 3f;
        private readonly Dictionary<Collider, Job> jobs = new Dictionary<Collider, Job>();
        private readonly Dictionary<Collider, TycoonLitterVisuals.Kind> litterKinds = new();
        private readonly List<LitterDrop> litterDrops = new List<LitterDrop>();
        private readonly Dictionary<Collider, LeafSite> leafJobs = new Dictionary<Collider, LeafSite>();
        private readonly LeafSite[] leafSites;
        private readonly Transform camera;
        private readonly Mesh leafMound;
        private readonly Material leafMoundMaterial, leafSackMaterial;
        private TycoonBambooBroom bambooBroom;
        private Transform playerBroom;
        private bool broomEquipped;
        private int leafTaskCount;
        private readonly List<TycoonLeafPatch> playerSweep = new List<TycoonLeafPatch>();
        private TycoonLeafPatch playerBag;
        private float leafWorkTime;
        private readonly Dictionary<FurnitureInstance, int> binLoads = new Dictionary<FurnitureInstance, int>();
        private readonly HashSet<int> borrowedSlippers = new HashSet<int>();
        private readonly PlacementController placement;
        private readonly TycoonOperations operations;
        private readonly TycoonOperationConfig config;
        private readonly Transform parent;
        private readonly Material leafFallback, dirtMaterial, rackMaterial, slipperMaterial;
        private readonly TycoonLitterVisuals litterVisuals;
        private readonly TycoonSnow snow;
        private readonly Collider rackTarget;
        private readonly GameObject[] pairs = new GameObject[SlipperCapacity];
        private int protectedVisits, dirtyVisits;
        private TycoonDayConditions conditions;
        private float untilNextLitter;
        private bool slippersStocked;

        private int FloorTaskCount => jobs.Count + leafTaskCount + snow.PendingCount;
        public int TaskCount
        {
            get
            {
                int count = FloorTaskCount;
                foreach (var bin in binLoads)
                    if (bin.Key != null && !bin.Key.IsPreview && bin.Value >= BinCapacity) count++;
                return count;
            }
        }
        public bool IsSnowing => snow.IsSnowing;
        public string MorningBriefing { get; private set; }
        private bool HasRoomForTask => FloorTaskCount + litterDrops.Count < Mathf.Max(1, config.MaxCleaningTasks);

        public TycoonCleaning(TycoonOperationConfig config, TycoonOperations operations, PlacementController placement, Transform parent, Transform camera)
        {
            this.config = config;
            this.operations = operations;
            this.placement = placement;
            this.parent = parent;
            this.camera = camera;
            snow = new TycoonSnow(config, parent, camera, () => HasRoomForTask);
            leafSites = System.Array.ConvertAll(config.LeafAreas, point => new LeafSite { Point = point });
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            leafFallback = new Material(shader) {color = new Color(.73f, .32f, .075f)};
            leafMound = TycoonLeafPatch.CreateMound();
            leafMoundMaterial = new Material(shader)
            {
                name = "낙엽 봉우리 표면",
                mainTexture = config.LeafMoundTexture,
                color = config.LeafMoundTexture != null ? Color.white : new Color(.52f, .30f, .12f)
            };
            leafMoundMaterial.SetFloat("_Smoothness", .08f);
            leafSackMaterial = new Material(shader)
            {
                name = "주황색 직조 자루",
                mainTexture = config.LeafSackTexture,
                color = config.LeafSackTexture != null ? Color.white : new Color(.62f, .22f, .115f)
            };
            leafSackMaterial.SetFloat("_Smoothness", .23f);
            litterVisuals = new TycoonLitterVisuals(shader);
            dirtMaterial = new Material(shader) {color = new Color(.26f, .15f, .082f)};
            rackMaterial = new Material(shader) {color = new Color(.25f, .15f, .10f)};
            slipperMaterial = new Material(shader) {color = new Color(.74f, .65f, .51f)};
            var rack = new GameObject("노안당 실내화 선반");
            rack.transform.SetParent(parent, false);
            rack.transform.position = config.SlipperStation;
            AddPiece(rack.transform, PrimitiveType.Cube, rackMaterial, new Vector3(0, .09f, 0), new Vector3(.45f, .18f, .26f));
            AddPiece(rack.transform, PrimitiveType.Cube, rackMaterial, new Vector3(0, .29f, 0), new Vector3(.45f, .04f, .26f));
            for (int i = 0; i < pairs.Length; ++i)
            {
                var pair = new GameObject("실내화 한 켤레");
                pair.transform.SetParent(rack.transform, false);
                pair.transform.localPosition = new Vector3(i == 0 ? -.11f : .11f, .33f, 0);
                for (int shoe = 0; shoe < 2; ++shoe)
                    AddPiece(pair.transform, PrimitiveType.Sphere, slipperMaterial,
                        new Vector3(shoe == 0 ? -.034f : .034f, 0, 0), new Vector3(.056f, .044f, .16f));
                pair.SetActive(false);
                pairs[i] = pair;
            }
            var target = rack.AddComponent<BoxCollider>();
            target.isTrigger = true;
            target.center = Vector3.up * .19f;
            target.size = new Vector3(.5f, .38f, .31f);
            rackTarget = target;
        }

        public void StartDay(int day)
        {
            var removedBins = new List<FurnitureInstance>();
            foreach (var bin in binLoads.Keys)
                if (bin == null) removedBins.Add(bin);
            foreach (var bin in removedBins) binLoads.Remove(bin);
            conditions = TycoonDayConditions.ForDay(day);
            snow.StartDay(conditions.CurrentWeather == TycoonDayConditions.Weather.Snow);
            untilNextLitter = 0f;
            if (conditions.HasFallenLeaves)
                for (int i = 0; i < leafSites.Length; ++i)
                {
                    var site = leafSites[i];
                    if (site.Patch == null) SeedLeaves(site);
                    site.GrowthDelay = LeafGrowthDelay(i);
                }
            UpdateBriefing();
        }

        public bool TryDiscard(Transform visitor, out LitterDrop drop)
        {
            drop = null;
            if (TryFillNearbyBin(visitor.position)) return true;
            if (untilNextLitter > 0f || !HasRoomForTask || !TryFindLanding(visitor, out var point)) return false;
            var kind = (TycoonLitterVisuals.Kind)Random.Range(0, 4);
            drop = new LitterDrop
            {
                Kind = kind,
                Item = litterVisuals.Create(visitor, kind, out float clearance),
                HitPoint = point,
                LandedRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f),
                Clearance = clearance
            };
            litterDrops.Add(drop);
            untilNextLitter = conditions.LitterInterval;
            return true;
        }

        public void ReleaseLitter(LitterDrop drop)
        {
            drop.Takeoff = drop.Item.position;
            drop.TakeoffRotation = drop.Item.rotation;
            drop.Item.SetParent(parent, true);
            drop.Released = true;
        }

        public void CancelLitter(LitterDrop drop)
        {
            if (!litterDrops.Remove(drop)) return;
            Object.Destroy(drop.Item.gameObject);
            untilNextLitter = 0f;
        }

        public void Tick(float delta, bool open)
        {
            snow.Tick(delta, open);
            if (open)
            {
                untilNextLitter = Mathf.Max(0f, untilNextLitter - delta);
                if (conditions.HasFallenLeaves) GrowLeaves(delta);
            }
            for (int i = litterDrops.Count - 1; i >= 0; --i)
            {
                var drop = litterDrops[i];
                if (drop.AwaitingRestoredOwner)
                {
                    drop.AwaitingRestoredOwner = false;
                    ReleaseLitter(drop);
                }
                if (!drop.Released) continue;
                drop.FlightTime += delta;
                float t = Mathf.Clamp01(drop.FlightTime / ThrowDuration);
                var target = drop.HitPoint + Vector3.up * drop.Clearance;
                var toss = Vector3.Lerp(drop.Takeoff, target, t) + Vector3.up * (.32f * Mathf.Sin(t * Mathf.PI));
                drop.Item.SetPositionAndRotation(toss, Quaternion.Slerp(drop.TakeoffRotation, drop.LandedRotation, t));
                if (t < 1f) continue;
                litterDrops.RemoveAt(i);
                RegisterLitter(drop.Item, drop.Kind);
            }
        }

        private Collider RegisterLitter(Transform item, TycoonLitterVisuals.Kind kind)
        {
            var hit = item.gameObject.AddComponent<BoxCollider>();
            hit.size = new Vector3(.20f, .32f, .24f);
            hit.isTrigger = true;
            jobs.Add(hit, Job.Litter);
            litterKinds.Add(hit, kind);
            return hit;
        }

        private float LeafGrowthDelay(int index)
        {
            float delay = conditions.CurrentWeather == TycoonDayConditions.Weather.Windy ? 16f : 22f;
            return delay + index * 4f;
        }

        private void GrowLeaves(float delta)
        {
            for (int i = 0; i < leafSites.Length; ++i)
            {
                var site = leafSites[i];
                if (site.Patch != null)
                {
                    if (site.Patch.CanGrow) site.Patch.Grow(delta / (LeafGrowthDelay(i) * 3f));
                    continue;
                }
                site.GrowthDelay -= delta;
                if (site.GrowthDelay > 0f) continue;
                SeedLeaves(site);
                site.GrowthDelay = LeafGrowthDelay(i);
            }
        }

        private void SeedLeaves(LeafSite site)
        {
            if (!HasRoomForTask) return;
            for (int attempt = 0; attempt < 10; ++attempt)
            {
                var offset = Random.insideUnitCircle * .69f;
                var point = site.Point + new Vector3(offset.x, 0f, offset.y);
                if (!TycoonLeafPatch.TryGround(point, out var floor) || HasJobAt(floor.point) ||
                    !TryFindLeafWall(floor.point, out var wallPoint, out var wallNormal)) continue;

                var material = config.FallenLeafCover != null ? config.FallenLeafCover : leafFallback;
                site.Patch = new TycoonLeafPatch(parent, floor.point, wallPoint, wallNormal, material, leafMound,
                    leafMoundMaterial, Mathf.Max(1, config.LeafMoundThreshold), leafSackMaterial);
                leafJobs.Add(site.Patch.Target, site);
                leafTaskCount++;
                return;
            }
        }

        private static bool TryFindLeafWall(Vector3 point, out Vector3 wallPoint, out Vector3 wallNormal)
        {
            const float searchRadius = 6f;
            const int directions = 32;
            var origin = point + Vector3.up * .28f;
            wallPoint = wallNormal = default;
            float nearest = searchRadius;
            for (int i = 0; i < directions; ++i)
            {
                var direction = Quaternion.Euler(0f, i * 360f / directions, 0f) * Vector3.forward;
                if (!RaycastWall(origin, direction, nearest, out var hit)) continue;
                var towardWall = Vector3.ProjectOnPlane(-hit.normal, Vector3.up).normalized;
                if (RaycastWall(origin, towardWall, hit.distance, out var direct)) hit = direct;

                // Gather leaves at the foot of a wall whose stone plinth projects past the plaster.
                if (RaycastWall(point + Vector3.up * .16f, towardWall, hit.distance, out var footing) &&
                    Vector3.Dot(footing.normal, hit.normal) > .8f) hit = footing;

                var normal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                var besideWall = new Vector3(hit.point.x, point.y, hit.point.z) + normal * TycoonLeafPatch.WallClearance;
                if (Vector3.Dot(origin - hit.point, normal) <= TycoonLeafPatch.WallClearance ||
                    !TycoonLeafPatch.TryGround(besideWall, out var floor) ||
                    Physics.Linecast(origin, floor.point + Vector3.up * .28f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)) continue;

                nearest = hit.distance;
                wallPoint = floor.point;
                wallNormal = normal;
            }
            return wallNormal != Vector3.zero;
        }

        private static bool RaycastWall(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit)
        {
            if (!Physics.Raycast(origin, direction, out hit, distance, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.normal.y) > .55f) return false;
            for (var part = hit.collider.transform; part != null; part = part.parent)
                if (part.name == "Estate Perimeter" || part.name == TycoonStreetGeometry.RetainingWallColliderName ||
                    part.name == "Frontage wall section" ||
                    (part.parent != null && part.parent.name == "Samil-daero main gate" &&
                    (part.name == "North gatehouse wing" || part.name == "South gatehouse wing")) ||
                    part.name.IndexOf("_Damjang_", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        public void ToggleBroom()
        {
            if (playerBag != null || snow.IsWorking) return;
            CancelPlayerSweep();
            broomEquipped = !broomEquipped;
            if (broomEquipped && playerBroom == null)
            {
                playerBroom = CreateBroom(camera);
                playerBroom.localScale = Vector3.one * .83f;
            }
            ShowPlayerBroom(broomEquipped, 0f);
        }

        public Transform CreateBroom(Transform holder)
        {
            bambooBroom ??= new TycoonBambooBroom();
            return bambooBroom.Create(holder);
        }

        public string NearbyWork(Vector3 feet, Vector3 forward, bool use)
        {
            if (playerBag != null) return null;
            if (playerSweep.Count > 0) return "담장 쪽으로 낙엽을 쓰는 중";
            var snowAction = snow.FindNearby(feet, forward, use);
            if (snowAction != null) return snowAction;

            var center = feet + forward * SweepCenter;
            foreach (var site in leafJobs.Values)
            {
                var patch = site.Patch;
                if (patch.AtWall || patch.IsWorking || Mathf.Abs(patch.Point.y - feet.y) > SweepHeight) continue;
                var offset = patch.Point - center;
                offset.y = 0f;
                if (offset.sqrMagnitude > SweepRadius * SweepRadius ||
                    Vector3.Dot(patch.Point - feet, forward) < 0f) continue;
                if (Physics.Linecast(feet + Vector3.up * .26f, patch.Point + Vector3.up * .26f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

                if (!broomEquipped) return "G  빗자루 들기";
                if (!use) return "E  주변 낙엽 쓸기";
                playerSweep.Add(patch);
                patch.ShowWork(0f);
            }

            if (playerSweep.Count == 0) return null;
            leafWorkTime = 0f;
            return "담장 쪽으로 낙엽을 쓰는 중";
        }

        public void TickPlayerWork(float delta, bool canWork, float reach)
        {
            snow.TickPlayerWork(delta, canWork, reach);
            if (snow.IsWorking)
            {
                ShowPlayerBroom(false, 0f);
                return;
            }
            if (!canWork) CancelPlayerSweep();
            if (playerBag != null && (!canWork || playerBag.Target.bounds.SqrDistance(camera.position) > reach * reach))
            {
                playerBag.Restore();
                playerBag = null;
            }

            if (playerBag == null && playerSweep.Count == 0)
            {
                ShowPlayerBroom(canWork && broomEquipped, 0f);
                return;
            }

            leafWorkTime += delta;
            if (playerBag != null)
            {
                float bagProgress = Mathf.Clamp01(leafWorkTime / BagSeconds);
                playerBag.ShowWork(bagProgress);
                if (bagProgress < 1f) return;
                FinishLeafWork(playerBag);
                playerBag = null;
                ShowPlayerBroom(broomEquipped, 0f);
                return;
            }

            float progress = Mathf.Clamp01(leafWorkTime / SweepSeconds);
            foreach (var patch in playerSweep) patch.ShowWork(progress);
            ShowPlayerBroom(true, progress);
            if (progress < 1f) return;
            foreach (var patch in playerSweep) FinishLeafWork(patch);
            playerSweep.Clear();
        }

        private void CancelPlayerSweep()
        {
            foreach (var patch in playerSweep) patch.Restore();
            playerSweep.Clear();
        }

        private void ShowPlayerBroom(bool show, float progress)
        {
            if (playerBroom == null) return;
            if (playerBroom.gameObject.activeSelf != show) playerBroom.gameObject.SetActive(show);
            if (!show) return;
            float stroke = Mathf.Sin(progress * Mathf.PI * 2f);
            playerBroom.localPosition = new Vector3(.48f + stroke * .11f, -.035f, 1.08f);
            playerBroom.localRotation = Quaternion.Euler(-22f, -10f, -24f + 24f * stroke);
        }

        private void BeginPlayerBag(TycoonLeafPatch patch)
        {
            if (playerBag != null || playerSweep.Count > 0 || patch.IsWorking || snow.IsWorking) return;
            playerBag = patch;
            leafWorkTime = 0f;
            patch.ShowWork(0f);
            ShowPlayerBroom(false, 0f);
        }

        private bool PlayerWorksOn(TycoonLeafPatch patch) => patch == playerBag || playerSweep.Contains(patch);

        private bool TryFindLanding(Transform visitor, out Vector3 point)
        {
            var feet = visitor.position;
            var origin = feet + Vector3.up * .80f;
            const float turn = 43f;
            for (int i = 0; i < 8; ++i)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                float angle = side * (turn + (i / 2 % 2) * 35f);
                float reach = i < 4 ? .74f : 1.08f;
                var candidate = feet + Quaternion.AngleAxis(angle, Vector3.up) * visitor.forward * reach;
                if (!Physics.Raycast(candidate + Vector3.up * .55f, Vector3.down, out var ground, .75f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    Mathf.Abs(ground.point.y - feet.y) > .15f || ground.normal.y < .7f || HasJobAt(ground.point) ||
                    Physics.Linecast(origin, ground.point + Vector3.up * .12f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                point = ground.point;
                return true;
            }
            point = default;
            return false;
        }

        private bool TryFillNearbyBin(Vector3 point)
        {
            FurnitureInstance nearest = null;
            float distance = BinRadius * BinRadius;
            foreach (var bin in placement.PlacedInstances)
            {
                if (bin == null || bin.IsPreview || !operations.IsKind(bin.Definition, ItemKind.Bin)) continue;
                if (binLoads.TryGetValue(bin, out int load) && load >= BinCapacity) continue;
                var basePosition = bin.transform.TransformPoint(bin.Definition.PivotToBase);
                float sqrDistance = (basePosition - point).sqrMagnitude;
                if (sqrDistance > distance) continue;
                nearest = bin;
                distance = sqrDistance;
            }
            if (nearest == null) return false;
            binLoads[nearest] = binLoads.TryGetValue(nearest, out int existingLoad) ? existingLoad + 1 : 1;
            return true;
        }

        public void OnExhibitEntry(int visitor)
        {
            if (slippersStocked && borrowedSlippers.Count < SlipperCapacity)
            {
                borrowedSlippers.Add(visitor);
                UpdateSlippers();
                if (++protectedVisits % 4 != 0) return;
            }

            var entrance = config.TourRoute[config.ExhibitWaypoint];
            const int spots = 3;
            for (int i = 0; i < spots; ++i)
            {
                int index = (dirtyVisits + i) % spots;
                var point = entrance + new Vector3(-.22f, 0f, -.49f + index * .45f);
                if (!TryMakeDirt(point)) continue;
                dirtyVisits = (index + 1) % spots;
                break;
            }
        }

        public void OnExhibitExit(int visitor)
        {
            if (borrowedSlippers.Remove(visitor)) UpdateSlippers();
        }

        public bool TryInteract(Collider hit, bool use, out string label)
        {
            if (hit == rackTarget)
            {
                int available = slippersStocked ? SlipperCapacity - borrowedSlippers.Count : 0;
                label = !slippersStocked ? "E  실내화 두 켤레 비치"
                    : borrowedSlippers.Count == 0 ? "E  실내화 정리 (2/2)"
                    : $"실내화 {available}/{SlipperCapacity}켤레 · 대여 중";
                if (use && borrowedSlippers.Count == 0)
                {
                    slippersStocked = !slippersStocked;
                    UpdateSlippers();
                }
                return true;
            }
            if (leafJobs.TryGetValue(hit, out var site) && site.Patch.AtWall)
            {
                var patch = site.Patch;
                if (use) BeginPlayerBag(patch);
                label = patch.IsWorking ? "낙엽을 자루에 담는 중" : "E  담장에 모인 낙엽을 자루에 담기";
                return true;
            }
            if (jobs.TryGetValue(hit, out var job))
            {
                label = job == Job.Dirt ? "E  마루 흙자국 닦기" : $"E  {hit.name} 줍기";
                if (use) ClearFloorTask(hit);
                return true;
            }
            if (snow.TryInteract(hit, use && playerBag == null && playerSweep.Count == 0, out label)) return true;
            var item = hit.GetComponentInParent<FurnitureInstance>();
            if (item != null && operations.IsKind(item.Definition, ItemKind.Bin) &&
                binLoads.TryGetValue(item, out int load))
            {
                label = $"E  쓰레기통 비우기 ({load}/{BinCapacity})";
                if (use) binLoads.Remove(item);
                return true;
            }
            label = null;
            return false;
        }

        internal void CollectGuidanceTargets(List<GuidanceTarget> targets)
        {
            targets.Clear();
            foreach (var entry in jobs)
            {
                var target = entry.Key;
                if (target != null && target.enabled && target.gameObject.activeInHierarchy)
                    targets.Add(new GuidanceTarget(target, target.transform.position, entry.Value == Job.Dirt ? "마루 흙자국" : "쓰레기"));
            }
            foreach (var site in leafSites)
            {
                var patch = site.Patch;
                if (patch != null && patch.Target != null && patch.Target.enabled && patch.Target.gameObject.activeInHierarchy)
                    targets.Add(new GuidanceTarget(patch.Target, patch.Target.transform.position,
                        patch.AtWall ? "낙엽 더미" : "낙엽", patch.GuidanceAnchor));
            }
            foreach (var entry in binLoads)
            {
                var bin = entry.Key;
                if (entry.Value >= BinCapacity && bin != null && !bin.IsPreview && bin.gameObject.activeInHierarchy)
                {
                    var bottom = bin.Definition.PivotToBase;
                    var center = bottom + Vector3.up * (bin.Definition.Footprint.y * .5f);
                    targets.Add(new GuidanceTarget(bin, bin.transform.TransformPoint(bottom),
                        "가득 찬 쓰레기통", bin.transform.TransformPoint(center)));
                }
            }
            snow.AppendGuidanceTargets(targets);
        }

        public bool FindStaffJob(Bounds assignedArea, Vector3 from, HashSet<Object> claimed,
            out StaffJob chosen, out Vector3 approach)
        {
            var best = default(StaffJob);
            var bestApproach = from;
            float distance = float.PositiveInfinity;
            foreach (var item in jobs)
                Consider(new StaffJob(item.Key, item.Key.transform.position, item.Value));
            foreach (var item in leafJobs)
            {
                if (PlayerWorksOn(item.Value.Patch)) continue;
                Consider(new StaffJob(item.Key, item.Value.Patch.Point, Job.Leaves));
            }
            foreach (var item in binLoads)
            {
                var bin = item.Key;
                if (bin != null && !bin.IsPreview && item.Value > 0)
                    Consider(new StaffJob(bin, bin.transform.TransformPoint(bin.Definition.PivotToBase), Job.Bin));
            }
            chosen = best;
            approach = bestApproach;
            return best.Target != null;

            void Consider(StaffJob candidate)
            {
                if (!assignedArea.Contains(candidate.Point) || claimed.Contains(candidate.Target)) return;
                float sqr = (candidate.Point - from).sqrMagnitude;
                if (sqr >= distance || !FindApproach(from, candidate.Point, out var position)) return;
                best = candidate;
                bestApproach = position;
                distance = sqr;
            }
        }

        public bool StaffJobAvailable(StaffJob job)
        {
            if (job.Target is FurnitureInstance bin)
                return bin != null && !bin.IsPreview && binLoads.ContainsKey(bin);
            if (job.Target is not Collider floor || floor == null) return false;
            return job.Kind == Job.Leaves
                ? leafJobs.TryGetValue(floor, out var site) && !PlayerWorksOn(site.Patch)
                : jobs.ContainsKey(floor);
        }

        public bool StaffBagsLeaves(StaffJob job) => job.Kind == Job.Leaves &&
            leafJobs.TryGetValue((Collider)job.Target, out var site) && site.Patch.AtWall;

        public void ShowStaffLeafWork(StaffJob job, float progress)
        {
            if (job.Kind == Job.Leaves && job.Target is Collider floor && floor != null &&
                leafJobs.TryGetValue(floor, out var site) && !PlayerWorksOn(site.Patch))
                site.Patch.ShowWork(progress);
        }

        public void CancelStaffLeafWork(StaffJob job)
        {
            if (job.Kind == Job.Leaves && job.Target is Collider floor && floor != null &&
                leafJobs.TryGetValue(floor, out var site) && !PlayerWorksOn(site.Patch))
                site.Patch.Restore();
        }

        public bool CompleteStaffJob(StaffJob job)
        {
            if (!StaffJobAvailable(job)) return false;
            if (job.Target is FurnitureInstance bin) return binLoads.Remove(bin);
            var floor = (Collider)job.Target;
            return leafJobs.TryGetValue(floor, out var site) ? FinishLeafWork(site.Patch) : ClearFloorTask(floor);
        }

        private bool FinishLeafWork(TycoonLeafPatch patch)
        {
            if (patch.FinishWork())
            {
                leafTaskCount -= patch.SourceCount;
                ReleaseLeafPatch(patch);
                return true;
            }
            if (!patch.AtWall) return false;

            TycoonLeafPatch nearby = null;
            float nearest = .85f * .85f;
            foreach (var site in leafJobs.Values)
            {
                var other = site.Patch;
                if (other == patch || !other.AtWall || other.IsWorking ||
                    Vector3.Dot(other.WallNormal, patch.WallNormal) < .93f) continue;
                var offset = other.Point - patch.Point;
                if (Mathf.Abs(Vector3.Dot(offset, patch.WallNormal)) > .15f || offset.sqrMagnitude >= nearest) continue;
                nearest = offset.sqrMagnitude;
                nearby = other;
            }
            if (nearby == null) patch.UpdateWallVisual();
            else
            {
                nearby.Merge(patch);
                ReleaseLeafPatch(patch);
            }
            return false;
        }

        private void ReleaseLeafPatch(TycoonLeafPatch patch)
        {
            var site = leafJobs[patch.Target];
            site.Patch = null;
            site.GrowthDelay = LeafGrowthDelay(System.Array.IndexOf(leafSites, site));
            leafJobs.Remove(patch.Target);
            patch.Destroy();
        }

        private bool ClearFloorTask(Collider floor)
        {
            if (!jobs.Remove(floor, out var kind)) return false;
            if (kind == Job.Litter) litterKinds.Remove(floor);
            if (kind == Job.Dirt) UpdateBriefing();
            floor.gameObject.SetActive(false);
            Object.Destroy(floor.gameObject);
            return true;
        }

        private static bool FindApproach(Vector3 from, Vector3 target, out Vector3 chosen)
        {
            chosen = from;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < 8; ++i)
            {
                float angle = i * Mathf.PI / 4f;
                var point = target + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * .72f;
                float sqr = (point - from).sqrMagnitude;
                if (sqr >= nearest || !Physics.Raycast(point + Vector3.up * .43f, Vector3.down, out var ground, .62f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    Mathf.Abs(ground.point.y - target.y) > .14f ||
                    !TycoonVisitorTours.Clear(from, ground.point)) continue;
                chosen = ground.point;
                nearest = sqr;
            }
            return nearest < float.PositiveInfinity;
        }

        public void Dispose()
        {
            if (playerBroom != null) Object.Destroy(playerBroom.gameObject);
            foreach (var site in leafJobs.Values) site.Patch.Destroy();
            leafJobs.Clear();
            bambooBroom?.Dispose();
            Object.Destroy(leafFallback);
            Object.Destroy(leafMound);
            Object.Destroy(leafMoundMaterial);
            Object.Destroy(leafSackMaterial);
            litterVisuals.Dispose();
            snow.Dispose();
            Object.Destroy(dirtMaterial);
            Object.Destroy(rackMaterial);
            Object.Destroy(slipperMaterial);
        }

        private void UpdateSlippers()
        {
            for (int i = 0; i < pairs.Length; ++i)
                pairs[i].SetActive(slippersStocked && i < SlipperCapacity - borrowedSlippers.Count);
        }

        private bool HasJobAt(Vector3 point)
        {
            foreach (var item in jobs.Keys)
                if ((item.transform.position - point).sqrMagnitude < .11f) return true;
            foreach (var site in leafJobs.Values)
                if ((site.Patch.Point - point).sqrMagnitude < .11f) return true;
            foreach (var drop in litterDrops)
                if ((drop.HitPoint - point).sqrMagnitude < .11f) return true;
            return false;
        }

        private void UpdateBriefing()
        {
            string areas = snow.IsSnowing ? "정문 · 노안당 진입로 제설" : "정문 · 노안당 마당";
            if (jobs.ContainsValue(Job.Dirt)) areas += " · 마루";
            MorningBriefing = $"{conditions.Label}  |  관리 구역 {areas}";
        }

        private bool TryMakeDirt(Vector3 point)
        {
            if (!HasRoomForTask || HasJobAt(point)) return false;
            CreateDirt(point);
            UpdateBriefing();
            return true;
        }

        private Collider CreateDirt(Vector3 point)
        {
            var job = new GameObject("마루 흙자국");
            job.transform.SetParent(parent, false);
            job.transform.position = point;
            var hit = job.AddComponent<BoxCollider>();
            hit.center = Vector3.up * .045f;
            hit.size = new Vector3(.59f, .09f, .38f);
            hit.isTrigger = true;
            for (int i = 0; i < 4; ++i)
            {
                var footprint = AddPiece(job.transform, PrimitiveType.Sphere, dirtMaterial,
                    new Vector3(-.19f + i * .12f, .008f, i % 2 == 0 ? -.09f : .1f),
                    new Vector3(.145f, .01f, .069f));
                footprint.localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 16f : -16f, 0f);
            }
            jobs.Add(hit, Job.Dirt);
            return hit;
        }

    }
}
