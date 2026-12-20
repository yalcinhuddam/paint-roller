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

        readonly PainterStyle style;
        readonly float wakeRows, reboundPeriod, reboundDuration;

        public CapsuleBed(PainterStyle style)
        {
            this.style = style;
            // Shorten both phases together so released tips settle nearer the rail.
            wakeRows = style == PainterStyle.GoldArm ? 3.15f : 4.12f;
            reboundPeriod = style == PainterStyle.GoldArm ? .41f : .48f;
            reboundDuration = reboundPeriod * 1.25f;
        }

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
            // Signed blade id. A reverse pass must pick the tip up again.
            public int Grip, NextGrip;
            public float ReboundLeft;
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

        // Lookup the fixed capsule under a point in the roller's wake.
        public int IndexAt(Vector2 point)
        {
            Vector2 uv = ToGrid(point) / Pitch;
            int x = FloorToInt(uv.x), y = FloorToInt(uv.y);
            return x >= 0 && x < Columns && y >= 0 && y < Rows ? grid[y * Columns + x] : -1;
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
        void Press(Vector2 a, Vector2 b, float radius, float depth, float spread, float weight, float phase = 0,
                   float spiralPitch = 0, int blade = 0, float sweepSpeed = 0, int padFor = 0)
        {
            a = ToGrid(a);
            b = ToGrid(b);
            bool shaft = a != b;
            float shaftRows = style == PainterStyle.GoldArm ? 2f : 1.55f;
            float reach = radius + Pitch * (shaft ? shaftRows : 2.45f);
            // Shorten the wake without pulling the nearest tips away from the rail.
            float pullReach = blade == 0 ? 0 : Pitch * wakeRows;
            float bounds = Max(reach, pullReach);
            int left = Max(0, FloorToInt((Min(a.x,b.x) - bounds) / Pitch));
            int right = Min(Columns-1, FloorToInt((Max(a.x,b.x) + bounds) / Pitch));
            int top = Max(0, FloorToInt((Min(a.y,b.y) - bounds) / Pitch));
            int bottom = Min(Rows-1, FloorToInt((Max(a.y,b.y) + bounds) / Pitch));
            Vector2 axis = b - a;
            float inverse = axis.sqrMagnitude > .001f ? 1 / axis.sqrMagnitude : 0;
            Vector2 forward = blade == 0 ? Vector2.zero : Vector2.Perpendicular(axis.normalized) * Sign(blade);
            float spiralRate = spiralPitch > 0 ? axis.magnitude * Board.Tau / spiralPitch : 0;
            for (int y = top; y <= bottom; ++y)
            for (int x = left; x <= right; ++x)
            {
                int index = grid[y * Columns + x];
                if (index < 0) continue;
                Vector2 delta = new Vector2((x + .5f) * Pitch, (y + .5f) * Pitch) - a;
                float along = Clamp01(Vector2.Dot(delta, axis) * inverse);
                delta -= axis * along;
                float sq = delta.sqrMagnitude;
                if (sq >= bounds * bounds) continue;
                ref var cell = ref cells[index];
                // Let the trailing edge of the round pad carry the same tips as its rail.
                if (padFor != 0 && cell.NextGrip == padFor) continue;
                if (blade != 0 && along > 0 && along < 1 && cell.Target.z < 2 &&
                    FollowRoller(ref cell, blade, forward, -Vector2.Dot(delta, forward),
                                 along * sweepSpeed, pullReach, radius, depth, weight)) continue;
                if (sq >= reach * reach) continue;
                float distance = Sqrt(sq);
                float falloff = SmoothStep(1, 0, (distance - radius + 3) / (reach - radius + 3));
                // Displace material sideways at the rim, compress mostly under the disc.
                float edge = SmoothStep(1, 0, (distance - radius + 5) / 9);
                float crest = spiralRate > 0 ? Lerp(.80f,1.09f,WiperMesh.Profile(phase - along * spiralRate)) : 1;
                float pressure = depth * weight * falloff * falloff * Lerp(.12f, 1, edge) * crest;
                ref var target = ref cell.Target;
                if (target.z >= pressure || (cell.NextGrip != 0 && pressure < 2)) continue;
                cell.NextGrip = 0;
                float push = spread * crest * weight * falloff / Max(distance, shaft ? 2.5f : radius * .65f);
                // Allow a little outward movement on the last row while keeping its roots fixed.
                if (x == 0 || grid[y * Columns + x-1] < 0) delta.x -= .75f * Min(0,delta.x);
                if (x == Columns-1 || grid[y * Columns + x+1] < 0) delta.x -= .75f * Max(0,delta.x);
                if (y == 0 || grid[(y-1) * Columns + x] < 0) delta.y -= .75f * Min(0,delta.y);
                if (y == Rows-1 || grid[(y+1) * Columns + x] < 0) delta.y -= .75f * Max(0,delta.y);
                target = new Vector3(delta.x * push, delta.y * push, pressure);
            }
        }

        // Only the blade that crossed this root can hold its crown. Distance
        // controls release, so the outside of a fast roller peels away first.
        bool FollowRoller(ref Spring cell, int blade, Vector2 forward, float behind,
                          float speed, float reach, float radius, float depth, float weight)
        {
            if (behind < 0 || behind >= reach || (behind >= radius && cell.Grip != blade)) return false;
            float contact = SmoothStep(0, 1, speed / 120);
            if (contact <= .01f) return false;

            // Roll under the sponge, then climb its trailing side. Near the hub
            // the sleeve moves slowly and releases before lifting the full height.
            float travel = behind / reach;
            // Keep the crown at the same distance from the roller at release
            // even when extending the hold. Only the stem stretches farther.
            float roll = SmoothStep(0, 1, (travel - .12f) / .77f);
            float pull = (reach - Pitch * 1.68f) * roll * weight * contact;
            float lift = 3.4f;
            if (style == PainterStyle.GoldArm)
            {
                lift = 2.8f;
                // The tips duck behind the rail before catching its wet edge.
                // Fade this deflection out before the full stretch and rebound.
                float part = SmoothStep(0, 1, travel / .17f) * SmoothStep(1, 0, (travel - .17f) / .36f);
                pull -= Pitch * .66f * part * weight;
            }
            float sink = Lerp(depth, -lift * contact, SmoothStep(0, 1, (travel - .22f) / .63f));
            cell.Target = new Vector3(forward.x * pull, forward.y * pull, sink * weight);
            cell.NextGrip = blade;
            return true;
        }

        void Sample(float t, float now, float dt)
        {
            for (int i = 0; i < count; i++)
            {
                cells[i].Target = default;
                cells[i].NextGrip = 0;
            }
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
                float turn = arm.Angle - angles[i];
                float sweepSpeed = dt > 0 && !arm.Recoiling ? Abs(turn) * arm.Radius / dt : 0;
                int direction = turn > 0 ? 1 : -1;
                Press(center, center, WiperMesh.PivotRadius, 12, 4.6f, weight);
                for (int blade = 0; blade < arm.Blades; blade++)
                {
                    float angle = Lerp(angles[i], arm.Angle, t) + blade * arm.Pitch;
                    var axis = Board.Direction(angle);
                    var inner = center + axis * WiperMesh.SpongeStart;
                    var tip = center + axis * WiperMesh.SpongeEnd(arm.Radius);
                    int grip = sweepSpeed > 1 ? direction * (1 + i * Board.Arm.MaxBlades + blade) : 0;
                    if (style == PainterStyle.GoldArm)
                    {
                        var pad = center + axis * (arm.Radius - WiperMesh.GripInset);
                        // Let moving crowns overlap the recessed edge without changing the release.
                        Press(inner, tip, Board.Rail + 2, Lerp(12.5f, 11, speed), Lerp(6.4f, 11.5f, speed), weight,
                              blade: grip, sweepSpeed: sweepSpeed);
                        Press(pad, pad, WiperMesh.GripRadius, 14, Lerp(8, 14, speed), weight, padFor: grip);
                        continue;
                    }
                    // A broad, low pressure wave precedes the moving sponge.
                    if (speed > .05f)
                    {
                        var offset = Vector2.Perpendicular(axis) * Sign(arm.Angle - angles[i])
                            * (WiperMesh.ContactRadius + Pitch * .35f);
                        Press(inner + offset, tip + offset, Pitch * .52f, 3.5f, 2, weight * speed);
                    }
                    float spin = WiperMesh.Spin(arm.Radius, Lerp(angles[i], arm.Angle, t));
                    Press(inner, tip, WiperMesh.ContactRadius, 11.2f, Lerp(5.6f, 9.1f, speed), weight,
                          PI * .5f - spin, WiperMesh.SpongePitch(arm.Radius), grip, sweepSpeed);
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
                    settleUntil = now + reboundDuration + .32f;
            }
            if (now > settleUntil) return false;

            // Sample the swept path between frames. A fast tip can cross two
            // rows in one frame. Integrate an underdamped spring analytically.
            dt = Min(dt, .05f);
            int steps = Max(1, CeilToInt(dt * 120));
            float h = dt / steps;
            var press = new Response(h, 46, 58);
            var follow = new Response(h, 75, 64);
            var release = new Response(h, 13.5f, 30.5f);
            // Keep the damping per cycle independent of the return speed.
            float decayPerCycle = style == PainterStyle.GoldArm ? 2.3f : 1.92f;
            var rebound = new Response(h, decayPerCycle / reboundPeriod, Board.Tau / reboundPeriod);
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
                    cell.Grip = cell.NextGrip;
                    if (cell.Grip != 0)
                    {
                        cell.ReboundLeft = reboundDuration;
                        follow.Apply(ref cell);
                    }
                    else if (cell.Target.z > .05f && cell.Target.z >= cell.Offset.z)
                    {
                        cell.ReboundLeft = 0;
                        press.Apply(ref cell);
                    }
                    else if (cell.ReboundLeft > 0)
                    {
                        cell.ReboundLeft -= h;
                        rebound.Apply(ref cell);
                    }
                    else release.Apply(ref cell);
                }
            }
            RememberPose();
            return true;
        }
    }
}
