using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using UnityEngine;
using RotateCarve;

public static class BoardChecks
{
    static void Check(bool ok, string label) { if (!ok) throw new Exception(label); }
    const float IntroSpeed = 2.466f, StandardSpeed = 2.91125f;

    static void CheckTurnSpeed()
    {
        // Measure travel after the same acceleration ramp on both sides of the trial boundary.
        void CheckTravel(int level, float speed, bool prototype = false)
        {
            var board = new Board(level, prototype);
            float start = board.Arms[0].Angle;
            Check(board.Tap(0), "start speed check");
            for (int i = 1; i <= 12; i++) board.AdvanceTurn(1f / 60, i / 60f);
            float expected = speed * (.2f - .11f / 2);
            Check(Mathf.Abs(board.Arms[0].Angle - start - expected) < .0001f,
                $"cutter speed on level {level + 1}, prototype {prototype}");
        }
        CheckTravel(0, IntroSpeed);
        CheckTravel(1, IntroSpeed);
        CheckTravel(2, IntroSpeed);
        CheckTravel(3, StandardSpeed);
        CheckTravel(0, StandardSpeed, prototype: true);
    }

    static void CheckTap()
    {
        foreach (int fps in new[] { 20, 60, 120 })
        foreach (bool barrier in new[] { false, true })
        {
            var b = barrier ? new Board(5, prototype: true) : new Board(2);
            var arm = b.Arms[1];
            float start = arm.Angle, other = b.Arms[0].Angle;
            int hits = 0;
            b.Impact += (id, obstacle, delta) => hits++;
            Check(b.Tap(1), "start cutter");
            int frame = 0;
            while (b.InMotion && !arm.Recoiling && frame < 2 * fps)
                b.AdvanceTurn(1f / fps, ++frame / (float)fps);
            Check(arm.Recoiling && b.Hit == (barrier ? -7 : 0) && !b.Tap(1), "tap contact");
            float stop = arm.Angle, progress = b.Progress, peak = 0;
            while (b.InMotion && frame < 3 * fps)
            {
                b.AdvanceTurn(1f / fps, ++frame / (float)fps);
                peak = Mathf.Max(peak, (stop - arm.Angle) * arm.Radius);
                Check(arm.Angle >= start && arm.Angle <= stop && b.Progress == progress, "recoil within cut arc");
            }
            Check(!b.InMotion && hits == 1 && arm.Angle < stop && b.Arms[0].Angle == other, "single impact and rebound");
            Check(Mathf.Abs(stop - arm.Angle - 17f / arm.Radius) < .001f, "tip rebound distance");
            Check(peak > 24, "visible initial kick");
            Check(arm.ReverseNext && b.Tap(1), "reverse after settling");
            float pivot = arm.Angle;
            for (int i = 0; i < FullTurnFrames(fps) + Mathf.CeilToInt(.34f * fps) && b.InMotion; i++)
                b.AdvanceTurn(1f / fps, ++frame / (float)fps);
            Check(!b.InMotion && !arm.ReverseNext && arm.Angle < pivot && hits == 2,
                "second collision restores clockwise direction");
        }
    }

    // A full introductory turn includes half the 110 ms acceleration ramp.
    static int FullTurnFrames(int fps) => Mathf.CeilToInt((Board.Tau / IntroSpeed + .055f) * fps);

    static void CheckLastCutter()
    {
        using var mask = new PaintMask();
        foreach (int fps in new[] { 20, 30, 60, 120 })
        {
            var b = new Board(0);
            int frame = 0, finishes = 0;
            void Tick() => b.AdvanceTurn(1f / fps, ++frame / (float)fps);
            Check(b.Tap(0), "first tutorial cutter");
            while (frame < FullTurnFrames(fps)) Tick();
            Check(b.Cleared == 1 && !b.InMotion && b.Arms[1].Extent == 0,
                "level one waits for the second tap");
            Check(b.Tap(1), "start last tutorial cutter manually");
            while (b.InMotion && frame < 2 * FullTurnFrames(fps)) Tick();
            Check(b.Won, "level one completes after two taps");

            b = new Board(1);
            frame = 0;
            b.IsAreaCleared = a => { mask.Refresh(b); return mask.Covers(a); };
            b.Finished += _ => finishes++;
            Check(b.Tap(0) && b.Tap(1), "start two cutters on level two");
            while (b.Cleared < 2 && frame < FullTurnFrames(fps)) Tick();
            var last = b.Arms[2];
            Check(finishes == 2 && last.Moving && !b.Tap(2), "last cutter starts without input");
            while (b.InMotion && frame < 2 * FullTurnFrames(fps)) Tick();
            mask.Refresh(b);
            Check(b.Won && last.Done && !b.InMotion && finishes == 3 && mask.Covers(last),
                "last cutter paints its area and disappears once");

            b = new Board(1);
            frame = 0;
            b.Tap(0); b.Tap(1);
            while (frame < fps / 2) Tick();
            b.Tap(2);
            while (frame < fps) Tick();
            float angle = b.Arms[2].Angle;
            Tick();
            float stride = b.Arms[2].Angle - angle;
            while (b.Cleared < 2 && frame < FullTurnFrames(fps)) Tick();
            angle = b.Arms[2].Angle;
            Tick();
            Check(b.Cleared == 2 && stride > 0 && Mathf.Abs(b.Arms[2].Angle - angle - stride) < .0001f,
                "moving last cutter keeps its speed");
        }
    }

