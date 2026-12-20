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
            public Vector3 Origin, End;
            public Vector4 Color;
            public float Start, Duration, Radius, Arc;
        }
        const int Capacity = 240;
        readonly Bead[] pool = new Bead[Capacity];
        readonly Matrix4x4[] matrices = new Matrix4x4[Capacity];
        readonly Vector4[] colors = new Vector4[Capacity];
        readonly MaterialPropertyBlock properties = new();
        readonly MaterialPropertyBlock single = new();
        readonly Camera camera;
        readonly Material material;
        readonly Mesh mesh;
        readonly System.Random random = new(73);
        int cursor;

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
        }

        float Unit() => (float)random.NextDouble();

        // The source lies on a moving spiral groove. Each drop follows a short
        // ballistic arc, then merges into a painted capsule in the roller's wake.
        public void Emit(Vector3 origin, Vector3 end, Vector4 color, float time, float strength)
        {
            float arc = Lerp(10.5f, 20.5f, strength) + 4.6f * Unit();
            float duration = .245f + .115f * Unit() + .045f * strength;
            AddBead(origin, end, color, time, 1.65f + 1.0f * Unit(), duration, arc);

            // A little satellite drop follows the main one without an unrelated burst.
            if (Unit() < .45f)
            {
                var offset = new Vector3(Unit() - .5f, 0, Unit() - .5f) * 3.6f;
                AddBead(origin, end + offset, color, time + .015f,
                        .65f + .75f * Unit(), duration * .87f, arc * .75f);
            }
        }

        void AddBead(Vector3 origin, Vector3 end, Vector4 color, float time, float radius, float duration, float arc)
        {
            pool[cursor] = new Bead {
                Color = color, Origin = origin, End = end, Start = time,
                Duration = duration, Radius = radius, Arc = arc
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
                Vector3 pos = Vector3.Lerp(b.Origin, b.End, u) + Vector3.up * (4 * b.Arc * u * (1 - u));
                Vector3 velocity = b.End - b.Origin + Vector3.up * (4 * b.Arc * (1 - 2 * u));
                float r = b.Radius * SmoothStep(.46f, 1, u * 8);
                float merge = SmoothStep(0, 1, (u - .82f) / .18f);
                float stretch = 1 + .46f * Abs(2*u - 1) - 1.03f * merge;
                float width = r * (1 + .35f * merge) * (1 - .5f * merge);
                colors[count] = b.Color;
                var rotation = Quaternion.FromToRotation(Vector3.up, velocity.normalized);
                matrices[count++] = Matrix4x4.TRS(pos, rotation, new Vector3(width, r * stretch, width));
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
