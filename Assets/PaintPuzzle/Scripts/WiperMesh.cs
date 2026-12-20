using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    // Shared vertex layout for the wipers and chain. Height above the tiles is -Z.
    internal abstract class HardwareMesh
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector3> normals = new();
        readonly List<Color32> colors = new();
        readonly List<Vector2> surfaces = new();
        readonly List<int> indices = new();
        protected int Count => vertices.Count;

        protected void Vertex(Vector3 point, Vector3 normal, Color32 color, Vector2 surface)
        {
            vertices.Add(point);
            normals.Add(normal);
            colors.Add(color);
            surfaces.Add(surface);
        }

        protected void Triangle(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        protected Mesh Finish(string name, bool dynamicMesh = false)
        {
            var mesh = new Mesh { name = name };
            if (dynamicMesh) mesh.MarkDynamic();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, surfaces);
            mesh.SetTriangles(indices, 0);
            if (!dynamicMesh) mesh.UploadMeshData(true);
            return mesh;
        }

        protected static readonly Color32 Rubber = new(25, 35, 43, 255);
        protected static readonly Color32 Graphite = new(56, 78, 91, 255);
        protected static readonly Color32 Steel = new(196, 209, 217, 255);
        protected static readonly Color32 Enamel = new(255, 255, 255, 255);

        protected void Disc(float radius, float bottom, float top, float bevel, Color32 color, float x = 0, float y = 0)
            => Part(-radius, radius, radius, radius, bottom, top, bevel, color, 0, x, y);

        // Rounded rectangle spanning [left,right], with a rolled edge on its top face.
        protected void Part(float left, float right, float half, float corner, float bottom,
                  float top, float bevel, Color32 color, float rotation = 0, float x = 0, float y = 0)
        {
            Vector2 surface = new(color.Equals(Enamel) ? 1 : 0,
                                  color.Equals(Steel) ? 1 : color.Equals(Graphite) ? .6f : color.a == 254 ? .52f : 0);
            var turn = Quaternion.AngleAxis(rotation * Rad2Deg, Vector3.forward);
            int start = Count;
            bool circle = right - left == 2 * corner && half == corner;
            int count = circle ? (half < 2 ? 16 : 40) : 24;
            for (int i = 0; i < count; i++)
            {
                int side = i / 6;
                float a = circle ? i * Board.Tau / count : (side + i % 6 / 5f) * PI * .5f;
                Vector3 dir = turn * new Vector3(Cos(a), Sin(a), 0);
                Vector3 center = turn * new Vector3(side == 0 || side == 3 ? right - corner : left + corner,
                    side < 2 ? half - corner : corner - half, 0);
                var edge = center + dir * corner + new Vector3(x, y, 0);
                Vertex(edge + Vector3.back * bottom, dir, color, surface);
                for (int j = 0; j <= 3; j++)
                {
                    float angle = j * PI / 6;
                    Vector3 normal = dir * Cos(angle) + Vector3.back * Sin(angle);
                    Vertex(edge - dir * bevel + Vector3.back * (top - bevel) + normal * bevel, normal, color, surface);
                }
            }
            const int steps = 5;
            int cap = Count;
            Vector3 middle = turn * new Vector3((left + right) / 2, 0, 0) + new Vector3(x, y, 0);
            Vertex(middle + Vector3.back * top, Vector3.back, color, surface);
            Vertex(middle + Vector3.back * bottom, Vector3.forward, color, surface);
            for (int i = 0; i < count; i++)
            {
                int a = start + i * steps, b = start + (i + 1) % count * steps;
                Triangle(cap, b + steps - 1, a + steps - 1);
                Triangle(cap + 1, a, b);
                for (int j = 0; j < steps - 1; j++)
                {
                    Triangle(a + j, a + j + 1, b + j);
                    Triangle(b + j, a + j + 1, b + j + 1);
                }
            }
        }
    }

    // Local +X runs from the pivot to the tip.
    internal sealed class WiperMesh : HardwareMesh
    {
        // The rim of the head reaches the outside of the painted disc.
        public const float GripRadius = 19, GripInset = GripRadius - Board.Rail;
        public const float PivotRadius = Board.Hub * 1.25f, TouchPlane = -4.6f;

        // The full-length sponge is aligned with +X. Z is height in cutter space.
        public const float SpongeStart = 9.3f, SpongeRadius = 15f, GrooveRadius = 11.8f;
        public const float CollarRadius = 8.3f;
        // Only the compressed core pushes the capsules apart.
        public const float ContactRadius = 10.6f;
        public const float SpongeCenterZ = -8.0f;
        // Lower the whole roller assembly without changing the physics footprint.
        public const float RollerPlane = TouchPlane - 2.4f;
        public const float SpongeHeight = RollerPlane - SpongeCenterZ;

        public static float SpongeEnd(float radius) => radius + Board.Rail - 3.6f;
        public static float SpongePitch(float radius)
        {
            float span = SpongeEnd(radius) - SpongeStart;
            return span / Max(1, RoundToInt(span / 46f));
        }

        // A signed spin is determined by the arm's actual angular displacement.
        // The radius-dependent ratio keeps even the longest roller readable at 60 Hz.
        public static float Spin(float radius, float angle) =>
            -angle * Clamp((SpongeStart + SpongeEnd(radius)) / (2 * SpongeRadius) * .86f, 2.5f, 5.4f);

        // The same rounded lobe drives the pressure wave and the baked surface.
        public static float Profile(float phase) => Pow(Abs(Sin(.5f * phase)), .62f);

        public static float NearestGroove(float radius, float spin, float releaseAngle, float at)
        {
            float pitch = SpongePitch(radius);
            float first = SpongeStart + Repeat(releaseAngle - spin, Board.Tau) * pitch / Board.Tau;
            float end = SpongeEnd(radius);
            int min = CeilToInt((SpongeStart + 2 - first) / pitch);
            int max = FloorToInt((end - 2 - first) / pitch);
            return min <= max ? first + Clamp(RoundToInt((at - first) / pitch), min, max) * pitch
                : Clamp(at, SpongeStart, end);
        }

        static readonly Color32 Cream = new(255, 247, 216, 255);
        static readonly Color32 Brass = new(249, 181, 51, 254);

        void Button(float x, float radius)
        {
            const float lift = 7.2f;
            Disc(radius * .94f, -12 + lift, -6 + lift, 1.5f, Cream, x);
            Disc(radius, -9 + lift, -.7f + lift, 2.4f, Enamel, x);
            Disc(radius * .71f, -1.2f + lift, 1.9f + lift, 2.25f, Cream, x);
            Disc(radius * .247f, 1.85f + lift, 2.7f + lift, .6f, Brass, x);
            Disc(radius * .204f, 2.5f + lift, 4.6f + lift, 1.85f, Brass, x);
        }

        // An unwrapped 2D tile carries one turn of the roller. The simple
        // cylinder provides depth against the capsule bed at any arm angle.
        void VelvetSleeve(float length)
        {
            const int around = 32;
            float span = SpongeEnd(length) - SpongeStart;
            float pitch = SpongePitch(length);
            int slices = CeilToInt(span / 1.4f);
            int first = Count;
            for (int i = 0; i <= slices; i++)
            {
                float along = span * i / slices;
                float edge = Min(along, span - along);
                float endSlope = 1 - Clamp01(edge / 6f);
                float taper = Sqrt(1 - endSlope * endSlope);
                float radius = Lerp(CollarRadius, SpongeRadius, taper);
                float bevel = along < span * .5f ? -endSlope : endSlope;
                for (int j = 0; j <= around; j++)
                {
                    float turn = j / (float)around;
                    var radial = new Vector3(0, Cos(turn * Board.Tau), Sin(turn * Board.Tau));
                    var center = new Vector3(SpongeStart + along, 0, SpongeCenterZ);
                    var normal = radial * taper + Vector3.right * bevel;
                    // Negative V distinguishes the fabric from the metal hardware.
                    Vertex(center + radial * radius, normal, Enamel, new Vector2(along / pitch, -1 - turn));
                    if (i == 0 || j == 0) continue;
                    int a = first + (i - 1) * (around + 1) + j - 1;
                    int d = a + around + 1;
                    Triangle(a, a + 1, d);
                    Triangle(a + 1, d + 1, d);
                }
            }
        }

        // Model the cream collars and the small brass pin in the horizontal axis.
        void AxialCap(float left, float right, float radius, float bevel, Color32 tint, bool metal)
        {
            const int around = 32;
            float[] x = {left, left + bevel, right - bevel, right};
            float[] r = {radius - bevel, radius, radius, radius - bevel};
            Vector2 surface = new(0, metal ? .52f : 0);
            int first = Count;
            for (int i = 0; i < x.Length; ++i)
            for (int j = 0; j <= around; ++j)
            {
                float angle = j * Board.Tau / around;
                var radial = new Vector3(0, Cos(angle), Sin(angle));
                var n = (radial + Vector3.right * (i == 0 ? -.8f : i == 3 ? .8f : 0)).normalized;
                Vertex(new Vector3(x[i], 0, SpongeCenterZ) + radial * r[i], n, tint, surface);
                if (i == 0 || j == 0) continue;
                int a = first + (i - 1) * (around + 1) + j - 1;
                int d = a + around + 1;
                Triangle(a, a + 1, d);
                Triangle(a + 1, d + 1, d);
            }
            for (int side = 0; side < 2; ++side)
            {
                int ring = Count;
                float at = side == 0 ? left : right;
                Vector3 normal = side == 0 ? Vector3.left : Vector3.right;
                Vertex(new Vector3(at, 0, SpongeCenterZ), normal, tint, surface);
                for (int j = 0; j <= around; ++j)
                {
                    float angle = j * Board.Tau / around;
                    Vertex(new Vector3(at, (radius - bevel) * Cos(angle), SpongeCenterZ + (radius - bevel) * Sin(angle)),
                           normal, tint, surface);
                    if (j == 0) continue;
                    if (side == 0) Triangle(ring, ring + j + 1, ring + j);
                    else Triangle(ring, ring + j, ring + j + 1);
                }
            }
        }

        // UV.x stores the centre of the enamel drop for counter-rotation in Roller.shader.
        void PaintDrop(float x, float height)
        {
            const int sides = 36, rings = 6;
            var surface = new Vector2(x, -.25f);
            int center = Count;
            Vertex(new Vector3(x, 0, -height - 2.8f), Vector3.back, Enamel, surface);
            for (int ring = 1; ring <= rings; ring++)
            {
                float theta = ring * PI / (2 * rings);
                int first = Count;
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Board.Tau / sides;
                    float c = Cos(a), sin = Sin(a), tail = Max(0, -c);
                    float u = 6.5f * c - 3.35f * Pow(tail, 10);
                    float v = 6.05f * sin * (1 + .32f * c);
                    var outward = new Vector3(6.05f * (c + .32f * Cos(2 * a)),
                        sin * (6.5f + 33.5f * Pow(tail, 9)), 0).normalized;
                    var normal = (outward * (.48f * Sin(theta)) + Vector3.back * Cos(theta)).normalized;
                    Vertex(new Vector3(x + u * Sin(theta), v * Sin(theta), -height - 2.8f * Cos(theta)),
                        normal, Enamel, surface);
                    int b = first + (j + 1) % sides, k = first + j;
                    Triangle(ring == 1 ? center : k - sides, b, k);
                    if (ring > 1) Triangle(k - sides, b - sides, b);
                }
            }
        }

        public Mesh BuildGoldArm(float length, bool includeHub)
        {
            float tip = length - GripInset;
            // Low ink edge under a polished rail. Keep both ends buried in their sockets.
            // Recess just the rail so the tap target and its gold pin stay visible.
            const float inset = 6.8f;
            Part(0, tip, 2.35f, 2.3f, 1.8f - inset, 5.2f - inset, 1.1f, Enamel);
            Part(5, tip - 12, 2.8f, 2.75f, 4.2f - inset, 8.65f - inset, 2.45f, Brass);
            if (includeHub) Button(0, PivotRadius);
            Disc(GripRadius * .95f, -5, 2, 1.5f, Cream, tip);
            Disc(GripRadius, -2, 8.6f, 3.5f, Enamel, tip);
            Disc(GripRadius * .76f, 7.9f, 9.35f, .68f, Brass, tip);
            Disc(GripRadius * .71f, 8.8f, 10.7f, 1.75f, Cream, tip);
            PaintDrop(tip, 10.55f);
            return Finish("Gold paint arm " + length);
        }

        public Mesh Build(float length, bool includeHub = true)
        {
            float end = SpongeEnd(length);
            if (includeHub) Button(0, PivotRadius);
            AxialCap(SpongeStart - 3.6f, SpongeStart + .3f, 4.5f, .8f, Brass, true);
            AxialCap(SpongeStart - 1, SpongeStart + .6f, 8.35f, .65f, Cream, false);
            VelvetSleeve(length);
            AxialCap(end - .4f, end + 2.15f, 8.4f, 1.05f, Cream, false);
            AxialCap(end + 1.8f, end + 3.35f, 2.35f, .65f, Brass, true);
            return Finish("Velvet roller " + length);
        }
    }
}
