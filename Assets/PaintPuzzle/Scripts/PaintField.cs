using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    // Coordinates match Board and PaintMask. A shared tile is created once, regardless of overlap.
    internal sealed class PaintField
    {
        const float Pitch = CapsuleBed.Pitch;
        const float Height = Pitch * 3f;
        const float FixtureTop = 22;
        readonly CapsuleBed bed = new();
        const int BatchSize = 250;
        static readonly int Stamp = Shader.PropertyToID("_Stamp");
        static readonly Color32[] Palette = {
            new(246, 5, 89, 255), new(105, 66, 252, 255), new(9, 214, 137, 255),
            new(255, 91, 32, 255), new(36, 116, 255, 255)
        };
        sealed class Batch
        {
            public readonly Matrix4x4[] Matrices = new Matrix4x4[BatchSize];
            public readonly Vector4[] Stamps = new Vector4[BatchSize];
            public readonly MaterialPropertyBlock Properties = new();
            public int Count;
        }
        readonly List<Batch> batches = new();
        readonly Camera camera;
        readonly Mesh capsule;
        readonly Material material;
        readonly GameObject sea;
        readonly MaterialPropertyBlock single = new();
        Board current;
        public bool NeedsSync;
        public int Painted { get; private set; }
        public int TileCount { get; private set; }
        public Color Ink { get; private set; }

        public PaintField(Transform parent, Camera cam, Mesh mesh, Material tile, Material water)
        {
            capsule = mesh;
            material = new Material(tile) { enableInstancing = true };
            camera = cam;
            camera.orthographic = true;
            camera.allowHDR = false;
            camera.useOcclusionCulling = false;
            sea = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(sea.GetComponent<Collider>());
            sea.name = "Water";
            sea.transform.SetParent(parent, false);
            sea.transform.localPosition = new Vector3(160, -Height - 1.5f, -360);
            sea.transform.localRotation = Quaternion.Euler(90, 0, 0);
            sea.transform.localScale = Vector3.one * 7200;
            sea.GetComponent<MeshRenderer>().sharedMaterial = water;
        }

        public void Build(Board board)
        {
            current = board;
            bed.Reset(board);
            TileCount = Painted = 0;
            NeedsSync = true;
            Ink = Palette[board.Level % Palette.Length];
            material.SetColor("_Ink", Ink);
            foreach (var part in batches) part.Count = 0;
            var size = new Vector3(Pitch * 1.02f, Height * .5f, Pitch * 1.02f);
            for (float y = Pitch/2; y < board.PlayHeight; y += Pitch)
            for (float x = Pitch/2; x < Board.Width; x += Pitch)
            {
                var point = new Vector2(x, y);
                foreach (var arm in board.Arms)
                {
                    var origin = arm.Origin;
                    if (board.OnTrack && arm == board.Arms[0])
                        origin.x = Clamp(point.x, Board.TrackLeft, Board.TrackRight);
                    var radius = arm.CutRadius - 1;
                    if ((point-origin).sqrMagnitude > radius*radius) continue;
                    bed.Add(point);
                    int index = TileCount++ / BatchSize;
                    if (index == batches.Count) batches.Add(new Batch());
                    var part = batches[index];
                    int i = part.Count++;
                    part.Matrices[i] = Matrix4x4.TRS(new Vector3(x,-size.y,-y), Quaternion.identity, size);
                    part.Stamps[i] = Vector4.zero;
                    break;
                }
            }
            bed.Initialize(Time.unscaledTime);
            UploadPose();
        }

        void UploadPose()
        {
            int index = 0;
            foreach (var part in batches)
            {
                if (part.Count == 0) break;
                for (int i = 0; i < part.Count; i++)
                {
                    var offset = bed.Offset(index++);
                    part.Stamps[i] = new Vector4(part.Stamps[i].x, offset.x, -offset.y, offset.z);
                }
                part.Properties.SetVectorArray(Stamp, part.Stamps);
            }
        }

        public void Animate()
        {
            if (bed.Step(Time.unscaledDeltaTime, Time.unscaledTime)) UploadPose();
        }

        public int Apply(PaintMask mask, PaintDrops drops)
        {
            NeedsSync = false;
            int fresh = 0;
            // Zero is untouched. A positive timestamp also drives the brief wet finish.
            float stamp = 1 + Time.time;
            foreach (var part in batches)
            {
                for (int i = 0; i < part.Count; i++)
                {
                    if (part.Stamps[i].x > 0) continue;
                    var pos = new Vector2(part.Matrices[i].m03, -part.Matrices[i].m23);
                    if (!current.Won && !mask.IsCleared(pos)) continue;
                    part.Stamps[i].x = stamp;
                    if (fresh < 24 && (i % 3) == 0) drops.Splash(pos);
                    fresh++;
                }
                if (fresh > 0) part.Properties.SetVectorArray(Stamp, part.Stamps);
            }
            Painted += fresh;
            return fresh;
        }

        public void Draw()
        {
            foreach (var part in batches)
            {
                if (part.Count == 0) break;
                if (SystemInfo.supportsInstancing)
                    Graphics.DrawMeshInstanced(capsule, 0, material, part.Matrices, part.Count, part.Properties,
                        ShadowCastingMode.Off, false, 0, camera, LightProbeUsage.Off);
                else for (int i = 0; i < part.Count; i++)
                {
                    single.SetVector(Stamp, part.Stamps[i]);
                    Graphics.DrawMesh(capsule, part.Matrices[i], material, 0, camera, 0, single,
                        ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
                }
            }
        }

        public void Dispose()
        {
            Object.Destroy(material);
            Object.Destroy(sea);
        }

        public Vector2 BoardPoint(float u, float v)
        {
            var ray = camera.ViewportPointToRay(new Vector3(u, v, 0));
            var hit = ray.GetPoint(-ray.origin.y / ray.direction.y);
            return new Vector2(hit.x, -hit.z);
        }

        // Fit the entire sweep, including completed rollers, so the board never
        // moves under a finger. The long board axis follows the device orientation.
        public void Fit(Board board, Vector2 screen, Vector2 offset, Vector2 room, float tilt, bool landscape)
        {
            var view = camera.transform;
            view.rotation = Quaternion.Euler(tilt, landscape ? 90 : 0, 0);
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var arm in board.Arms)
            {
                Vector2 low = arm.Origin, high = arm.Origin;
                if (board.OnTrack && arm == board.Arms[0])
                {
                    low.x = Board.TrackLeft;
                    high.x = Board.TrackRight;
                }
                Vector2 rim = Vector2.one * (arm.CutRadius + 4);
                min = Vector2.Min(min, low - rim);
                max = Vector2.Max(max, high + rim);
            }

            Vector2 middle = (min + max) * .5f;
            Vector2 size = max - min;
            if (landscape) size = new Vector2(size.y, size.x);
            // Project the board's depth and its vertical extent (capsule bottoms to top of ice).
            size.y = size.y * Sin(tilt * Deg2Rad) + (Height + FixtureTop) * Cos(tilt * Deg2Rad);
            float unitsPerPoint = Max(size.x / room.x, size.y / room.y);
            var target = new Vector3(middle.x, (FixtureTop - Height) * .5f, -middle.y);
            target -= (view.right * offset.x + view.up * offset.y) * unitsPerPoint;
            view.position = target - view.forward * 1000;
            camera.nearClipPlane = 1;
            camera.farClipPlane = 2500;
            camera.aspect = screen.x / screen.y;
            camera.orthographicSize = screen.y * unitsPerPoint * .5f;
            camera.ResetProjectionMatrix();
        }
    }
}
