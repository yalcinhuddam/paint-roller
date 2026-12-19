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

        static readonly Color32 Cream = new(255, 247, 216, 255);
        static readonly Color32 Brass = new(249, 181, 51, 254);

        void Button(float x, float radius)
        {
            Disc(radius * .94f, -12, -6, 1.5f, Cream, x);
            Disc(radius, -9, -.7f, 2.4f, Enamel, x);
            Disc(radius * .71f, -1.2f, 1.9f, 2.25f, Cream, x);
            Disc(radius * .247f, 1.85f, 2.7f, .6f, Brass, x);
            Disc(radius * .204f, 2.5f, 4.6f, 1.85f, Brass, x);
        }

        public Mesh Build(float length, bool includeHub = true)
        {
            float tip = length - GripInset;
            Part(0, tip, 2.45f, 2.4f, -5.5f, -.35f, 2.3f, Brass);
            Button(tip, GripRadius);
            if (includeHub) Button(0, PivotRadius);
            return Finish("Paint roller " + length);
        }
    }
}
