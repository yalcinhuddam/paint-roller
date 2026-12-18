using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    // Rasterize the swept area at 2.5 pixels per board unit.
    public sealed class PaintMask : IDisposable
    {
        public const int Size = Board.Width * 5 / 2, Height = Board.Height * 5 / 2;
        public readonly Texture2D Texture;
        readonly byte[] data = new byte[Size * Height];
        readonly List<int>[] lines = new List<int>[Height];
        Vector2 first, last;
        int top, bottom;
        public PaintMask()
        {
            Texture = new Texture2D(Size, Height, TextureFormat.R8, false, true)
            {
                name = "Painted area",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            for (int i = 0; i < Height; i++) lines[i] = new List<int>(8);
        }

        public void Dispose()
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(Texture);
            else UnityEngine.Object.DestroyImmediate(Texture);
        }

        public bool IsCleared(Vector2 p)
        {
            int x = FloorToInt(p.x * Size / Board.Width), y = FloorToInt(p.y * Size / Board.Width);
            return x < 0 || y < 0 || x >= Size || y >= Height || data[y * Size + x] != 0;
        }

        // One uncovered texel is enough to keep the arm. Remember it while other
        // cutters are active so most frames need only a single byte lookup.
        readonly Dictionary<Board.Arm, int> remaining = new();

        public bool Covers(Board.Arm arm)
        {
            if (remaining.TryGetValue(arm, out int index) && data[index] == 0) return false;
            const float scale = (float)Size / Board.Width;
            Vector2 center = arm.Origin * scale;
            // The outermost unit is the feathered blade edge. Ignore raster slivers
            // there, but retain even a small island anywhere inside the cutting disc.
            float radius = (arm.CutRadius - 1f) * scale;
            int first = Max(0, CeilToInt(center.y - radius - .5f));
            int last = Min(Height - 1, FloorToInt(center.y + radius - .5f));
            for (int y = first; y <= last; y++)
            {
                float dy = y + .5f - center.y;
                float half = Sqrt(Max(0, radius * radius - dy * dy));
                int left = Max(0, CeilToInt(center.x - half - .5f));
                int right = Min(Size - 1, FloorToInt(center.x + half - .5f));
                if (left > right) continue;
                int gap = Array.IndexOf(data, (byte)0, y * Size + left, right - left + 1);
                if (gap < 0) continue;
                remaining[arm] = gap;
                return false;
            }
            remaining.Remove(arm);
            return true;
        }

        void Start(Vector2 p)
        {
            first = last = p * 2.5f; top = Height; bottom = -1;
        }
        void Edge(Vector2 p)
        {
            Vector2 a = last, b = last = p * 2.5f;
            int dir = a.y < b.y ? 1 : 0;
            if (dir == 0) (a, b) = (b, a);
            int begin = Max(0, CeilToInt(a.y - .5f)), end = Min(Height, CeilToInt(b.y - .5f));
            for (int y = begin; y < end; y++)
            {
                int x = Clamp(RoundToInt(a.x + (y + .5f - a.y) * (b.x - a.x) / (b.y - a.y)), 0, Size);
                lines[y].Add(2 * x + dir);
            }
            top = Min(top, begin); bottom = Max(bottom, end - 1);
        }
        void Close()
        {
            Edge(first / 2.5f);
            for (int y = top; y <= bottom; y++)
            {
                var row = lines[y]; row.Sort();
                int winding = 0, start = 0;
                foreach (int cross in row)
                {
                    int x = cross >> 1;
                    if (winding == 0) start = x;
                    winding += (cross & 1) == 1 ? 1 : -1;
                    if (winding == 0 && x > start) Array.Fill(data, (byte)255, y * Size + start, x - start);
                }
                row.Clear();
            }
        }
        void Disc(Vector2 center, float radius)
        {
            int segments = Max(24, CeilToInt(Board.Tau * radius / 4));
            Start(center + Vector2.right * radius);
            for (int i = 1; i < segments; i++)
                Edge(center + Board.Direction(i * Board.Tau / segments) * radius);
            Close();
        }

        void Cutter(Board.Arm arm, float angle)
        {
            Vector2 axis = Board.Direction(angle);
            Vector2 head = arm.Origin + axis * (arm.Radius - WiperMesh.GripInset);
            Vector2 side = Vector2.Perpendicular(axis) * Board.Rail;
            Start(arm.Origin - side);
            Edge(head - side); Edge(head + side); Edge(arm.Origin + side);
            Close();
            Disc(head, WiperMesh.GripRadius);
        }

        void Sector(Board.Arm arm, float low, float high)
        {
            float radius = arm.CutRadius;
            if (arm.Done)
            {
                Disc(arm.Origin, radius);
                return;
            }
            // A continuous sweep plus the exact cutter footprints at both extremes.
            // Sampling only the two poses would miss stems during fast drags.
            int steps = Max(1, CeilToInt((high - low) * radius / 4));
            Start(arm.Origin);
            for (int i = 0; i <= steps; i++)
                Edge(arm.Origin + Board.Direction(Lerp(low, high, (float)i / steps)) * radius);
            Close();
            Cutter(arm, low);
            Cutter(arm, high);
            Disc(arm.Origin, Board.Hub);
        }
        // Rail strokes stay where they were scraped, even if the screw moves
        // several times between rendered frames.
        Board owner;
        public void TrackStroke(Board board, Board.Arm arm, float from, float to)
        {
            if (board == owner && board.PrototypeIndex == 10 && arm == board.Arms[0])
                Sector(arm, Min(from, to), Max(from, to));
        }

        bool uploadPending;

        public void Refresh(Board board)
        {
            Rasterize(board);
            Upload();
        }

        // Several cutters may query the CPU mask in one frame. Upload only the
        // final result after all completions have been resolved.
        internal void Rasterize(Board board)
        {
            if (owner != board || board.PrototypeIndex != 10) Array.Clear(data, 0, data.Length);
            if (owner != board || board.OnTrack) remaining.Clear();
            owner = board;
            for (int i = 0; i < board.Arms.Length; i++)
            {
                var arm = board.Arms[i];
                if (arm.Extent > 0 && (board.PrototypeIndex != 10 || i != 0))
                {
                    // A completed group is one disc. Before that, every blade cuts its own sector.
                    int sectors = arm.Done ? 1 : arm.Blades;
                    for (int j = 0; j < sectors; j++)
                    {
                        float offset = j * arm.Pitch;
                        Sector(arm, arm.Low + offset, arm.High + offset);
                    }
                }
            }
            uploadPending = true;
        }

        internal void Upload()
        {
            if (!uploadPending) return;
            Texture.SetPixelData(data, 0);
            Texture.Apply(false, false);
            uploadPending = false;
        }
    }
}