    static void CheckSimultaneousTaps()
    {
        foreach (int fps in new[] { 20, 30, 60, 120 })
        {
            var b = new Board(1);
            var a = b.Arms[0];
            var other = b.Arms[1];
            Check(b.Tap(0) && b.Tap(1) && b.Tap(2), "three simultaneous cutters");
            int frame = 0;
            void Tick() => b.AdvanceTurn(1f / fps, ++frame / (float)fps);
            for (int i = 0; i < fps * 3 / 5; i++) Tick();
            Check(a.Angle > a.Low && a.Angle - a.Low < 2.5f && other.Angle > other.Low && b.Arms[2].Angle > b.Arms[2].Low,
                "independent clockwise motion");
            Check(!b.Tap(0) && !a.ReverseNext && !other.ReverseNext, "ignore in-flight retaps");
            while (b.InMotion && frame < 4 * fps) Tick();
            Check(b.Won && !b.InMotion, "simultaneous clear");

            b = new Board(0);
            a = b.Arms[0] = new Board.Arm(100, 200, 90, -50);
            other = b.Arms[1] = new Board.Arm(220, 200, 90, 130);
            int hits = 0;
            b.Impact += (id, obstacle, delta) => hits++;
            b.Tap(0); b.Tap(1);
            for (int i = 0; i < fps && b.InMotion; i++) Tick();
            Check(hits == 1 && !b.InMotion && a.Angle < a.High && other.Angle < other.High,
                "moving cutters both rebound on one impact");
            Check(a.High < 0 && other.High < Mathf.PI, "no crossing at impact");

            Check(a.ReverseNext && other.ReverseNext, "both directions flip");
            b = new Board(2);
            a = b.Arms[1];
            void FinishTap(int id)
            {
                Check(b.Tap(id), "tap after stop");
                for (int i = 0; i < FullTurnFrames(fps) && b.Arms[id].Moving; i++) Tick();
                Check(!b.Arms[id].Moving, "tap settles");
            }
            FinishTap(1);
            Check(a.ReverseNext && !b.Arms[0].ReverseNext, "only moving cutter flips");
            FinishTap(0); FinishTap(3); FinishTap(2);
            float pivot = a.Angle, lastUnpainted = a.High - a.Pitch, previouslyCut = a.Extent, fresh = 0;
            b.Carved += (arm, from, to) => fresh += Mathf.Abs(to - from);
            Check(a.Moving && a.ReverseNext, "last cutter resumes in reverse after impact");
            for (int i = 0; i < FullTurnFrames(fps) && b.InMotion; i++) Tick();
            Check(b.Won && pivot - a.Angle < Board.Tau && Mathf.Abs(a.Angle - lastUnpainted) < .0001f,
                "return stops at last uncut sector");
            Check(Mathf.Abs(fresh + previouslyCut - Board.Tau) < .0001f, "no duplicate paint on return");
        }
    }

    static void CheckCombos()
    {
        var b = new Board(1);
        int calls = 0;
        b.Finished += arm => Check(arm.Done && b.ComboCount == ++calls, "completion order");
        b.Move(0, Board.Tau, 1);
        b.Move(0, Board.Tau, 1.1f);
        Check(calls == 1 && b.ComboCount == 1, "no duplicate completion");
        b.Move(1, Board.Tau, 2f);
        Check(b.ComboCount == 2, "exactly one second still scores");
        b.Move(2, Board.Tau, 3f);
        Check(calls == 3 && b.Won, "rolling combo through level end");

        b = new Board(1);
        b.Arms[0] = new Board.Arm(139, 202, 132, 35, 3);
        b.Move(0, Board.Tau, 1);
        Check(b.ComboCount == 1, "one score per multi-blade group");
        b.Move(1, Board.Tau, 2.001f);
        Check(b.ComboCount == 1, "combo expired");
        b.Move(2, Board.Tau, 2.9f);
        Check(b.ComboCount == 2, "new combo after timeout");

        b = new Board(2);
        Check(b.ComboCount == 0, "fresh combo state");
        b.Tap(1);
        for (int i = 0; i < 120 && b.InMotion; i++) b.AdvanceTurn(1f / 60, i / 60f);
        Check(b.Hit == 0 && b.ComboCount == 0, "collision does not score");

        foreach (int fps in new[] { 20, 30, 60, 120 })
        {
            b = new Board(1);
            for (int i = 0; i < 3; i++) b.Tap(i);
            for (int i = 0; i < FullTurnFrames(fps) && b.InMotion; i++) b.AdvanceTurn(1f / fps, i / (float)fps);
            Check(b.Won && b.ComboCount == 3, "same-frame triple");

            // Level 20. Clear two arms, then park the third against its neighbour.
            b = new Board(19);
            int frame = 0;
            void Tick() => b.AdvanceTurn(1f / fps, ++frame / (float)fps);
            foreach (int id in new[] { 5, 6, 2 })
            {
                Check(b.Tap(id), "combo setup");
                for (int i = 0; i < FullTurnFrames(fps) && b.InMotion; i++) Tick();
            }
            int[] order = { 0, 1, 3, 7, 8 };
            int gap = fps / 10;
            for (int i = 0; i < 3 * fps; i++)
            {
                if (i % gap == 0 && i / gap < order.Length)
                    Check(b.Tap(order[i / gap]), "staggered combo tap");
                Tick();
            }
            Check(b.Cleared == 7 && b.ComboCount == 5 && !b.InMotion, "level 20 quintuple");
        }
    }

