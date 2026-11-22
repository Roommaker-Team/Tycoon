using UnityEngine;
using static Unhyeongung.Tycoon.TycoonFieldProps;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonLitterVisuals
    {
        private enum Kind { Bottle, Can, Cup, Wrapper }

        private readonly Material plastic, label, aluminum, red, paper, sleeve, packet;

        public TycoonLitterVisuals(Shader shader)
        {
            plastic = new Material(shader) { color = new Color(.35f, .74f, .84f) };
            label = new Material(shader) { color = new Color(.10f, .36f, .63f) };
            aluminum = new Material(shader) { color = new Color(.64f, .67f, .69f) };
            red = new Material(shader) { color = new Color(.76f, .14f, .095f) };
            paper = new Material(shader) { color = new Color(.92f, .86f, .72f) };
            sleeve = new Material(shader) { color = new Color(.40f, .25f, .14f) };
            packet = new Material(shader) { color = new Color(.90f, .51f, .095f) };
        }

        public Transform Create(Transform parent, out float clearance)
        {
            var kind = (Kind)Random.Range(0, 4);
            clearance = kind == Kind.Wrapper ? .017f : .052f;
            string name = kind switch
            {
                Kind.Bottle => "페트병",
                Kind.Can => "음료 캔",
                Kind.Cup => "종이컵",
                _ => "과자 봉지"
            };
            var item = new GameObject(name).transform;
            item.SetParent(parent, false);
            switch (kind)
            {
                case Kind.Bottle:
                    Cylinder(item, plastic, 0f, .078f, .17f);
                    Cylinder(item, label, -.022f, .082f, .072f);
                    AddPiece(item, PrimitiveType.Sphere, plastic, Vector3.up * .073f, new Vector3(.077f, .077f, .077f));
                    Cylinder(item, label, .116f, .037f, .034f);
                    break;
                case Kind.Can:
                    Cylinder(item, red, 0f, .076f, .128f);
                    Cylinder(item, aluminum, .064f, .079f, .012f);
                    Cylinder(item, aluminum, -.064f, .079f, .012f);
                    AddPiece(item, PrimitiveType.Cube, red, new Vector3(.011f, .073f, 0f), new Vector3(.028f, .004f, .015f));
                    break;
                case Kind.Cup:
                    Cylinder(item, paper, 0f, .082f, .132f);
                    Cylinder(item, sleeve, -.017f, .087f, .065f);
                    Cylinder(item, paper, .067f, .099f, .017f);
                    break;
                default:
                    AddPiece(item, PrimitiveType.Cube, packet, Vector3.zero, new Vector3(.115f, .17f, .024f));
                    AddPiece(item, PrimitiveType.Cube, paper, Vector3.forward * .013f, new Vector3(.08f, .055f, .004f));
                    AddPiece(item, PrimitiveType.Cube, red, Vector3.up * .08f, new Vector3(.12f, .016f, .026f));
                    AddPiece(item, PrimitiveType.Cube, red, Vector3.down * .08f, new Vector3(.12f, .016f, .026f));
                    break;
            }
            return item;
        }

        public void Dispose()
        {
            Object.Destroy(plastic);
            Object.Destroy(label);
            Object.Destroy(aluminum);
            Object.Destroy(red);
            Object.Destroy(paper);
            Object.Destroy(sleeve);
            Object.Destroy(packet);
        }

        private static void Cylinder(Transform parent, Material material, float y, float diameter, float height)
        {
            AddPiece(parent, PrimitiveType.Cylinder, material,
                Vector3.up * y, new Vector3(diameter, height * .5f, diameter));
        }
    }
}
