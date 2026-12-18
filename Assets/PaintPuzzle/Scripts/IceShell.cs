using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    // Each cell in the frozen shell becomes one solid shard on release.
    internal sealed class IceShell
    {
        struct Shard
        {
            public int start, end;
            public Vector3 center, velocity, spin;
        }

        readonly Mesh mesh = new() { name = "Cracked ice" };
        readonly MeshRenderer renderer;
        readonly Material material;
        readonly List<Shard> shards = new();
        readonly List<Vector3> shape = new();
        readonly List<Color32> colors = new();
        readonly List<int> indices = new();
        Vector3[] vertices;
        Matrix4x4 pose;
        float length;
        bool visible;

        public IceShell(Transform root, int layer, Shader shader)
        {
            var obj = new GameObject("Ice", typeof(MeshFilter), typeof(MeshRenderer));
            obj.layer = layer;
            obj.transform.SetParent(root, false);
            mesh.MarkDynamic();
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(shader);
            renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        public void Bind(Board.Arm arm)
        {
            visible = true;
            pose = Matrix4x4.zero;
            if (length == arm.Radius) return;
            length = arm.Radius;
            shards.Clear(); shape.Clear(); colors.Clear(); indices.Clear();
            // The end of the shell must wrap the full sweep of the rotor.
            var outline = new List<Vector2> { new(-13,-5), new(-9,-11), new(0,-13) };
            var axle = new Vector2(length - WiperMesh.GripInset, 0);
            for (int i = -4; i <= 4; i++)
                outline.Add(axle + Board.Direction(i * PI / 8) * (WiperMesh.GripRadius + 2));
            outline.Add(new Vector2(0, 13));
            outline.Add(new Vector2(-9, 11));
            outline.Add(new Vector2(-13, 5));
            var sites = new List<Vector2>();
            var random = new System.Random(31);
            float Noise() => (float)random.NextDouble() - .5f;
            for (float x = -6; x < length + 6; x += 10)
            {
                sites.Add(new Vector2(x + Noise() * 5, 4 + Noise() * 6));
                sites.Add(new Vector2(x + 3 + Noise() * 5, -4 + Noise() * 6));
            }
            foreach (var site in sites)
            {
                var cell = outline;
                foreach (var other in sites)
                    if (site != other) cell = Clip(cell, (site + other) * .5f, other - site);
                if (cell.Count < 3) continue;
                Vector2 center = Vector2.zero;
                foreach (var p in cell) center += p;
                center /= cell.Count;
                var shard = new Shard {
                    start = shape.Count, center = new Vector3(center.x, center.y, -10),
                    velocity = new Vector3(Noise() * 220, 62 + Noise() * 145, -35 - Noise() * 44),
                    spin = new Vector3(Noise(), Noise(), Noise()) * 1050
                };
                var top = new Vector3(center.x, center.y, -17.8f + Noise() * 2);
                var bottom = new Vector3(center.x, center.y, -2);
                for (int i = 0; i < cell.Count; i++)
                {
                    Vector2 a = cell[i], b = cell[(i + 1) % cell.Count];
                    Vector3 Rim(Vector2 p, float scale, float z)
                        => new(center.x + (p.x - center.x) * scale, center.y + (p.y - center.y) * scale, z);
                    var u = Rim(a, .78f, -16.4f);
                    var v = Rim(b, .78f, -16.4f);
                    var q = Rim(a, .98f, -12f);
                    var r = Rim(b, .98f, -12f);
                    Face(top, u, v, Color.Lerp(new Color32(56,156,217,104), new Color32(185,245,255,169), Noise()+.5f));
                    Face(u, q, r, new Color32(93,184,242,205));
                    Face(u, r, v, new Color32(233,255,255,240));
                    Face(q, bottom, r, new Color32(50,133,209,220));
                }
                shard.end = shape.Count;
                shards.Add(shard);
            }
            vertices = new Vector3[shape.Count];
            mesh.Clear();
            mesh.SetVertices(shape);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }

        // Clip the silhouette to points closer to this seed than its neighbour.
        static List<Vector2> Clip(List<Vector2> polygon, Vector2 midpoint, Vector2 normal)
        {
            if (polygon.Count == 0) return polygon;
            var result = new List<Vector2>();
            Vector2 a = polygon[polygon.Count - 1];
            float da = Vector2.Dot(a - midpoint, normal);
            foreach (var b in polygon)
            {
                float db = Vector2.Dot(b - midpoint, normal);
                if ((da < 0) != (db < 0)) result.Add(Vector2.Lerp(a, b, da / (da - db)));
                if (db < 0) result.Add(b);
                a = b; da = db;
            }
            return result;
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Color32 tint)
        {
            int n = shape.Count;
            shape.Add(a); shape.Add(b); shape.Add(c);
            colors.Add(tint); colors.Add(tint); colors.Add(tint);
            indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
        }

        public bool Render(Transform model, float age)
        {
            if (!visible) return false;
            if (age >= .85f) { Hide(); return true; }
            if (age < 0 || !renderer.enabled)
            {
                var next = renderer.transform.worldToLocalMatrix * model.localToWorldMatrix;
                if (renderer.enabled && pose == next) return false;
                pose = next;
            }
            renderer.enabled = true;
            float t = Max(0, age);
            material.SetFloat("_Burst", age < 0 ? 0 : Clamp01(1 - t / .14f));
            foreach (var shard in shards)
            {
                // Freeze the old pose so moving the released scraper cannot drag the debris.
                var center = pose.MultiplyPoint3x4(shard.center);
                var at = center + shard.velocity * t + Vector3.down * (610 * t * t);
                var turn = Quaternion.Euler(shard.spin * t);
                float scale = 1 - SmoothStep(0, 1, (t - .36f) / .47f);
                for (int j = shard.start; j < shard.end; j++)
                    vertices[j] = at + turn * pose.MultiplyVector(shape[j] - shard.center) * scale;
            }
            mesh.SetVertices(vertices);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return true;
        }

        public void Hide() => visible = renderer.enabled = false;
        public void Dispose()
        {
            Object.Destroy(material);
            Object.Destroy(mesh);
        }
    }
}