    static void CheckTether(int level, int upper, int lower)
    {
        var b = new Board(level, prototype: true);
        var chain = b.Chain;
        float Distance() => Vector2.Distance(chain.Start, chain.End);
        Check(Distance() < chain.Length, "initial slack");
        Vector2 start = chain.Start, end = chain.End;
        b.Move(lower, -Board.Tau, 0);
        Check(b.Hit == -1 && b.Owner == lower && b.Chained, "fast drag reaches chain limit");
        Check(chain.Start == start && chain.End != end && b.Contact == chain.End, "moving end");
        Check(Mathf.Abs(Distance() - chain.Length) < .001f, "taut length");
        b.Move(lower, .12f, .1f);
        Check(b.Hit == -3 && Distance() < chain.Length, "backing away restores slack");
        b.Move(upper, .04f, .2f);
        Check(chain.Start != start && Distance() <= chain.Length, "moving short attachment");
        start = chain.Start; end = chain.End;
        b.Hint();
        Check(chain.Start == start && chain.End == end && b.Chained, "hint preserves attachments");
    }

    static void CheckIce()
    {
        var b = new Board(3, prototype: true);
        int id = b.IceIndex;
        var ice = b.Arms[id];
        float start = ice.Angle;
        int sweeps = 0;
        b.Carved += (arm, from, to) => sweeps++;
        Check(b.Frozen && !b.CanMove(id) && b.Pick(ice.Tip(start)) == -1, "ice selection");
        b.Move(id, Board.Tau, 0);
        b.Hint();
        Check(ice.Angle == start && b.Progress == 0 && sweeps == 0 && b.Selected != id, "ice lock");
        b.Move(2, -Board.Tau, .1f);
        Check(b.Hit == id && b.Frozen, "frozen scraper blocks movement");
        b.Move(0, Board.Tau * .9f, .2f);
        Check(b.Frozen && b.Cleared == 0, "partial sweep keeps ice");
        b.Move(0, Board.Tau, .3f);
        Check(!b.Frozen && b.IceBrokenAt == .3f && b.CanMove(id) && b.Pick(ice.Tip(start)) == id, "ice release");
        b.Move(id, .1f, .4f);
        Check(ice.Angle > start && b.IceBrokenAt == .3f && new Board(3, prototype: true).Frozen, "thaw and reset");
    }

    static void CheckMechanisms()
    {
        const float deg = Mathf.Deg2Rad;
        Board b = null;
        void Start(int level)
        {
            b = new Board(level, prototype: true);
            b.Hint();
            Check(b.Progress == 0 && !b.Won, "hint changed level " + (level + 1));
            for (int i = 0; i < b.Arms.Length; i++)
            {
                var arm = b.Arms[i];
                Check(b.Pick(arm.Tip(arm.Angle), true) == i, $"initial grip {level + 1}/{i}");
            }
        }
        void Finish(params int[] order)
        {
            foreach (int n in order)
            {
                int id = Math.Abs(n) - 1;
                b.Move(id, Math.Sign(n) * Board.Tau, 3);
                Check(b.Arms[id].Done, $"level {b.Level + 1} arm {id} blocked by {b.Hit}");
            }
            Check(b.Won && Mathf.Approximately(b.Progress, 1), "incomplete " + (b.Level + 1));
        }

        Start(4);
        b.Move(1, .7f, 0);
        Check(Mathf.Abs(b.Arms[0].Angle + b.Arms[1].Angle) < 1e-6f &&
            Mathf.Approximately(b.Arms[0].Extent, .7f), "gears reverse");
        b.Move(0, .7f, 0);
        b.Move(0, Board.Tau, .1f);
        Check(b.Hit >= 2 && Mathf.Approximately(b.Arms[0].Angle, -b.Arms[1].Angle), "both gears stop");
        b.Move(0, 135 * deg - b.Arms[0].Angle, .2f);
        Finish(3, 4, 1);

        Start(5);
        b.Move(1, Board.Tau, 0);
        Check(b.Hit == -7 && !b.GateOpen, "raised barrier");
        b.Move(0, -48 * deg, .2f);
        Check(b.ButtonDown && b.GateOpen, "press");
        b.Move(1, 90 * deg - b.Arms[1].Angle, .3f);
        b.Move(0, 48 * deg, .4f);
        Check(!b.ButtonDown && b.GateOpen, "no crushing");
        b.Move(1, 60 * deg, .5f);
        Check(!b.GateOpen, "barrier returns");
        b.Move(0, -48 * deg, .6f);
        Finish(2, 1, 3, 4);

        // Releasing the button above a parked arm allows it to leave,
        // but a single large move must not carry it through a second time.
        Start(5);
        b.Move(0, -48 * deg, 0);
        b.Move(1, 135 * deg, .1f);
        b.Move(0, 48 * deg, .2f);
        b.Move(1, -Board.Tau, .3f);
        Check(!b.GateOpen && b.Hit == -7 && !b.Arms[1].Done, "rapid return to raised barrier");

        Start(6);
        b.Move(1, Board.Tau, 0);
        Check(!b.CanMove(1) && b.Progress == 0, "locked");
        b.Move(0, 160 * deg, .1f);
        Check(b.Flying && !b.Tick(.4f) && b.Tick(.8f) && !b.Tick(1), "key timing");
        Finish(2, 3, 1, 4);

        Start(7);
        b.Move(0, -2, 0); b.Move(1, -2, 0);
        Check(b.Progress == 0 && b.Hit == -4, "wrong way");
        Finish(1, 2, 3);

        Start(8);
        b.Move(0, Board.Tau, 0);
        Check(b.Hit == -5 && Mathf.Abs(b.Arms[0].Extent - Board.RingTravel) < .001f, "ring stop");
        b.Move(1, Board.Tau, 0); b.Move(2, Board.Tau, 0);
        for (int i = 0; i < 8; i++) { b.TurnRing(Board.Tau); b.Move(0, Board.Tau, 1); }
        Finish();

        Start(9);
        b.Move(2, Board.Tau, 0);
        Check(b.Hit == -7, "bolt");
        b.Move(0, Board.Tau, .1f);
        Check(!b.GateOpen && !b.Arms[0].Done, "one magnet insufficient");
        b.Move(1, -Board.Tau, .2f);
        Check(b.GateOpen && Mathf.Approximately(b.Arms[1].Angle, Mathf.PI), "magnetic snap");
        Finish(3, 4, 1, 2);

        Start(10);
        using (var paint = new PaintMask())
        {
            paint.Refresh(b);
            b.RailStroke += (arm, from, to) => paint.TrackStroke(b, arm, from, to);
            b.Move(0, -Board.Tau, 0);
            Check(b.Hit == -8, "stop pin");
            b.Move(0, -b.Arms[0].Angle, .1f);
            b.SlidePivot(-100);
            Check(b.Arms[0].Origin.x == Board.TrackLeft, "rail end");
            paint.Refresh(b);
            Check(paint.IsCleared(new Vector2(215, 142)) && !paint.IsCleared(new Vector2(135, 142)), "stroke follows paint");
            Finish(2, 3, 1);
        }

        Start(11);
        Check(Vector2.Distance(b.SecondChain.Start, b.SecondChain.End) < b.SecondChain.Length, "initial second tether");
        b.Move(1, -Board.Tau, 0);
        Check(b.Hit == -1 && b.Taut == b.Chain, "first tether");
        b.Move(1, -b.Arms[1].Angle, .1f);
        b.Move(2, -Board.Tau, .2f);
        Check(b.Hit == -1 && b.Taut == b.SecondChain && b.Chained, "second tether");
        b.Move(2, Mathf.PI - b.Arms[2].Angle, .3f);
        Finish(1, 2, 3);
        Check(!b.Chained && !b.SecondChain.Attached, "both released");
    }

