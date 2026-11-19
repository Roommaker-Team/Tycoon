using UnityEngine;
using Unhyeongung.Placement;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonRoof
    {
        private readonly TycoonOperationConfig config;
        private readonly BuildingVisibility visibility;
        private readonly GameObject patch, intact, broken;
        private readonly Material tileMaterial, cavityMaterial;
        private int lastInspectedDay;

        public bool IsDamaged { get; private set; }
        public int AppealPenalty => IsDamaged ? 10 : 0;

        public TycoonRoof(TycoonOperationConfig config, BuildingVisibility visibility, Transform parent)
        {
            this.config = config;
            this.visibility = visibility;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            tileMaterial = new Material(shader) { color = new Color(.25f, .24f, .22f) };
            cavityMaterial = new Material(shader) { color = new Color(.10f, .073f, .051f) };

            patch = new GameObject("노안당 처마 기와");
            patch.transform.SetParent(parent, false);
            patch.transform.SetPositionAndRotation(config.RoofPatch, Quaternion.Euler(0f, 0f, 25.5f));
            intact = new GameObject("정상 기와");
            intact.transform.SetParent(patch.transform, false);
            for (int i = -1; i <= 1; i += 2)
                AddTile(intact.transform, new Vector3(0, 0, i * .108f), .39f);

            broken = new GameObject("파손된 기와");
            broken.transform.SetParent(patch.transform, false);
            TycoonFieldProps.AddPiece(broken.transform, PrimitiveType.Cube, cavityMaterial,
                new Vector3(.016f, -.027f, 0), new Vector3(.4f, .035f, .42f));
            var fragment = AddTile(broken.transform, new Vector3(-.16f, .02f, -.10f), .17f);
            fragment.localRotation = Quaternion.Euler(21f, 32f, 90f);
            UpdateVisuals();
            visibility.Changed += UpdateVisuals;
        }

        public void CheckAfterAdmission(int day)
        {
            if (lastInspectedDay == day) return;
            lastInspectedDay = day;
            if (IsDamaged || (day != 1 && Random.value >= config.LaterRoofDamageChance)) return;
            IsDamaged = true;
            UpdateVisuals();
        }

        public void Repair()
        {
            IsDamaged = false;
            UpdateVisuals();
        }

        public void Dispose()
        {
            visibility.Changed -= UpdateVisuals;
            Object.Destroy(tileMaterial);
            Object.Destroy(cavityMaterial);
        }

        private void UpdateVisuals()
        {
            patch.SetActive(visibility.RoofVisible);
            intact.SetActive(!IsDamaged);
            broken.SetActive(IsDamaged);
        }

        private Transform AddTile(Transform parent, Vector3 position, float length)
        {
            var tile = TycoonFieldProps.AddPiece(parent, PrimitiveType.Cylinder, tileMaterial,
                position, new Vector3(.124f, length * .5f, .21f));
            tile.localRotation = Quaternion.Euler(0, 0, 90f);
            return tile;
        }
    }
}
