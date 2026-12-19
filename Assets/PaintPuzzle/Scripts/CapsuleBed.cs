using UnityEngine;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    // Rest positions are fixed. Only the tops of the capsules lean and compress.
    // Model the contact separately from the paint mask so a return stroke still
    // parts a painted surface, and the field springs back after an arm disappears.
    internal sealed class CapsuleBed
    {
        // Turn the lattice independently of the puzzles so a long board can
        // fill the screen while neighbouring crowns overlap diagonally.
        const float NormalPitch = 11.6f;
        public float Pitch { get; private set; }
        public int Columns { get; private set; }
        public int Rows { get; private set; }
        Vector2 across, down, gridCenter;
        Vector2 boardCenter;

        Vector2 ToBoard(Vector2 v) => across * v.x + down * v.y;
        public Vector2 Position(int col, int row) =>
            boardCenter + ToBoard(new Vector2(col + .5f, row + .5f) * Pitch - gridCenter);
        Vector2 ToGrid(Vector2 point)
        {
            var d = point - boardCenter;
            return gridCenter + new Vector2(Vector2.Dot(d, across), Vector2.Dot(d, down));
        }
        struct Spring
        {
            public Vector3 Target, Offset, Velocity;
            public int Left, Above;
        }
        Spring[] cells = System.Array.Empty<Spring>();
        int[] grid = System.Array.Empty<int>();
        float[] angles = System.Array.Empty<float>();
        Vector2[] origins = System.Array.Empty<Vector2>();
        Board board;
        int count;
        float settleUntil;

        public void Reset(Board value)
        {
            board = value;
            // A diamond grid gives the two halves of the face the same sampling.
            Pitch = board.IsBunny ? 10.2f : NormalPitch;
            across = Board.Direction((board.IsBunny ? 45 : 31) * Deg2Rad);
            down = Vector2.Perpendicular(across);
            Columns = CeilToInt((Board.Width * across.x + Board.Height * across.y) / Pitch);
            Rows = CeilToInt((Board.Height * across.x + Board.Width * across.y) / Pitch);
            gridCenter = new Vector2(Columns, Rows) * (.5f * Pitch);
            if (cells.Length < Columns * Rows)
            {
                cells = new Spring[Columns * Rows];
                grid = new int[cells.Length];
            }
            boardCenter = new Vector2(Board.Width, value.PlayHeight) * .5f;
            count = 0;
            System.Array.Fill(grid, -1);
            System.Array.Clear(cells, 0, cells.Length);
            if (angles.Length < board.Arms.Length)
            {
                angles = new float[board.Arms.Length];
                origins = new Vector2[angles.Length];
            }
            RememberPose();
        }

        // PaintField builds rows from top left. Keep each shared edge once.
        public void Add(int x, int y)
        {
            int index = y * Columns + x;
            cells[count].Left = x > 0 ? grid[index - 1] : -1;
            cells[count].Above = y > 0 ? grid[index - Columns] : -1;
            grid[index] = count++;
        }

        public Vector3 Offset(int index)
        {
            var offset = cells[index].Offset;
            var lateral = ToBoard(offset);
            return new Vector3(lateral.x, lateral.y, offset.z);
        }

        void RememberPose()
        {
            for (int i = 0; i < board.Arms.Length; i++)
            {
                angles[i] = board.Arms[i].Angle;
                origins[i] = board.Arms[i].Origin;
            }
        }

        // Accumulate the strongest contact, rather than adding overlapping hub,
        // shaft and head pressures at a joint. X/Y follow the lattice; Z is depth.
        void Press(Vector2 a, Vector2 b, float radius, float depth, float spread, float weight)
        {
            a = ToGrid(a);
            b = ToGrid(b);
            bool shaft = a != b;
            float reach = radius + Pitch * (shaft ? 1.55f : 2.45f);
            int left = Max(0, FloorToInt((Min(a.x,b.x) - reach) / Pitch));
            int right = Min(Columns-1, FloorToInt((Max(a.x,b.x) + reach) / Pitch));
            int top = Max(0, FloorToInt((Min(a.y,b.y) - reach) / Pitch));
            int bottom = Min(Rows-1, FloorToInt((Max(a.y,b.y) + reach) / Pitch));
            Vector2 axis = b - a;
            float inverse = axis.sqrMagnitude > .001f ? 1 / axis.sqrMagnitude : 0;
            for (int y = top; y <= bottom; ++y)
            for (int x = left; x <= right; ++x)
            {
                int index = grid[y * Columns + x];
                if (index < 0) continue;
                Vector2 delta = new Vector2((x + .5f) * Pitch, (y + .5f) * Pitch) - a;
                delta -= axis * Clamp01(Vector2.Dot(delta, axis) * inverse);
                float sq = delta.sqrMagnitude;
                if (sq >= reach * reach) continue;
                float distance = Sqrt(sq);
                float falloff = SmoothStep(1, 0, (distance - radius + 3) / (reach - radius + 3));
                // Displace material sideways at the rim, compress mostly under the disc.
                float edge = SmoothStep(1, 0, (distance - radius + 5) / 9);
                float pressure = depth * weight * falloff * falloff * Lerp(.12f, 1, edge);
                ref var target = ref cells[index].Target;
                if (target.z >= pressure) continue;
                float push = spread * weight * falloff / Max(distance, shaft ? 2.5f : radius * .65f);
                // Allow a little outward movement on the last row while keeping its roots fixed.
                if (x == 0 || grid[y * Columns + x-1] < 0) delta.x -= .75f * Min(0,delta.x);
                if (x == Columns-1 || grid[y * Columns + x+1] < 0) delta.x -= .75f * Max(0,delta.x);
                if (y == 0 || grid[(y-1) * Columns + x] < 0) delta.y -= .75f * Min(0,delta.y);
                if (y == Rows-1 || grid[(y+1) * Columns + x] < 0) delta.y -= .75f * Max(0,delta.y);
                target = new Vector3(delta.x * push, delta.y * push, pressure);
            }
        }

        void Sample(float t, float now, float dt)
        {
            for (int i = 0; i < count; i++) cells[i].Target = default;
            for (int i = 0; i < board.Arms.Length; i++)
            {
                var arm = board.Arms[i];
                float weight = arm.Done ? SmoothStep(1, 0, (now - arm.Removed) / .23f) : 1;
                if (weight <= 0) continue;
                var center = Vector2.Lerp(origins[i], arm.Origin, t);
                // Moving heads displace a wider strip than stationary ones.
                float travel = Abs(arm.Angle - angles[i]) * (arm.Radius - WiperMesh.GripInset)
                             + Vector2.Distance(arm.Origin, origins[i]);
                // Preserve the spread on short arms as the turn speed changes.
                const float fullSpreadSpeed = 240 * Board.TurnSpeedScale;
                float speed = dt > 0 ? SmoothStep(0, 1, travel / (fullSpreadSpeed * dt)) : 0;
                Press(center, center, WiperMesh.PivotRadius, 12, 4.6f, weight);
                for (int blade = 0; blade < arm.Blades; blade++)
                {
                    float angle = Lerp(angles[i], arm.Angle, t) + blade * arm.Pitch;
                    var tip = center + Board.Direction(angle) * (arm.Radius - WiperMesh.GripInset);
                    // Preload the next row just ahead of the moving rim.
                    if (speed > .05f)
                    {
                        var ahead = Vector2.Perpendicular(Board.Direction(angle)) * Sign(arm.Angle - angles[i]);
                        var lead = tip + ahead * (WiperMesh.GripRadius + Pitch * .45f);
                        Press(lead, lead, Pitch, 3.8f, 2, weight * speed);
                    }
                    Press(center, tip, 4.25f, 10.8f, Lerp(6.7f, 12.5f, speed), weight);
                    Press(tip, tip, WiperMesh.GripRadius, 14, Lerp(8, 18.5f, speed), weight);
                }
            }
        }

        public void Initialize(float now)
        {
            Sample(1, now, 0);
            for (int i = 0; i < count; i++) cells[i].Offset = cells[i].Target;
            settleUntil = now + .6f;
        }

        // Neighbouring stems share some lateral motion. Apply equal and opposite
        // offsets before integration so the ripple travels equally in both directions.
        static void Couple(ref Spring a, ref Spring b)
        {
            float x = (b.Offset.x - a.Offset.x) * .1f;
            float y = (b.Offset.y - a.Offset.y) * .1f;
            a.Target.x += x;
            a.Target.y += y;
            b.Target.x -= x;
            b.Target.y -= y;
        }

        // Exact damped spring coefficients for one substep. Contact pushes the
        // capsules apart quickly; the slower release leaves a short closing wave.
        readonly struct Response
        {
            readonly float position, velocity, toPosition, toVelocity;
            public Response(float h, float decay, float frequency)
            {
                float e = Exp(-decay * h);
                float c = e * Cos(frequency * h);
                toPosition = e * Sin(frequency * h) / frequency;
                toVelocity = -(frequency * frequency + decay * decay) * toPosition;
                position = c + decay * toPosition;
                velocity = c - decay * toPosition;
            }

            public void Apply(ref Spring cell)
            {
                Vector3 d = cell.Offset - cell.Target;
                cell.Offset = cell.Target + d * position + cell.Velocity * toPosition;
                cell.Velocity = cell.Velocity * velocity + d * toVelocity;
            }
        }

        public bool Step(float dt, float now)
        {
            for (int i = 0; i < board.Arms.Length; i++)
            {
                var arm = board.Arms[i];
                if (arm.Angle != angles[i] || arm.Origin != origins[i] ||
                    (arm.Done && now - arm.Removed < .32f))
                    settleUntil = now + .58f;
            }
            if (now > settleUntil) return false;

            // Sample the swept path between frames. A fast tip can cross two
            // rows in one frame. Integrate an underdamped spring analytically.
            dt = Min(dt, .05f);
            int steps = Max(1, CeilToInt(dt * 120));
            float h = dt / steps;
            var press = new Response(h, 46, 58);
            var release = new Response(h, 16, 24);
            for (int n = 1; n <= steps; n++)
            {
                Sample((float)n / steps, now - (steps-n)*h, dt);
                for (int i = 0; i < count; i++)
                {
                    ref var cell = ref cells[i];
                    if (cell.Left >= 0) Couple(ref cell, ref cells[cell.Left]);
                    if (cell.Above >= 0) Couple(ref cell, ref cells[cell.Above]);
                }
                for (int i = 0; i < count; i++)
                {
                    ref var cell = ref cells[i];
                    if (cell.Target.z > .05f && cell.Target.z >= cell.Offset.z) press.Apply(ref cell);
                    else release.Apply(ref cell);
                }
            }
            RememberPose();
            return true;
        }
    }
}