    static void CheckMultiBladeTurns()
    {
        foreach (var (level, id, count) in new[] {
            (5, 4, 2), (8, 4, 3), (10, 2, 4), (11, 2, 2), (13, 2, 3),
            (15, 4, 4), (21, 3, 2), (22, 4, 2) })
        {
            var stage = new Board(level - 1);
            var group = stage.Arms[id];
            Check(group.Blades == count, $"blade count {level}");
            if (stage.IceIndex == id)
            {
                for (int k = 0; k < count; k++)
                    Check(stage.Pick(group.Tip(group.BladeAngle(k))) == -1, "frozen blade");
                stage.Move(id, Board.Tau, 0);
                Check(group.Extent == 0, "frozen group moved");
            }
            // Isolate one shared screw and tap each tip, across the angle wrap.
            for (int k = 0; k < count; k++)
            {
                var b = new Board(0);
                var arm = b.Arms[0] = new Board.Arm(160, 190, 110, 175, count);
                float start = arm.BladeAngle(k);
                var grip = arm.Tip(start);
                Check(b.Pick(grip) == 0, "multi-blade grip");
                Check(b.Tap(b.Pick(grip)), "start from any tip");
                b.AdvanceTurn(.14f, .14f);
                Check(arm.Angle > arm.Low && b.Progress > 0 && !arm.Done, "shared clockwise sweep");
                for (int j = 1; j <= 100 && arm.Moving; j++) b.AdvanceTurn(1f / 60, .14f + j / 60f);
                Check(arm.Done && b.Cleared == 1 && Mathf.Approximately(arm.Extent * Mathf.Rad2Deg, 360 / count), "one pitch of untouched tiles per blade");
                Check(!arm.Moving && Mathf.Abs(arm.BladeAngle(k) - start - arm.Pitch) < .0001f,
                    "multi-blade rotation ends when the disc is cut");
            }
        }

        // Only the opposite blade can hit the lower-left scraper in this setup.
        var pair = new Board(0);
        pair.Arms[0] = new Board.Arm(160, 230, 105, 0, 2);
        pair.Arms[1] = new Board.Arm(60, 310, 54, -90);
        pair.Move(0, -Mathf.PI, 0);
        Check(pair.Hit == 1 && pair.Contact.x < 160 && !pair.Arms[0].Done, "moving secondary blade");
        pair.Move(0, -pair.Arms[0].Angle, 0);
        pair.Arms[1] = new Board.Arm(60, 280, 65, 0);
        pair.Move(1, -Board.Tau, 0);
        Check(pair.Hit == 0 && pair.Contact.x < 160 && !pair.Arms[1].Done, "stationary secondary blade");
    }

