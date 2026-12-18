using UnityEngine;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    internal sealed class ChainMesh : HardwareMesh
    {
        const float Wire = 1.05f;
        const float Bend = Board.ChainRadius - Wire;
        const int ArcSteps = 10, Sides = 10;

        const int ShadowCount = 18;
        const float Tick = 1f / 90;
        public const float FallTime = .83f;
        readonly int segments, stride;
        readonly float pitch;
        readonly Vector2[] nodes, previous;
        readonly Vector3[] shape, normals, vertices, rotated;
        public Mesh Mesh { get; }
        public Vector2 Origin { get; private set; }
        float last, idle;
        bool initialized, released;
        Vector2 dirA, dirB;

        public ChainMesh(float length)
        {
            segments = RoundToInt(length / 11.5f);
            pitch = length / segments;
            nodes = new Vector2[segments + 1];
            previous = new Vector2[nodes.Length];
            // Bake each rigid link once. Only the vertex positions and normals change.
            for (int i = 0; i < segments; i++)
                Link(Vector3.zero, Vector3.right, pitch, i % 2 == 0 ? 34 : -56);
            stride = Count / segments;
            for (int i = 0; i < 2; i++) Link(Vector3.zero, Vector3.right, 10, 90);
            Mesh = Finish("Chain (" + segments + " links)", true);
            shape = Mesh.vertices;
            normals = Mesh.normals;
            vertices = new Vector3[Count];
            rotated = new Vector3[Count];
        }

        public void Reset(Board.Tether chain)
        {
            Origin = (chain.Start + chain.End) * .5f;
            Vector2 span = chain.End - chain.Start;
            Vector2 across = Vector2.Perpendicular(span.normalized);
            if (across.x * (160 - Origin.x) < 0) across = -across;
            float bow = .4f * Sqrt(Max(0, chain.Length * chain.Length - span.sqrMagnitude));
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                nodes[i] = previous[i] = chain.Start + span * t + across * (bow * Sin(PI * t));
            }
            idle = 0;
            initialized = released = false;
        }

        public bool Update(Board.Tether chain, float now)
        {
            float age = now - chain.ReleasedAt;
            if (!released)
            {
                Vector2 a = chain.Start, b = chain.End;
                bool moved = nodes[0] != a || nodes[segments] != b;
                Origin = (a + b) * .5f;
                if (moved) idle = 0;
                if (!moved && idle > 1.8f && age < 0) return false;
                if (!initialized) last = now - Tick;
                int steps = Clamp(FloorToInt((now - last) / Tick), 0, 6);
                if (steps == 0 && !moved && initialized && age < 0) return false;
                Vector2 start = nodes[0], end = nodes[segments];
                int frames = Max(steps, 1);
                for (int i = 1; i <= frames; i++)
                {
                    float f = i / (float)frames;
                    Solve(Vector2.Lerp(start, a, f), Vector2.Lerp(end, b, f), steps > 0);
                }
                last = Max(last + steps * Tick, now - Tick);
                idle += steps * Tick;
                dirA = Board.Direction(chain.A.Angle);
                dirB = Board.Direction(chain.B.Angle);
                initialized = true;
                released = age >= 0;
            }

            float fall = Max(0, age);
            for (int i = 0; i < segments; i++)
                Place(i, (nodes[i] + nodes[i + 1]) * .5f, nodes[i + 1] - nodes[i], fall);
            Place(segments, nodes[0], Vector2.Perpendicular(dirA), fall);
            Place(segments + 1, nodes[segments], Vector2.Perpendicular(dirB), fall);
            Mesh.SetVertices(vertices);
            Mesh.SetNormals(rotated);
            Mesh.RecalculateBounds();
            return true;
        }

        // Damped Verlet integration. The anchors are prescribed; only inner joints move.
        void Solve(Vector2 a, Vector2 b, bool tick)
        {
            if ((b - a).magnitude >= pitch * segments - .35f)
            {
                for (int i = 0; i <= segments; i++)
                    nodes[i] = previous[i] = Vector2.Lerp(a, b, i / (float)segments);
                return;
            }

            var da = a - nodes[0];
            var db = b - nodes[segments];
            for (int i = 1; i < segments; i++)
            {
                var p = nodes[i];
                var velocity = Vector2.ClampMagnitude(p - previous[i], 3) * .94f;
                var carry = Vector2.Lerp(da, db, i / (float)segments) * .45f;
                nodes[i] = p + carry;
                if (tick)
                {
                    previous[i] = p + carry * .6f;
                    nodes[i] += velocity + Vector2.up * (220 * Tick * Tick);
                }
                else previous[i] += carry;
            }
            nodes[0] = a;
            nodes[segments] = b;
            // Smooth out small zigzags as a taut chain regains slack.
            if (tick)
                for (int i = 1; i < segments; i++)
                    nodes[i] += (nodes[i - 1] + nodes[i + 1] - 2 * nodes[i]) * .035f;
            for (int pass = 0; pass < 20; pass++)
            {
                // Resist sharp folds when the two ends come close together.
                for (int i = 0; i < segments - 1; i++) Constrain(i, i + 2, pitch * 1.9f, true);
                for (int j = 0; j < segments; j++)
                {
                    int i = pass % 2 == 0 ? j : segments - j - 1;
                    Constrain(i, i + 1, pitch, false);
                }
            }
        }

        void Constrain(int i, int j, float length, bool minimum)
        {
            Vector2 delta = nodes[j] - nodes[i];
            float d = delta.magnitude;
            if (d < .0001f || (minimum && d >= length)) return;
            Vector2 correction = delta * ((d - length) / d);
            if (i != 0) nodes[i] += correction * (j == segments ? 1 : .5f);
            if (j != segments) nodes[j] -= correction * (i == 0 ? 1 : .5f);
        }

        void Place(int index, Vector2 center, Vector2 axis, float fall)
        {
            bool collar = index >= segments;
            float turn = -Atan2(axis.y, axis.x) * Rad2Deg;
            float lift = collar ? 3.7f : 9.6f;
            if (fall > 0)
            {
                float scatter = Sin(3.73f * index + 1);
                center += new Vector2(85 * scatter, 620 * fall - 38 + 44 * Cos(index * 2.1f)) * fall;
                turn += (scatter * 460 + 90) * fall;
                lift += Min(10, 130 * fall);
            }
            var rotation = Quaternion.AngleAxis(turn, Vector3.forward);
            var offset = new Vector3(center.x - Origin.x, Origin.y - center.y, -lift);
            int start = index * stride;
            for (int k = start; k < start + stride; k++)
            {
                var shift = offset;
                if (k < start + ShadowCount) shift = new Vector3(offset.x + 1.2f, offset.y - 1.7f, 0);
                vertices[k] = shift + rotation * shape[k];
                rotated[k] = rotation * normals[k];
            }
        }

        void Link(Vector3 center, Vector3 axis, float pitch, float twist)
        {
            var across = Vector3.Cross(Vector3.forward, axis);
            Shadow(center, axis, across, pitch);
            across = Quaternion.AngleAxis(twist, axis) * across;
            var up = Vector3.Cross(axis, across);
            // Leave room for the next link's wire to pass through the opening.
            float straight = pitch * .5f + Wire + .25f - Bend;
            const int sections = 2 * (ArcSteps + 1);
            int start = Count;
            for (int i = 0; i < sections; i++)
            {
                bool right = i <= ArcSteps;
                float angle = ((right ? -.5f : .5f) + (i % (ArcSteps + 1)) / (float)ArcSteps) * PI;
                var radial = axis * Cos(angle) + across * Sin(angle);
                var point = center + axis * (right ? straight : -straight) + radial * Bend;
                int a = start + i * Sides, b = start + (i + 1) % sections * Sides;
                for (int j = 0; j < Sides; j++)
                {
                    float phi = j * Board.Tau / Sides;
                    var normal = radial * Cos(phi) + up * Sin(phi);
                    Vertex(point + normal * Wire, normal, Color.white, Vector2.one);
                    int next = (j + 1) % Sides;
                    Triangle(a + j, b + j, a + next);
                    Triangle(a + next, b + j, b + next);
                }
            }
        }

        void Shadow(Vector3 center, Vector3 axis, Vector3 across, float pitch)
        {

            center.z = .2f;
            int start = Count;
            Vertex(center, Vector3.back, Color.clear, new Vector2(0, .46f));
            const int sides = ShadowCount - 2;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Board.Tau / sides;
                var p = center + axis * (Cos(a) * pitch) + across * (Sin(a) * (Board.ChainRadius + 2));
                Vertex(p, Vector3.back, Color.clear, Vector2.zero);
                Triangle(start, start + 1 + (i + 1) % sides, start + 1 + i);
            }
        }
    }
}
