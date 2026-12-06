using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Unhyeongung.Tycoon
{
    internal sealed class TycoonFacadeReflections
    {
        private static readonly int CubemapId = Shader.PropertyToID("_StreetReflection");
        private static readonly int ReadyId = Shader.PropertyToID("_ReflectionReady");
        private static readonly int MinimumId = Shader.PropertyToID("_ProbeMinimum");
        private static readonly int MaximumId = Shader.PropertyToID("_ProbeMaximum");
        private static readonly int OriginId = Shader.PropertyToID("_ProbeOrigin");

        // These rotations follow the face order expected by a Unity cubemap.
        private static readonly Quaternion[] FaceViews =
        {
            Quaternion.LookRotation(Vector3.right, Vector3.up),
            Quaternion.LookRotation(Vector3.left, Vector3.up),
            Quaternion.LookRotation(Vector3.up, Vector3.back),
            Quaternion.LookRotation(Vector3.down, Vector3.forward),
            Quaternion.LookRotation(Vector3.forward, Vector3.up),
            Quaternion.LookRotation(Vector3.back, Vector3.up)
        };

        private readonly Camera camera;
        private readonly Capture[] areas;
        private readonly RenderPipeline.StandardRequest request = new();
        private int area, face;
        private bool repeat;

        public TycoonFacadeReflections(Transform parent, int cullingMask, Material glass, Material shadedGlass,
            Material courtyardGlass, Material entranceGlass)
        {
            var helper = new GameObject("Facade reflection camera");
            helper.transform.SetParent(parent, false);
            camera = helper.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.cullingMask = cullingMask & ~(1 << 5);
            camera.aspect = 1f;
            camera.fieldOfView = 90f;
            camera.nearClipPlane = .25f;
            camera.farClipPlane = TycoonNamsan.ViewDistance;
            camera.allowMSAA = false;
            camera.useOcclusionCulling = false;

            areas = new[]
            {
                new Capture("Samil-daero reflections", TycoonSitePlan.StreetPoint(new Vector3(-61f, 7.1f, 13f)),
                    new Bounds(TycoonSitePlan.StreetPoint(new Vector3(-65f, 18f, 13f)), new Vector3(222f, 68f, 130f)),
                    256, glass, shadedGlass, entranceGlass),
                new Capture("Courtyard reflections", new Vector3(28f, 6.4f, -28f),
                    new Bounds(new Vector3(29f, 15f, -42f), new Vector3(144f, 50f, 190f)),
                    128, courtyardGlass)
            };
        }

        public void Refresh()
        {
            if (face == 0) area = 0;
            else repeat = true;
        }

        public void Tick()
        {
            if (area >= areas.Length) return;
            var capture = areas[area];
            camera.transform.SetPositionAndRotation(capture.Origin, FaceViews[face]);
            request.destination = capture.Frame;
            if (!RenderPipeline.SupportsRenderRequest(camera, request))
            {
                area = areas.Length;
                return;
            }

            // Rendering one face per frame avoids a large stall when a new day starts.
            RenderPipeline.SubmitRenderRequest(camera, request);
            capture.CopyFace(face);
            if (++face != FaceViews.Length) return;

            capture.Publish();
            face = 0;
            if (++area != areas.Length || !repeat) return;
            repeat = false;
            area = 0;
        }

        public void Dispose()
        {
            foreach (var capture in areas) capture.Dispose();
        }

        private sealed class Capture
        {
            public readonly Vector3 Origin;
            private readonly Material[] windows;
            private RenderTexture visible, scratch;
            public readonly RenderTexture Frame;
            private readonly RenderTexture invertedFrame;

            public Capture(string name, Vector3 origin, Bounds projection, int resolution, params Material[] materials)
            {
                Origin = origin;
                windows = materials;
                visible = CreateTexture(name, resolution);
                scratch = CreateTexture(name, resolution);
                Frame = CreateFrame(name, resolution, 24);
                invertedFrame = CreateFrame(name, resolution, 0);
                foreach (var material in materials)
                {
                    material.SetVector(OriginId, origin);
                    material.SetVector(MinimumId, projection.min);
                    material.SetVector(MaximumId, projection.max);
                }
            }

            public void CopyFace(int face)
            {
                // Offscreen camera pixels use screen-space Y. Unity cubemap faces use the opposite row order.
                Graphics.Blit(Frame, invertedFrame, new Vector2(1f, -1f), new Vector2(0f, 1f));
                Graphics.CopyTexture(invertedFrame, 0, 0, scratch, face, 0);
            }

            public void Publish()
            {
                scratch.GenerateMips();
                (visible, scratch) = (scratch, visible);
                foreach (var material in windows)
                {
                    material.SetTexture(CubemapId, visible);
                    material.SetFloat(ReadyId, 1f);
                }
            }

            public void Dispose()
            {
                Object.Destroy(visible);
                Object.Destroy(scratch);
                Object.Destroy(Frame);
                Object.Destroy(invertedFrame);
            }

            private static RenderTexture CreateFrame(string name, int resolution, int depth)
            {
                var frame = new RenderTexture(resolution, resolution, depth, RenderTextureFormat.ARGBHalf,
                    RenderTextureReadWrite.Linear) { name = name + " render face" };
                frame.Create();
                return frame;
            }

            private static RenderTexture CreateTexture(string name, int resolution)
            {
                var cube = new RenderTexture(resolution, resolution, 0, RenderTextureFormat.ARGBHalf,
                    RenderTextureReadWrite.Linear)
                {
                    name = name,
                    dimension = TextureDimension.Cube,
                    useMipMap = true,
                    autoGenerateMips = false,
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                cube.Create();
                return cube;
            }
        }
    }
}