    static void CheckPainting()
    {
        using var mask = new PaintMask();
        foreach (int direction in new[]{ -1, 1 })
        {
            var b = new Board(0);
            var arm = b.Arms[0] = new Board.Arm(160, 190, 110, 0);
            mask.Refresh(b);
            const float rotorRadius = 19;
            var head = arm.Origin + Vector2.right * (arm.CutRadius - rotorRadius);
            var side = new Vector2(0, -direction); // Board Y increases downwards.
            Check(!mask.IsCleared(head), "new level restores unpainted tiles");
            b.Move(0, direction * Mathf.PI, 0);
            mask.Refresh(b);
            Check(mask.IsCleared(head + side * (rotorRadius - 1)) &&
                !mask.IsCleared(head + side * (rotorRadius + 1)), "round rotor footprint");
            Check(mask.IsCleared(arm.Origin - side * 108) && !mask.IsCleared(arm.Origin - side * 117), "fast sweep radius");
            int extraCuts = 0;
            b.Carved += (_, _, _) => extraCuts++;
            b.Move(0, -direction * Mathf.PI * .75f, 1);
            mask.Refresh(b);
            Check(extraCuts == 0 && mask.IsCleared(arm.Origin - side * 108), "no regrowth or extra cut on reversal");
        }
    }

    static void CheckPaintBoundary()
    {
        // A colour boundary must never stop or extend the physical sweep.
        using var mask = new PaintMask();
        var first = new Board(0);
        first.Move(0, Board.Tau, 1);
        mask.Refresh(first);
        var cutter = first.Arms[0];
        Check(cutter.Done && mask.Covers(cutter) && !mask.IsCleared(first.Arms[1].Origin),
            "full circle cleared independently of colour");
        for (int angle = 0; angle < 360; angle++)
        {
            Vector2 axis = Board.Direction(angle * Mathf.Deg2Rad);
            Check(mask.IsCleared(cutter.Origin + axis * (cutter.CutRadius - 1)) &&
                !mask.IsCleared(cutter.Origin + axis * (cutter.CutRadius + 1)), "physical sweep radius");
        }
    }

    static void CheckUntouchedCutter()
    {
        using var mask = new PaintMask();
        // Two pre-cut arcs overlap across a third cutter. Neither covers it alone.
        var b = new Board(1);
        var idle = b.Arms[0] = new Board.Arm(160, 200, 34, 90);
        b.Arms[1] = new Board.Arm(100, 200, 74, 180);
        b.Arms[2] = new Board.Arm(220, 200, 74, 0);
        float start = idle.Angle;
        int finishes = 0;
        b.Finished += arm => { if (arm == idle) finishes++; };
        b.IsAreaCleared = arm => { mask.Refresh(b); return mask.Covers(arm); };

        for (int i = 1; i <= 2; i++)
        {
            var neighbour = b.Arms[i];
            neighbour.Low = neighbour.Angle - Board.Tau + .01f;
            Check(b.Tap(i), "start neighbouring cutter");
            b.AdvanceTurn(.05f, i * .1f);
            Check(neighbour.Done, "neighbour completed");
            if (i == 1) Check(!idle.Done && finishes == 0, "partial coverage keeps untouched cutter");
        }
        Check(idle.Done && idle.Angle == start && !idle.Moving && !b.Tap(0),
            "neighbours clear untouched cutter without a tap");
        Check(b.Won && b.Cleared == 3 && finishes == 1 && b.ComboCount == 3,
            "automatic completion scores once and can end the level");
    }

    static void CheckPaintCompletion()
    {
        using var mask = new PaintMask();
        foreach (int fps in new[] { 20, 60, 120 })
        foreach (bool neighbourLast in new[] { false, true })
        {
            // In level 14 the eighth cutter can reach the same tiny patch as the eleventh.
            var b = new Board(13);
            var arm = b.Arms[7];
            float now = 0;
            int finishes = 0;
            bool dirty = true;
            b.Carved += (_, _, _) => dirty = true;
            b.Finished += a =>
            {
                dirty = true;
                if (a == arm) finishes++;
            };
            b.IsAreaCleared = a =>
            {
                if (dirty) { mask.Refresh(b); dirty = false; }
                return mask.Covers(a);
            };
            void Turn(int id)
            {
                Check(b.Tap(id), "tap for shared area");
                for (int frame = 0; b.InMotion && frame < 3 * fps; frame++)
                    b.AdvanceTurn(1f / fps, now += 1f / fps);
                Check(!b.InMotion, "settled after shared sweep");
            }

            Turn(7);
            Check(!arm.Done && arm.ReverseNext && finishes == 0, "uncut area stays playable");
            Turn(neighbourLast ? 7 : 10);
            Check(!arm.Done && finishes == 0, "unpainted area prevents removal");
            if (neighbourLast) Check(arm.Progress > .95f, "nearly cut is not enough");
            float resting = arm.Angle, lastImpact = arm.ImpactAt;
            Turn(neighbourLast ? 10 : 7);
            Check(arm.Done && !b.Tap(7) && finishes == 1 && b.Cleared == 1 && b.ComboCount == 1,
                "clear area completes exactly once");
            if (neighbourLast) Check(arm.Angle == resting, "neighbour clears a stationary cutter");
            else Check(arm.ImpactAt == lastImpact && !arm.Moving && Mathf.Abs(arm.Angle - resting) < Board.Tau,
                "remove on final cut before a second collision");
        }

        // The last tiny strip can also be covered by the same rotor on the return pass.
        var last = new Board(28);
        last.IsAreaCleared = a => { mask.Refresh(last); return mask.Covers(a); };
        int impacts = 0;
        last.Impact += (_, _, _) => impacts++;
        float time = 0;
        for (int i = 0; i < 2; i++)
        {
            Check(last.Tap(3), "return stroke");
            for (int frame = 0; last.InMotion && frame < 150; frame++)
                last.AdvanceTurn(1f / 60, time += 1f / 60);
        }
        Check(last.Arms[3].Done && last.Cleared == 1 && impacts == 1 && last.Chained, "clear before impact and keep unrelated chain");
    }

