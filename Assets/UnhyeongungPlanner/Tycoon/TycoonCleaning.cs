using System.Collections.Generic;
using UnityEngine;
using Unhyeongung.Placement;
using static Unhyeongung.Tycoon.TycoonFieldProps;
using ItemKind = Unhyeongung.Tycoon.TycoonOperationConfig.ItemKind;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonCleaning
    {
        private enum Job { Litter, Leaves, Dirt }

        private const int BinCapacity = 3;
        private const int SlipperCapacity = 2;
        public const float BinRadius = 3f;
        private readonly Dictionary<Collider, Job> jobs = new Dictionary<Collider, Job>();
        private readonly Dictionary<FurnitureInstance, int> binLoads = new Dictionary<FurnitureInstance, int>();
        private readonly HashSet<int> borrowedSlippers = new HashSet<int>();
        private readonly PlacementController placement;
        private readonly TycoonOperations operations;
        private readonly TycoonOperationConfig config;
        private readonly Transform parent;
        private readonly Material leafMaterial, litterMaterial, dirtMaterial, rackMaterial, slipperMaterial;
        private readonly Collider rackTarget;
        private readonly GameObject[] pairs = new GameObject[SlipperCapacity];
        private int restVisits, protectedVisits, dirtyVisits;
        private bool slippersStocked;

        public int CleanScore => Mathf.Max(0, 25 - jobs.Count * 3);
        public int TaskCount => jobs.Count;

        public TycoonCleaning(TycoonOperationConfig config, TycoonOperations operations, PlacementController placement, Transform parent)
        {
            this.config = config;
            this.operations = operations;
            this.placement = placement;
            this.parent = parent;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            leafMaterial = new Material(shader) {color = new Color(.73f, .32f, .075f)};
            litterMaterial = new Material(shader) {color = new Color(.94f, .95f, .85f)};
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

        public void StartDay(bool tutorial)
        {
            var removedBins = new List<FurnitureInstance>();
            foreach (var bin in binLoads.Keys)
                if (bin == null) removedBins.Add(bin);
            foreach (var bin in removedBins) binLoads.Remove(bin);
            if (tutorial) MakeJob(new Vector3(-24.2f, 0f, 13.35f), Job.Litter);
            // This scenario is set in autumn. Each site can accumulate one pile between sweeps.
            foreach (var point in config.LeafAreas)
                if (!HasJobAt(point)) MakeJob(point, Job.Leaves);
        }

        public void OnRestVisit()
        {
            var point = config.RestArea + new Vector3(1.15f, 0f, -.52f);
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
            if (nearest != null)
            {
                binLoads[nearest] = binLoads.TryGetValue(nearest, out int existingLoad) ? existingLoad + 1 : 1;
                return;
            }

            const int spots = 6;
            for (int i = 0; i < spots; ++i)
            {
                int index = (restVisits + i) % spots;
                var candidate = point + new Vector3(.52f * (index % 3), 0f, .49f * (index / 3));
                if (HasJobAt(candidate)) continue;
                MakeJob(candidate, Job.Litter);
                restVisits = (index + 1) % spots;
                break;
            }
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
                if (HasJobAt(point)) continue;
                MakeJob(point, Job.Dirt);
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
            if (jobs.TryGetValue(hit, out var job))
            {
                label = job switch
                {
                    Job.Leaves => "E  빗자루로 낙엽 쓸기",
                    Job.Dirt => "E  마루 흙자국 닦기",
                    _ => "E  쓰레기 줍기"
                };
                if (use)
                {
                    jobs.Remove(hit);
                    hit.gameObject.SetActive(false);
                    Object.Destroy(hit.gameObject);
                }
                return true;
            }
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

        public void Dispose()
        {
            Object.Destroy(leafMaterial);
            Object.Destroy(litterMaterial);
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
            return false;
        }

        private void MakeJob(Vector3 point, Job kind)
        {
            string name = kind switch { Job.Leaves => "낙엽 더미", Job.Dirt => "마루 흙자국", _ => "바닥 쓰레기" };
            var job = new GameObject(name);
            job.transform.SetParent(parent, false);
            job.transform.position = point;
            var hit = job.AddComponent<BoxCollider>();
            hit.center = Vector3.up * .045f;
            hit.size = kind == Job.Litter ? new Vector3(.33f, .09f, .33f) : new Vector3(.59f, .09f, .38f);
            hit.isTrigger = true;
            if (kind == Job.Dirt)
            {
                for (int i = 0; i < 4; ++i)
                {
                    var footprint = AddPiece(job.transform, PrimitiveType.Sphere, dirtMaterial,
                        new Vector3(-.19f + i * .12f, .008f, i % 2 == 0 ? -.09f : .1f),
                        new Vector3(.145f, .01f, .069f));
                    footprint.localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 16f : -16f, 0f);
                }
            }
            else
            {
                bool leaves = kind == Job.Leaves;
                int pieces = leaves ? 7 : 3;
                for (int i = 0; i < pieces; ++i)
                {
                    float angle = i * 2.4f;
                    float spread = leaves ? .16f : .065f;
                    var piece = AddPiece(job.transform, leaves ? PrimitiveType.Sphere : PrimitiveType.Cube,
                        leaves ? leafMaterial : litterMaterial,
                        new Vector3(Mathf.Cos(angle) * spread, .025f + i % 2 * .01f, Mathf.Sin(angle) * spread),
                        leaves ? new Vector3(.22f, .055f, .095f) : new Vector3(.10f, .045f, .07f));
                    piece.localRotation = Quaternion.Euler(0f, i * 57f, 0f);
                }
            }
            jobs.Add(hit, kind);
        }

    }
}
