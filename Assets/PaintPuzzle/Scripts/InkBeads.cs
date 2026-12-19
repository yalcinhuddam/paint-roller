using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    // A small pool of opaque drops. They share the field's light and depth buffer,
    // so a drop can disappear behind a roller and sink back into its own tile.
    internal sealed class InkBeads
    {
        struct Bead
        {
            public Vector3 End, Drift;
            public Vector4 Color;
            public float Start, Duration, Radius;
        }
        const int Capacity = 144;
        readonly Bead[] pool = new Bead[Capacity];
        readonly Matrix4x4[] matrices = new Matrix4x4[Capacity];
        readonly Vector4[] colors = new Vector4[Capacity];
        readonly MaterialPropertyBlock properties = new();
        readonly MaterialPropertyBlock single = new();
        readonly Camera camera;
        readonly Material material;
        readonly Mesh mesh;
        readonly System.Random random = new(73);
        int cursor, skip;

        public InkBeads(Mesh capsule, Material tile, Camera cam)
        {
            camera = cam;
            mesh = capsule;
            material = new Material(tile) { enableInstancing = true };
            material.SetFloat("_Bead", 1);
        }

        public void Reset()
        {
            System.Array.Clear(pool, 0, pool.Length);
            cursor = 0;
            skip = 2;
        }

        float Unit() => (float)random.NextDouble();

        public void Emit(Vector2 point, float time, Vector4 color, Vector2 wake)
        {
            if (--skip > 0) return;
            skip = random.Next(3, 6);
            AddBead(point, wake, color, time, 1.3f + 1.25f * Unit(), .25f + .09f * Unit());

            // Occasional pairs of small droplets break up the rhythm.
            if (Unit() < .42f)
                AddBead(point, wake, color, time + .024f, .75f + .55f * Unit(), .27f + .10f * Unit());
        }

        void AddBead(Vector2 point, Vector2 wake, Vector4 color, float time, float radius, float duration)
        {
            var dir = (Board.Direction(Unit() * Board.Tau) + wake * .85f).normalized;
            pool[cursor] = new Bead {
                Color = color,
                End = new Vector3(point.x, -1, -point.y),
                Drift = new Vector3(dir.x, 0, -dir.y) * (3.5f + 6 * Unit()),
                Start = time + .052f, Duration = duration, Radius = radius
            };
            cursor = (cursor + 1) % pool.Length;
        }

        public void Draw(float now)
        {
            int count = 0;
            foreach (var b in pool)
            {
                float t = now - b.Start;
                if (t < 0 || t >= b.Duration) continue;
                float u = t / b.Duration;
                var pos = b.End + b.Drift * (1 - u);
                pos.y += 930 * t * (b.Duration - t);
                float r = b.Radius * SmoothStep(.3f, 1, u * 7);
                float merge = SmoothStep(0, 1, (u - .86f) / .14f);
                float stretch = 1 + .35f * Abs(2*u - 1) - merge;
                float width = r * (1 + .5f * merge);
                colors[count] = b.Color;
                matrices[count++] = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(width, r * stretch, width));
            }
            if (count == 0) return;
            if (SystemInfo.supportsInstancing)
            {
                properties.SetVectorArray(PaintField.Pigment, colors);
                Graphics.DrawMeshInstanced(mesh, 0, material, matrices, count, properties,
                    ShadowCastingMode.Off, false, 0, camera, LightProbeUsage.Off);
            }
            else for (int i = 0; i < count; i++)
            {
                single.SetVector(PaintField.Pigment, colors[i]);
                Graphics.DrawMesh(mesh, matrices[i], material, 0, camera, 0, single,
                    ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
            }
        }

        public void Dispose() => Object.Destroy(material);
    }
}