    static void CheckMultiBladePaint()
    {
        using var paint = new PaintMask();
        for (int blades = 2; blades <= 4; blades++)
        {
            var b = new Board(0);
            var arm = b.Arms[0] = new Board.Arm(160, 190, 110, 0, blades);
            b.Move(0, arm.Pitch / 2, 0);
            paint.Refresh(b);
            for (int k = 0; k < blades; k++)
            {
                Vector2 Sample(float phase) => arm.Origin + Board.Direction((k + phase) * arm.Pitch) * 90;
                Check(paint.IsCleared(Sample(.25f)) && !paint.IsCleared(Sample(.75f)), "paint sectors");
            }
            b.Move(0, arm.Pitch / 2, 0);
            paint.Refresh(b);
            for (int d = 0; d < 360; d++)
                Check(paint.IsCleared(arm.Origin + Board.Direction(d * Mathf.Deg2Rad) * 90), "gap after full sweep");
        }
    }

    static void CheckCampaignConstraints(int number, Board board)
    {
        int iceGoal = number switch
        {
            8 => 1,
            10 or 13 or 22 => 2,
            9 or 12 or 20 => 3,
            15 or 23 => 4,
            _ => 0
        };
        Check(board.IceRemaining == iceGoal && board.Frozen == (iceGoal > 0), $"initial ice {number}");
        // Two irreversible turns can pinch a third arm. Keep their sweep areas
        // separate and avoid sharing a neighbour in the introductory arrow levels.
        if (number >= 16 && number <= 25 && number != 21)
        {
            int[] arrows = { 2, 1, 2, 2, 2, 0, 1, 1, 2, 3 };
            Check(Array.FindAll(board.Arms, a => a.TurnSign != 0).Length == arrows[number - 16], $"arrows {number}");
            foreach (var a in board.Arms)
            {
                int nearby = 0;
                foreach (var other in board.Arms)
                    if (other.TurnSign != 0 && Vector2.Distance(a.Origin, other.Origin) <
                        a.Radius + other.Radius + Board.Rail * 2) nearby++;
                Check(nearby <= 1, $"opposing stops {number}");
            }
        }
        if (number < 26 || number > 30) return;
        var copy = new Board(number - 1);
        var link = copy.Chain;
        int far = Array.IndexOf(copy.Arms, link.B);
        float angle = link.B.Angle;
        // Pull the distant anchor away. Reversing should immediately restore slack.
        float sign = number == 28 || number == 30 ? 1 : -1;
        copy.Move(far, sign * Board.Tau, 0);
        Check(copy.Hit == -1 && copy.Taut == link && copy.Chained, $"tension {number}");
        copy.Move(far, angle - link.B.Angle, 1);
        Check(Vector2.Distance(link.Start, link.End) < link.Length && copy.Chained, $"slack {number}");
        Check(board.Chain.Attached && board.Progress == 0, $"fresh chain {number}");
    }

