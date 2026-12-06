using System;
using System.Collections.Generic;
using UnityEngine;
using Unhyeongung.Placement;
using ItemKind = Unhyeongung.Tycoon.TycoonOperationConfig.ItemKind;
using Object = UnityEngine.Object;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonCleaning
    {
        [Serializable]
        internal sealed class SavedState
        {
            public SavedFloor[] floor;
            public SavedDrop[] drops;
            public SavedBin[] bins;
            public SavedSite[] sites;
            public int[] borrowedSlippers;
            public bool slippersStocked, broomEquipped;
            public int protectedVisits, dirtyVisits;
            public float untilNextLitter, leafWorkTime;
            public TycoonSnow.SavedState snow;
        }

        [Serializable]
        internal sealed class SavedFloor
        {
            public Job kind;
            public TycoonLitterVisuals.Kind appearance;
            public Vector3 position;
            public Quaternion rotation;
        }

        [Serializable]
        internal sealed class SavedDrop
        {
            public TycoonLitterVisuals.Kind appearance;
            public Vector3 position, hitPoint, takeoff;
            public Quaternion rotation, landedRotation, takeoffRotation;
            public float flightTime;
            public bool released;
        }

        [Serializable]
        internal sealed class SavedBin
        {
            public int furnitureIndex, load;
            public Vector3 position;
        }

        [Serializable]
        internal sealed class SavedSite
        {
            public float growthDelay;
            public bool occupied, playerSweeping, playerBagging;
            public TycoonLeafPatch.SavedState patch;
        }

        private readonly List<Collider> savedFloorOrder = new();

        internal int LitterDropIndex(LitterDrop drop) => drop == null ? -1 : litterDrops.IndexOf(drop);

        internal LitterDrop FindLitterDrop(int index)
        {
            if (index < 0 || index >= litterDrops.Count) return null;
            var drop = litterDrops[index];
            if (drop.Released) return null;
            drop.AwaitingRestoredOwner = false;
            return drop;
        }

        internal int StaffJobIndex(StaffJob job)
        {
            if (job.Target == null) return -1;
            if (job.Target is FurnitureInstance bin) return placement.PlacedInstances.IndexOf(bin);
            var floor = job.Target as Collider;
            if (job.Kind != Job.Leaves)
            {
                // Use the same live order as CaptureState, even when staff is captured first.
                int index = 0;
                foreach (var target in jobs.Keys)
                {
                    if (target == floor) return index;
                    index++;
                }
                return -1;
            }
            return leafJobs.TryGetValue(floor, out var site) ? Array.IndexOf(leafSites, site) : -1;
        }

        internal StaffJob FindStaffJobByIndex(Job kind, int index)
        {
            if (index < 0) return default;
            if (kind == Job.Bin)
            {
                if (index >= placement.PlacedInstances.Count) return default;
                var bin = placement.PlacedInstances[index];
                return bin != null && binLoads.ContainsKey(bin) ?
                    new StaffJob(bin, bin.transform.TransformPoint(bin.Definition.PivotToBase), kind) : default;
            }
            if (kind == Job.Leaves)
            {
                if (index >= leafSites.Length) return default;
                var patch = leafSites[index].Patch;
                return patch != null && !PlayerWorksOn(patch) ? new StaffJob(patch.Target, patch.Point, kind) : default;
            }
            if (index >= savedFloorOrder.Count) return default;
            var item = savedFloorOrder[index];
            return item != null && jobs.TryGetValue(item, out var actual) && actual == kind
                ? new StaffJob(item, item.transform.position, kind) : default;
        }

        internal SavedState CaptureState()
        {
            var result = new SavedState
            {
                floor = new SavedFloor[jobs.Count], drops = new SavedDrop[litterDrops.Count],
                sites = new SavedSite[leafSites.Length], snow = snow.CaptureState(),
                slippersStocked = slippersStocked, broomEquipped = broomEquipped,
                protectedVisits = protectedVisits, dirtyVisits = dirtyVisits, untilNextLitter = untilNextLitter,
                leafWorkTime = playerBag != null || playerSweep.Count > 0 ? leafWorkTime : 0f,
                borrowedSlippers = new int[borrowedSlippers.Count]
            };
            borrowedSlippers.CopyTo(result.borrowedSlippers);
            savedFloorOrder.Clear();
            foreach (var pair in jobs)
            {
                var target = pair.Key;
                result.floor[savedFloorOrder.Count] = new SavedFloor { kind = pair.Value,
                    appearance = pair.Value == Job.Litter ? litterKinds[target] : default,
                    position = target.transform.position, rotation = target.transform.rotation };
                savedFloorOrder.Add(target);
            }
            for (int i = 0; i < litterDrops.Count; ++i)
            {
                var drop = litterDrops[i];
                result.drops[i] = new SavedDrop { appearance = drop.Kind, position = drop.Item.position,
                    rotation = drop.Item.rotation, hitPoint = drop.HitPoint, landedRotation = drop.LandedRotation,
                    released = drop.Released, flightTime = drop.FlightTime, takeoff = drop.Takeoff,
                    takeoffRotation = drop.Released ? drop.TakeoffRotation : Quaternion.identity };
            }
            for (int i = 0; i < leafSites.Length; ++i)
            {
                var site = leafSites[i];
                var patch = site.Patch;
                result.sites[i] = new SavedSite { growthDelay = Mathf.Max(0f, site.GrowthDelay), occupied = patch != null,
                    playerSweeping = patch != null && playerSweep.Contains(patch), playerBagging = patch != null && playerBag == patch,
                    patch = patch?.CaptureState() };
            }
            var bins = new List<SavedBin>(binLoads.Count);
            foreach (var pair in binLoads)
            {
                var bin = pair.Key;
                if (bin == null) continue;
                int index = placement.PlacedInstances.IndexOf(bin);
                if (index >= 0) bins.Add(new SavedBin { furnitureIndex = index, load = pair.Value, position = bin.transform.position });
            }
            result.bins = bins.ToArray();
            return result;
        }

        internal static bool IsValidSave(SavedState data)
        {
            if (data == null || data.floor == null || data.drops == null || data.bins == null || data.sites == null ||
                data.borrowedSlippers == null || data.borrowedSlippers.Length > SlipperCapacity ||
                data.floor.Length > 10000 || data.bins.Length > 10000 || data.drops.Length > 10000 || data.sites.Length > 1024 ||
                !TycoonSnow.IsValidSave(data.snow) || data.protectedVisits < 0 || data.dirtyVisits < 0 ||
                !(data.untilNextLitter >= 0f && TycoonSaveFile.Finite(data.untilNextLitter)) ||
                !(data.leafWorkTime >= 0f && data.leafWorkTime < BagSeconds)) return false;
            foreach (var item in data.floor)
                if (item == null || item.kind != Job.Dirt && item.kind != Job.Litter ||
                    !ValidAppearance(item.appearance) || !TycoonSaveFile.Finite(item.position) ||
                    !ValidRotation(item.rotation)) return false;
            foreach (var drop in data.drops)
                if (drop == null || !ValidAppearance(drop.appearance) || !TycoonSaveFile.Finite(drop.position) ||
                    !ValidRotation(drop.rotation) || !TycoonSaveFile.Finite(drop.hitPoint) ||
                    !TycoonSaveFile.Finite(drop.takeoff) || !ValidRotation(drop.landedRotation) ||
                    !ValidRotation(drop.takeoffRotation) || !(drop.flightTime >= 0 && drop.flightTime < ThrowDuration)) return false;
            var ids = new HashSet<int>();
            foreach (int id in data.borrowedSlippers)
                if (!data.slippersStocked || !ids.Add(id)) return false;
            ids.Clear();
            foreach (var bin in data.bins)
                if (bin == null || bin.furnitureIndex < 0 || !ids.Add(bin.furnitureIndex) || bin.load <= 0 ||
                    bin.load > BinCapacity || !TycoonSaveFile.Finite(bin.position)) return false;
            int bags = 0, sweeps = 0;
            foreach (var site in data.sites)
            {
                if (site == null || !(site.growthDelay >= 0f && TycoonSaveFile.Finite(site.growthDelay)) ||
                    site.occupied && !TycoonLeafPatch.IsValidSave(site.patch) ||
                    (site.playerBagging || site.playerSweeping) && !site.occupied) return false;
                if (site.playerBagging && (!site.patch.atWall || ++bags > 1)) return false;
                if (site.playerSweeping && (site.patch.atWall || !data.broomEquipped)) return false;
                if (site.playerSweeping) sweeps++;
            }
            return !(sweeps > 0 && (bags > 0 || data.leafWorkTime >= SweepSeconds)) &&
                !(data.snow.clearingIndex >= 0 && (bags > 0 || sweeps > 0));
        }

        private static bool ValidAppearance(TycoonLitterVisuals.Kind kind) =>
            (uint)kind <= (uint)TycoonLitterVisuals.Kind.Wrapper;

        private static bool ValidRotation(Quaternion value) =>
            TycoonSaveFile.Finite(value) && Mathf.Abs(Quaternion.Dot(value, value) - 1f) < .01f;

        internal void RestoreState(SavedState data)
        {
            if (!IsValidSave(data) || data.sites.Length != leafSites.Length)
                throw new ArgumentException("Invalid saved cleaning state", nameof(data));
            foreach (var floor in jobs.Keys)
            {
                floor.gameObject.SetActive(false);
                Object.Destroy(floor.gameObject);
            }
            jobs.Clear();
            litterKinds.Clear();
            savedFloorOrder.Clear();
            foreach (var drop in litterDrops) Object.Destroy(drop.Item.gameObject);
            litterDrops.Clear();
            foreach (var site in leafSites)
            {
                site.Patch?.Destroy();
                site.Patch = null;
            }
            leafJobs.Clear();
            leafTaskCount = 0;
            playerBag = null;
            playerSweep.Clear();
            binLoads.Clear();
            foreach (var bin in data.bins)
            {
                var placed = bin.furnitureIndex < placement.PlacedInstances.Count ? placement.PlacedInstances[bin.furnitureIndex] : null;
                if (!Matches(placed)) placed = placement.PlacedInstances.Find(Matches);
                if (placed == null) throw new InvalidOperationException("Missing placed bin for saved cleaning state");
                binLoads.Add(placed, bin.load);
                bool Matches(FurnitureInstance candidate) => candidate != null && operations.IsKind(candidate.Definition, ItemKind.Bin) &&
                    (candidate.transform.position - bin.position).sqrMagnitude < .0025f;
            }
            foreach (var item in data.floor)
            {
                Collider floor;
                if (item.kind == Job.Dirt)
                {
                    floor = CreateDirt(item.position);
                    floor.transform.rotation = item.rotation;
                }
                else
                {
                    var prop = litterVisuals.Create(parent, item.appearance, out _);
                    prop.SetPositionAndRotation(item.position, item.rotation);
                    floor = RegisterLitter(prop, item.appearance);
                }
                savedFloorOrder.Add(floor);
            }
            foreach (var saved in data.drops)
            {
                var item = litterVisuals.Create(parent, saved.appearance, out var clearance);
                item.SetPositionAndRotation(saved.position, saved.rotation);
                litterDrops.Add(new LitterDrop { Item = item, Kind = saved.appearance, HitPoint = saved.hitPoint,
                    Takeoff = saved.takeoff, TakeoffRotation = saved.takeoffRotation, LandedRotation = saved.landedRotation,
                    Clearance = clearance, FlightTime = saved.flightTime, Released = saved.released, AwaitingRestoredOwner = !saved.released });
            }
            for (int i = 0; i < data.sites.Length; ++i)
            {
                var saved = data.sites[i];
                var site = leafSites[i];
                site.GrowthDelay = saved.growthDelay;
                if (!saved.occupied) continue;
                var patch = saved.patch;
                site.Patch = new TycoonLeafPatch(parent, patch.point, patch.wallPoint, patch.wallNormal,
                    config.FallenLeafCover != null ? config.FallenLeafCover : leafFallback,
                    leafMound, leafMoundMaterial, Mathf.Max(1, config.LeafMoundThreshold), leafSackMaterial, patch);
                leafJobs.Add(site.Patch.Target, site);
                leafTaskCount += site.Patch.SourceCount;
                if (saved.playerBagging) playerBag = site.Patch;
                if (saved.playerSweeping) playerSweep.Add(site.Patch);
            }
            protectedVisits = data.protectedVisits;
            dirtyVisits = data.dirtyVisits;
            borrowedSlippers.Clear();
            borrowedSlippers.UnionWith(data.borrowedSlippers);
            slippersStocked = data.slippersStocked;
            untilNextLitter = data.untilNextLitter;
            broomEquipped = data.broomEquipped;
            if (broomEquipped && playerBroom == null)
            {
                playerBroom = CreateBroom(camera);
                playerBroom.localScale = Vector3.one * .83f;
            }
            leafWorkTime = data.leafWorkTime;
            playerBag?.ShowWork(leafWorkTime / BagSeconds);
            foreach (var patch in playerSweep) patch.ShowWork(leafWorkTime / SweepSeconds);
            snow.RestoreState(data.snow);
            ShowPlayerBroom(broomEquipped && playerBag == null && !snow.IsWorking,
                playerSweep.Count > 0 ? leafWorkTime / SweepSeconds : 0f);
            UpdateSlippers();
            UpdateBriefing();
        }
    }
}
