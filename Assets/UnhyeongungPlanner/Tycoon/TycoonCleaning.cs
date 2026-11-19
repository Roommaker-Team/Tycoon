using System.Collections.Generic;
using UnityEngine;
using Unhyeongung.Placement;
using ItemKind = Unhyeongung.Tycoon.TycoonOperationConfig.ItemKind;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonCleaning
    {
        private const int BinCapacity = 3;
        public const float BinRadius = 3f;
        private readonly Dictionary<Collider, bool> jobs = new Dictionary<Collider, bool>();
        private readonly Dictionary<FurnitureInstance, int> binLoads = new Dictionary<FurnitureInstance, int>();
        private readonly PlacementController placement;
        private readonly TycoonOperations operations;
        private readonly TycoonOperationConfig config;
        private readonly Transform parent;
        private readonly Material leafMaterial, litterMaterial;
        private int visits;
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
        }

        public void StartDay(bool tutorial)
        {
            if (tutorial) MakeJob(new Vector3(-24.2f, 0f, 13.35f), false);
            foreach (var point in config.LeafAreas)
            {
                if (jobs.Count >= 8) break;
                if (!HasJobAt(point)) MakeJob(point, true);
            }
        }

        public void OnRestVisit()
        {
            int offset = visits++;
            var point = config.RestArea + new Vector3(1f + offset % 3 * .35f, 0f, -1f + offset % 4 * .45f);
            FurnitureInstance nearest = null;
            float distance = BinRadius * BinRadius;
            foreach (var bin in placement.PlacedInstances)
            {
                if (bin == null || bin.IsPreview || !operations.IsKind(bin.Definition, ItemKind.Bin)) continue;
                if (binLoads.TryGetValue(bin, out int load) && load >= BinCapacity) continue;
                float sqrDistance = (bin.transform.position - point).sqrMagnitude;
                if (sqrDistance >= distance) continue;
                nearest = bin;
                distance = sqrDistance;
            }
            if (nearest != null)
                binLoads[nearest] = binLoads.TryGetValue(nearest, out int existingLoad) ? existingLoad + 1 : 1;
            else if (jobs.Count < 12 && !HasJobAt(point)) MakeJob(point, false);
        }

        public bool TryInteract(Collider hit, bool use, out string label)
        {
            if (jobs.TryGetValue(hit, out bool leaves))
            {
                label = leaves ? "E  빗자루로 낙엽 쓸기" : "E  쓰레기 줍기";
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
                binLoads.TryGetValue(item, out int load) && load > 0)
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
        }

        private bool HasJobAt(Vector3 point)
        {
            foreach (var item in jobs.Keys)
                if ((item.transform.position - point).sqrMagnitude < .17f) return true;
            return false;
        }

        private void MakeJob(Vector3 point, bool leaves)
        {
            var job = new GameObject(leaves ? "낙엽 더미" : "바닥 쓰레기");
            job.transform.SetParent(parent, false);
            job.transform.position = point;
            var hit = job.AddComponent<BoxCollider>();
            hit.center = Vector3.up * .08f;
            hit.size = leaves ? new Vector3(.58f, .16f, .48f) : new Vector3(.3f, .16f, .3f);
            hit.isTrigger = true;
            int pieces = leaves ? 7 : 3;
            for (int i = 0; i < pieces; ++i)
            {
                var piece = GameObject.CreatePrimitive(leaves ? PrimitiveType.Sphere : PrimitiveType.Cube);
                piece.GetComponent<Collider>().enabled = false;
                piece.GetComponent<Renderer>().sharedMaterial = leaves ? leafMaterial : litterMaterial;
                piece.transform.SetParent(job.transform, false);
                float angle = i * 2.4f;
                float spread = leaves ? .16f : .065f;
                piece.transform.localPosition = new Vector3(Mathf.Cos(angle) * spread, .025f + i % 2 * .01f, Mathf.Sin(angle) * spread);
                piece.transform.localScale = leaves ? new Vector3(.22f, .055f, .095f) : new Vector3(.10f, .045f, .07f);
                piece.transform.localRotation = Quaternion.Euler(0f, i * 57f, 0f);
            }
            jobs.Add(hit, leaves);
        }
    }
}