    public static void CheckCampaign()
    {
        CheckMultiBladeTurns();
        Board b = null;
        int[] counts = { 2, 3, 4, 7, 7, 9, 7, 9, 12, 6, 6, 9, 7, 14, 9,
                              2, 5, 8, 4, 9, 4, 7, 9, 8, 11, 2, 5, 8, 5, 10, 6 };
        int[] openers = { 2, 3, 2, 3, 2, 3, 0, 1, 3, 2, 3, 3, 3, 4, 2,
                          2, 3, 2, 1, 2, 3, 2, 2, 2, 4, 1, 2, 3, 1, 1, 5 };
        Check(Campaign.Count == counts.Length, "campaign length");
        void StartLevel(int number)
        {
            b = new Board(number - 1);
            Check(b.Level == number - 1 && !b.IsPrototype && b.Progress == 0, $"fresh campaign {number}");
            Check(b.Arms.Length == counts[number - 1], $"arm count {number}");
            int guide = Campaign.GuideArm(b.Level);
            Check(b.CanMove(b.Selected), $"initial selection {number}");
            if (guide >= 0) Check(b.Selected == guide, $"guided arm {number}");
            Check(b.Chained == (number >= 26 && number <= 30), $"chain {number}");
            if (b.Chained)
                Check(Vector2.Distance(b.Chain.Start, b.Chain.End) < b.Chain.Length, $"initial slack {number}");
            CheckCampaignConstraints(number, b);
            int free = 0;
            for (int i = 0; i < b.Arms.Length; i++)
            {
                var a = b.Arms[i];
                for (int j = 0; j < i; j++)
                {
                    var other = b.Arms[j];
                    if (number <= 2)
                        Check(Vector2.Distance(a.Origin, other.Origin) > a.Radius + other.Radius + 2 * Board.Rail,
                            "intro turning circles must stay separate");
                    for (int k = 0; k < a.Blades; k++)
                        for (int l = 0; l < other.Blades; l++)
                            Check(Vector2.Distance(a.Tip(a.BladeAngle(k)), other.Tip(other.BladeAngle(l))) > 36,
                                $"grip spacing {number}/{i}/{j}");
                }
                for (int k = 0; k < a.Blades; k++)
                    Check(b.Pick(a.Tip(a.BladeAngle(k)), true) == i, $"grip {number}/{i}/{k}");
                for (int deg = 0; deg < 360; deg += 5)
                {
                    Vector2 tip = a.Tip(deg * Mathf.Deg2Rad);
                    Check(Mathf.Abs(Vector2.Distance(tip, a.Origin) - a.Radius) < .0001f,
                        $"length changed at {deg} degrees, level {number}, arm {i}");
                    Check(tip.x >= Board.Rail && tip.y >= Board.Rail && tip.x + Board.Rail <= Board.Width &&
                        tip.y + Board.Rail <= Board.Height, $"edge {number}/{i}");
                }
                if (number == 3) Check(a.Radius >= 88, "long arms for first contact");
                if (b.CanMove(i))
                {
                    Check(b.Ratchet(i) >= 0, $"clockwise arrow {number}/{i}");
                    var copy = new Board(number - 1);
                    copy.Move(i, Board.Tau, 0);
                    Check(copy.Arms[i].Extent > .001f, $"overlap {number}/{i}");
                    if (number <= 2 || i == guide) Check(copy.Arms[i].Done, $"tutorial free turn {number}/{i}");
                    if (copy.Arms[i].Done) free++;
                }
            }
            Check(free == openers[number - 1], $"opening choices {number} got {free}");
            b.Hint();
            Check(b.Progress == 0 && b.CanMove(b.Selected), $"hint {number}");
        }
        void Solve(int number, params int[] taps)
        {
            StartLevel(number);
            float now = 0;
            foreach (int tap in taps)
            {
                int id = tap - 1;
                var arm = b.Arms[id];
                bool frozen = b.Frozen;
                if (frozen) Check(!b.Tap(b.IceIndex), $"ice locked {number}");
                bool linked = b.Chained && (arm == b.Chain.A || arm == b.Chain.B);
                bool chained = b.Chained;
                bool reverse = arm.ReverseNext;
                float end = reverse ? arm.High - arm.Pitch : arm.Low + arm.Pitch;
                if (number > 1 && b.Cleared == b.Arms.Length - 1)
                    Check(arm.Moving && b.Selected == id, $"automatic last cutter {number}/{tap}");
                else
                    Check(b.Tap(id), $"start {number}/{tap}");
                for (int frame = 0; arm.Moving && frame < FullTurnFrames(60) + Mathf.CeilToInt(.34f * 60); frame++)
                {
                    bool returning = arm.Recoiling;
                    float angle = arm.Angle, progress = b.Progress;
                    now += 1f / 60;
                    b.AdvanceTurn(1f / 60, now);
                    Check(returning ? b.Progress == progress : (reverse ? arm.Angle <= angle : arm.Angle >= angle) && b.Progress >= progress,
                        $"tap direction {number}/{tap}");
                }
                Check(!arm.Moving && (arm.Done || b.Hit != -3), $"settled {number}/{tap}");
                if (arm.Done)
                    Check(!arm.Moving && Mathf.Abs(arm.Angle - end) < .0001f, $"last uncut sector {number}/{tap}");
                else Check(arm.ReverseNext != reverse, $"reverse next tap {number}/{tap}");
                Check(b.Chained == (chained && !(linked && arm.Done)), $"chain release {number}/{tap}");
                if (frozen && !b.Frozen) Check(b.Selected == b.IceIndex && b.CanMove(b.IceIndex), $"ice unlocked {number}");
            }
            Check(b.Won && !b.Chained && Mathf.Approximately(b.Progress, 1), $"win {number}");
        }

        // One-based turn order, including the automatic last cutter.
        Solve(1, 1, 2);
        Solve(2, 1, 2, 3);
        Solve(3, 1, 4, 3, 2);
        Solve(3, 2, 1, 4, 3, 2); // Recover after the first collision.
        Solve(4, 1, 6, 7, 5, 4, 3, 2, 3);
        Solve(5, 3, 7, 5, 4, 6, 2, 1, 2);
        Solve(6, 5, 3, 1, 2, 4, 6, 7, 9, 8);
        Solve(7, 7, 6, 7, 4, 5, 3, 1, 3, 2, 4);
        Solve(8, 8, 1, 2, 6, 4, 5, 3, 4, 9, 7, 9);
        Solve(9, 2, 4, 5, 7, 10, 12, 11, 9, 11, 8, 6, 8, 3, 1, 3);
        Solve(10, 2, 6, 4, 3, 1, 5);
        Solve(11, 1, 3, 2, 6, 5, 4);
        Solve(12, 1, 2, 3, 5, 4, 7, 8, 6, 8, 9);
        Solve(13, 2, 4, 1, 6, 7, 5, 3, 5);
        Solve(14, 2, 3, 6, 9, 7, 12, 13, 14, 11, 8, 5, 4, 1, 10, 11);
        Solve(15, 1, 2, 6, 8, 9, 5, 3, 4, 6, 7);
        Solve(16, 1, 2);
        Solve(17, 2, 4, 5, 3, 1);
        Solve(18, 3, 4, 2, 1, 7, 5, 6, 8, 6);
        Solve(19, 1, 2, 3, 4, 3);
        Solve(20, 6, 7, 8, 5, 3, 4, 2, 1, 9);
        Solve(21, 1, 2, 3, 4);
        Solve(22, 1, 2, 4, 6, 5, 3, 5, 7);
        Solve(23, 4, 2, 7, 9, 5, 6, 8, 3, 1, 3);
        Solve(24, 1, 2, 3, 4, 8, 6, 8, 5, 7, 5);
        Solve(25, 1, 2, 4, 3, 5, 6, 8, 7, 9, 11, 10, 11);
        Solve(26, 1, 2);
        Solve(27, 4, 5, 1, 2, 1, 3, 2);
        Solve(28, 1, 2, 6, 5, 3, 4, 7, 8);
        Solve(29, 1, 4, 5, 2, 3, 2, 3, 4);
        Solve(30, 5, 6, 4, 2, 1, 3, 10, 8, 7, 9, 10);
        Solve(31, 1, 2, 3, 4, 5, 6);

        for (int i = 0; i < Campaign.Count; i++)
        {
            var hinted = new Board(i);
            float now = 0;
            for (int j = 0; !hinted.Won && j < 3 * hinted.Arms.Length; j++)
            {
                hinted.Hint();
                Check(hinted.Tap(hinted.Selected), $"hint tap {i + 1}");
                // The last arm may start automatically after the hinted arm finishes.
                for (int frame = 0; hinted.InMotion && frame < 2 * FullTurnFrames(30); frame++)
                    hinted.AdvanceTurn(1f / 30, now += 1f / 30);
            }
            Check(hinted.Won, $"tap hints {i + 1}");
        }
    }

