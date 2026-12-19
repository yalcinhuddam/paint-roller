using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    // Coordinates match Board and PaintMask. A shared tile is created once, regardless of overlap.
    internal sealed class PaintField
    {
        const float Height = 30;
        const float FixtureTop = 22;
        readonly CapsuleBed bed = new();
        const int BatchSize = 250;
        static readonly int Stamp = Shader.PropertyToID("_Stamp");
        internal static readonly int Pigment = Shader.PropertyToID("_Pigment");
        static readonly Color32[] Palette = {
            new(235, 17, 91, 255), new(105, 66, 252, 255), new(9, 214, 137, 255),
            new(255, 91, 32, 255), new(19, 105, 237, 255)
        };
        sealed class Batch
        {
            public readonly Matrix4x4[] Matrices = new Matrix4x4[BatchSize];
            public readonly Vector4[] Stamps = new Vector4[BatchSize];
            public readonly Vector4[] Colors = new Vector4[BatchSize];
            public readonly MaterialPropertyBlock Properties = new();
            public int Count;
        }
        readonly List<Batch> batches = new();
        readonly Camera camera;
        readonly Mesh capsule;
        readonly Material material;
        readonly InkBeads beads;
        static readonly int Clock = Shader.PropertyToID("_PaintClock");
        static readonly int Wave = Shader.PropertyToID("_Wave");
        Vector4 wave;
        readonly Waterline waterline;
        Vector2 lastContact;
        float entryAt;
        static readonly int Entry = Shader.PropertyToID("_Entry");
        float fittedSize;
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
            beads = new InkBeads(mesh, material, cam);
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
            waterline = new Waterline(water, sea.GetComponent<MeshRenderer>());
        }

        public void Build(Board board)
        {
            current = board;
            bed.Reset(board);
            TileCount = Painted = 0;
            NeedsSync = true;
            Ink = board.IsBunny ? BunnyPicture.Fur : Palette[board.Level % Palette.Length];
            material.SetColor("_Ink", Ink);
            beads.Reset();
            waterline.Reset();
            entryAt = Time.unscaledTime;
            lastContact = new Vector2(Board.Width, board.PlayHeight) * .5f;
            foreach (var part in batches) part.Count = 0;
            var size = new Vector3(bed.Pitch * .994f, Height * .5f, bed.Pitch * .994f);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int row = 0; row < bed.Rows; row++)
            for (int col = 0; col < bed.Columns; col++)
            {
                var point = bed.Position(col, row);
                if (point.x < 0 || point.x >= Board.Width || point.y < 0 || point.y >= board.PlayHeight) continue;
                Color ink = Ink;
                float motion = 0;
                if (board.IsBunny && !BunnyPicture.Sample(point, out ink, out motion)) continue;
                foreach (var arm in board.Arms)
                {
                    var origin = arm.Origin;
                    if (board.OnTrack && arm == board.Arms[0])
                        origin.x = Clamp(point.x, Board.TrackLeft, Board.TrackRight);
                    var radius = arm.CutRadius - 1;
                    if ((point-origin).sqrMagnitude > radius*radius) continue;
                    bed.Add(col, row);
                    waterline.Stamp(point, bed.Pitch);
                    int index = TileCount++ / BatchSize;
                    if (index == batches.Count) batches.Add(new Batch());
                    var part = batches[index];
                    int i = part.Count++;
                    part.Matrices[i] = Matrix4x4.TRS(new Vector3(point.x, -size.y, -point.y), Quaternion.identity, size);
                    part.Stamps[i] = Vector4.zero;
                    Color color = linear ? ink.linear : ink;
                    part.Colors[i] = new Vector4(color.r, color.g, color.b, motion);
                    break;
                }
            }
            waterline.Bake();
            foreach (var part in batches)
                if (part.Count > 0) part.Properties.SetVectorArray(Pigment, part.Colors);
            wave = new Vector4(0, 0, 0, -1);
            material.SetVector(Wave, wave);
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
            material.SetFloat(Clock, Time.unscaledTime + 1);
            if (current.InMotion) entryAt = float.NegativeInfinity;
            float entry = SmoothStep(0, 1, (Time.unscaledTime - entryAt) / .24f);
            waterline.Animate(current.Chain, Time.unscaledTime, entry);
            material.SetFloat(Entry, entry);
            if (current.IsBunny && current.Won) camera.orthographicSize = ViewSize();
            if (bed.Step(Time.unscaledDeltaTime, Time.unscaledTime)) UploadPose();
        }

        // Use the closest moving shaft for overlapping sweeps. The colour starts
        // at its head and travels back to the pivot, independent of grid order.
        float FlowDelay(Vector2 point, out Vector2 wake)
        {
            wake = Vector2.zero;
            float best = float.PositiveInfinity, delay = 0;
            foreach (var arm in current.Arms)
            {
                if (!arm.Moving && (!arm.Done || Time.unscaledTime - arm.Removed > .05f)) continue;
                var relative = point - arm.Origin;
                float length = arm.Radius - WiperMesh.GripInset;
                for (int j = 0; j < arm.Blades; j++)
                {
                    Vector2 dir = Board.Direction(arm.BladeAngle(j));
                    float along = Clamp(Vector2.Dot(relative, dir), 0, length);
                    float d = (relative - dir * along).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    wake = Vector2.Perpendicular(dir) * (arm.motion == Board.Motion.Reverse ? -1 : 1);
                    delay = Min(.075f, (length - along) * .00085f);
                }
            }
            return delay;
        }

        // A picture can leave part of a turning circle over the water.
        // Finish the sweep once every actual capsule in reach is painted.
        public bool Covers(PaintMask mask, Board.Arm arm)
        {
            if (!current.IsBunny) return mask.Covers(arm);
            float radius = arm.CutRadius - 1;
            foreach (var part in batches)
            {
                for (int i = 0; i < part.Count; i++)
                {
                    if (part.Stamps[i].x > 0) continue;
                    var m = part.Matrices[i];
                    var pos = new Vector2(m.m03, -m.m23);
                    if ((pos - arm.Origin).sqrMagnitude <= radius * radius && !mask.IsCleared(pos))
                        return false;
                }
            }
            return true;
        }

        public int Apply(PaintMask mask)
        {
            NeedsSync = false;
            int fresh = 0;
            // Zero is untouched. A positive timestamp also drives the brief wet finish.
            float now = Time.unscaledTime;
            float latest = -1;
            foreach (var part in batches)
            {
                int before = fresh;
                for (int i = 0; i < part.Count; i++)
                {
                    if (part.Stamps[i].x > 0) continue;
                    var pos = new Vector2(part.Matrices[i].m03, -part.Matrices[i].m23);
                    if ((current.IsBunny || !current.Won) && !mask.IsCleared(pos)) continue;
                    float start = now + FlowDelay(pos, out var wake);
                    if (start > latest && (!current.Won || mask.IsCleared(pos)))
                    {
                        latest = start;
                        lastContact = pos;
                    }
                    part.Stamps[i].x = 1 + start;
                    if (!current.Won) beads.Emit(pos, start, part.Colors[i], wake);
                    fresh++;
                }
                if (fresh > before) part.Properties.SetVectorArray(Stamp, part.Stamps);
            }
            if (current.Won && wave.w < 0)
            {
                float outer = 1;
                foreach (var part in batches)
                    for (int i = 0; i < part.Count; i++)
                    {
                        var m = part.Matrices[i];
                        outer = Max(outer, (new Vector2(m.m03, -m.m23) - lastContact).sqrMagnitude);
                    }
                wave = new Vector4(lastContact.x, -lastContact.y, .46f / Sqrt(outer), now + 1.16f);
                material.SetVector(Wave, wave);
            }
            Painted += fresh;
            return fresh;
        }

        public void Draw()
        {
            beads.Draw(Time.unscaledTime);
            foreach (var part in batches)
            {
                if (part.Count == 0) break;
                if (SystemInfo.supportsInstancing)
                    Graphics.DrawMeshInstanced(capsule, 0, material, part.Matrices, part.Count, part.Properties,
                        ShadowCastingMode.Off, false, 0, camera, LightProbeUsage.Off);
                else for (int i = 0; i < part.Count; i++)
                {
                    single.SetVector(Stamp, part.Stamps[i]);
                    single.SetVector(Pigment, part.Colors[i]);
                    Graphics.DrawMesh(capsule, part.Matrices[i], material, 0, camera, 0, single,
                        ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
                }
            }
        }

        public void Dispose()
        {
            waterline.Dispose();
            beads.Dispose();
            Object.Destroy(material);
            Object.Destroy(sea);
        }

        float ViewSize()
        {
            if (!current.IsBunny || !current.Won) return fittedSize;
            return fittedSize * SmoothStep(1, 1.05f, (Time.unscaledTime - current.CompletedAt) / .95f);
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
            fittedSize = screen.y * unitsPerPoint * .5f;
            camera.orthographicSize = ViewSize();
            camera.ResetProjectionMatrix();
        }
    }
}
