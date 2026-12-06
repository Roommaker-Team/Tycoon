using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal static class TycoonPalaceEntrances
    {
        internal static void InstallAdditional()
        {
            var estate = GameObject.Find("/Heritage Estate");
            if (estate == null)
            {
                Debug.LogError("Cannot install palace entrances: Heritage Estate is missing.");
                return;
            }

            // Each pair opens onto a continuous wooden floor at the top of the west steps.
            Install(estate.transform, "노락당",
                "SM_Unhyun_Norak_Door_L008/SM_Unhyun_Norak_Door_L001 (7)",
                "SM_Unhyun_Norak_Door_K013/SM_Unhyun_Norak_Door_K001 (12)");
            Install(estate.transform, "이로당",
                "SM_Unhyun_Iro_Door_G003/SM_Unhyun_Iro_Door_G001 (2)",
                "SM_Unhyun_Iro_Door_F003/SM_Unhyun_Iro_Door_F001 (2)");
        }

        internal static TycoonPalaceDoor InstallNoandang(GameObject[] leaves, MeshFilter wall,
            MeshCollider collision, Mesh openWall, Mesh openCollision)
        {
            if (leaves == null || leaves.Length != 2 || !leaves[0] || !leaves[1] ||
                !leaves[0].TryGetComponent<Renderer>(out var first) || !leaves[1].TryGetComponent<Renderer>(out var second) ||
                !wall || !collision || !openWall || !openCollision) return null;

            // The imported wall has a solid backing behind these two separate lattice panels.
            wall.sharedMesh = openWall;
            collision.sharedMesh = openCollision;
            return TycoonPalaceDoor.CreateWestEntrance("노안당", first, second);
        }

        private static void Install(Transform estate, string building, string firstPath, string secondPath)
        {
            var first = estate.Find(firstPath);
            var second = estate.Find(secondPath);
            if (first == null || second == null ||
                !first.TryGetComponent<Renderer>(out var firstRenderer) ||
                !second.TryGetComponent<Renderer>(out var secondRenderer))
            {
                Debug.LogError($"Cannot install {building} entrance: a door panel is missing.", estate);
                return;
            }

            TycoonPalaceDoor.CreateWestEntrance(building, firstRenderer, secondRenderer);
        }
    }
}
