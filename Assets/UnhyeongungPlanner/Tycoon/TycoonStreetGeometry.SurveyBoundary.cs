using System.Collections.Generic;
using UnityEngine;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonStreetGeometry
    {
        internal const string RetainingWallColliderName = "Retaining wall profile";
        private BoxCollider originalRearBoundary;
        private Vector3 originalRearSize, originalRearCenter;
        private readonly List<GameObject> replacedWallSections = new();

        private void BuildSurveyBoundary()
        {
            // The old straight wall consists of separate visual tiles and one continuous collider.
            var rear = GameObject.Find("/Environment/Estate Perimeter/Rear boundary");
            if (rear != null && rear.TryGetComponent(out originalRearBoundary))
            {
                foreach (Transform tile in rear.transform)
                {
                    if (tile.localPosition.x < SurveyStartX - .015f || !tile.gameObject.activeSelf) continue;
                    replacedWallSections.Add(tile.gameObject);
                    tile.gameObject.SetActive(false);
                }
                originalRearSize = originalRearBoundary.size;
                originalRearCenter = originalRearBoundary.center;
                float west = originalRearCenter.x - originalRearSize.x * .5f;
                originalRearBoundary.size = new Vector3(SurveyStartX - west, originalRearSize.y, originalRearSize.z);
                originalRearBoundary.center = new Vector3((west + SurveyStartX) * .5f, originalRearCenter.y, originalRearCenter.z);
            }

            var fence = Group("Upper garden railing");
            var finish = Material(metal.shader, "Garden railing painted metal", "#8C948A", smoothness: .26f);
            var rails = SurfaceFor(finish);
            var barrier = new Surface();
            Vector3 OnBank(float x, float z) => new Vector3(x, SurveyBankY(x, z), z);
            var previous = OnBank(SurveyStartX, SurveyWallZ(SurveyStartX) - .1f);
            RunTo(SurveyStartX, SurveyCrestZ(SurveyStartX), 3);
            const int bays = 40;
            for (int i = 1; i <= bays; ++i)
            {
                float x = Mathf.Lerp(SurveyStartX, SurveyEndX, (float)i / bays);
                RunTo(x, SurveyCrestZ(x), 1);
            }
            RunTo(SurveyEndX, SurveyWallZ(SurveyEndX) - .1f, 3);
            Flush(fence);
            var mesh = barrier.Mesh();
            mesh.name = "Garden railing collision";
            assets.Add(mesh);
            fence.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;

            void RunTo(float endX, float endZ, int spans)
            {
                Vector3 start = previous;
                for (int s = 1; s <= spans; ++s)
                {
                    float t = (float)s / spans;
                    Vector3 end = OnBank(Mathf.Lerp(start.x, endX, t), Mathf.Lerp(start.z, endZ, t));
                    Vector3 a = previous, b = end;
                    var side = Vector3.Cross(Vector3.up, b-a).normalized;
                    const float height = 1.22f;
                    foreach (float y in new[] { .22f, 1.08f })
                    {
                        var bottom = Vector3.up * (y - .014f);
                        var top = Vector3.up * (y + .014f);
                        var width = side * .014f;
                        rails.Face(a+bottom+width,b+bottom+width,b+top+width,a+top+width,2);
                        rails.Face(b+bottom-width,a+bottom-width,a+top-width,b+top-width,2);
                        rails.Face(a+top+width,b+top+width,b+top-width,a+top-width,1);
                        rails.Face(a+bottom-width,b+bottom-width,b+bottom+width,a+bottom+width,1);
                    }
                    for (int j = 0; j < 8; ++j)
                    {
                        var p = Vector3.Lerp(a,b,j/8f);
                        float half = j == 0 ? .024f : .012f;
                        Box(finish,p.x,p.y+(j==0 ? -.06f : .18f),p.z,2*half,j==0 ? height+.06f : .97f,2*half);
                    }
                    // A thin continuous collision surface follows the visible pickets and the crest.
                    Vector3 low = Vector3.down*.09f, high = Vector3.up*height;
                    barrier.Face(a+low,b+low,b+high,a+high,2);
                    barrier.Face(b+low,a+low,a+high,b+high,2);
                    previous=end;
                }
            }
        }

        private void RestoreSurveyBoundary()
        {
            if (originalRearBoundary != null)
            {
                originalRearBoundary.center = originalRearCenter;
                originalRearBoundary.size = originalRearSize;
            }
            foreach (var tile in replacedWallSections)
                if (tile != null) tile.SetActive(true);
        }
    }
}