    const string PuzzleScene = "Assets/PaintPuzzle/PaintPuzzle.unity";

    static void CheckCamera()
    {
        var scene = EditorSceneManager.OpenPreviewScene(PuzzleScene);
        try
        {
            var roots = scene.GetRootGameObjects();
            var camera = roots.SelectMany(root => root.GetComponentsInChildren<Camera>()).Single();
            var game = roots.SelectMany(root => root.GetComponentsInChildren<RotateCarveGame>()).Single();
            Check(game.capsule && game.capsuleMaterial && game.water && game.tapHand && game.paintSound &&
                  game.wiperShader && game.iceShader, "Missing puzzle asset");
            Check(new SerializedObject(game).FindProperty("fieldCamera").objectReferenceValue == camera,
                  "Puzzle camera reference");
            var tilt = new SerializedObject(game).FindProperty("cameraTilt").floatValue;
            Check(camera.orthographic && tilt >= 50 && tilt <= 90,
                  "Puzzle camera needs a raised orthographic view");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    [MenuItem("Tools/Paint Puzzle/Open puzzle")]
    public static void OpenPuzzle()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(PuzzleScene);
    }

    [MenuItem("Tools/Paint Puzzle/Check puzzles")]
    public static void Run()
    {
        CheckCamera();
        CheckTurnSpeed();
        CheckLastCutter();
        CheckCampaign();
        CheckMultiBladePaint();
        CheckPainting();
        CheckPaintBoundary();
        CheckPaintCompletion();
        CheckUntouchedCutter();
        CheckTap();
        CheckSimultaneousTaps();
        CheckCombos();
        CheckMechanisms();
        var b = new Board(0, prototype: true);
        int hits = 0;
        b.Impact += (a, c, d) => hits++;
        b.Move(0, -5, 0); Check(b.Hit == 1 && !b.Arms[0].Done, "wiper collision");
        for (int j = 0; j < 10; j++) b.Move(0, -.1f, .1f);
        Check(hits == 1, "held contact");
        b.Move(0, .2f, .3f); b.Move(0, -.4f, .5f); Check(hits == 2, "second contact");
        b = new Board(0, prototype: true); b.Move(1, 1, 0); b.Move(1, -.8f, 0);
        Check(Mathf.Abs(b.Arms[1].Extent - 1) < .0001f, "backtracking");
        CheckTether(1, 0, 1);
        CheckTether(2, 2, 5);
        CheckIce();
        int[][] routes = { new[] { -2, 1, -4, 3 }, new[] { 3, -1, 4, -2 }, new[] { -1, 3, 2, 6, -5, 4 }, new[] { 1, 2, 5, 4, 3 } };
        for (int k = 0; k < routes.Length; k++)
        {
            b = new Board(k, prototype: true);
            Check(b.Chained == (k == 1 || k == 2), "chain");
            foreach (var a in b.Arms) Check(b.Pick(a.Tip(a.Angle), includeFrozen: true) == Array.IndexOf(b.Arms, a), "selection");
            b.Hint(); Check(b.Progress == 0, "hint mutation");
            if (k == 2) b.Move(1, 120 * Mathf.Deg2Rad, 0);
            foreach (int step in routes[k])
            {
                // Move the far attachment into the window where the short arm can turn.
                if (k == 1 && step == -1) b.Move(1, -25 * Mathf.Deg2Rad, .5f);
                if (k == 2 && step == 3) b.Move(5, -20 * Mathf.Deg2Rad, .5f);
                if (k == 3 && step == 5) b.Move(2, -100 * Mathf.Deg2Rad, 2);
                int index = Math.Abs(step) - 1;
                for (int j = 0; j < 73; j++) b.Move(index, Math.Sign(step) * Mathf.Deg2Rad * 5, 1);
                Check(b.Chained == ((k == 1 || k == 2) && b.Cleared == 1), "only a linked arm releases the chain");
                Check(b.Arms[index].Done, "route " + k + " step " + step + " hit " + b.Hit);
            }
            Check(b.Won && Mathf.Approximately(b.Progress, 1), "win " + k);
        }
        Debug.Log("PAINT_PUZZLE: Board checks passed");
    }
}
