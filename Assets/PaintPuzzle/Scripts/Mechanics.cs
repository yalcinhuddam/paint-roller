using UnityEngine;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    public sealed partial class Board
    {
        public const float RingRadius = 56, RingTravel = 29 * Deg2Rad;
        public const float TrackLeft = 90, TrackRight = 208, FlightTime = .64f;
        public static readonly Vector2 Button = new(106, 180), Key = new(55, 52), StopPin = new(204, 103);
        public Vector2 Gate => PrototypeIndex == 5 ? new(199, 154) : new(109, 243);
        public Vector2 GateAxis => PrototypeIndex == 5 ? Vector2.right : Vector2.up;
        public float RingAngle { get; private set; }
        public bool ButtonDown { get; private set; }
        public bool GateOpen { get; private set; }
        public float GateAt { get; private set; } = float.PositiveInfinity;
        public float KeyAt { get; private set; } = float.PositiveInfinity;
        public bool Flying => Locked && !float.IsPositiveInfinity(KeyAt);
        public bool Locked => PrototypeIndex == 6 && !Unlocked;
        public bool Unlocked { get; private set; }
        public bool Coupled(int id) => PrototypeIndex == 4 && id < 2;
        public int Ratchet(int id) => (PrototypeIndex == 7 ? 1 : Arms[id].TurnSign) * (Arms[id].ReverseNext ? -1 : 1);
        public const string DirectionHint = "Başlığa dokun. Saat yönünde döner.";
        public bool OnTrack => PrototypeIndex == 10 && !Arms[0].Done;
        public bool HasRing => PrototypeIndex == 8 && !Arms[0].Done;
        public int NextAvailable(int start)
        {
            for (int j = 1; j <= Arms.Length; j++)
            {
                int id = (start + j) % Arms.Length;
                if (CanMove(id)) return id;
            }
            return start;
        }

        public string Instruction => PrototypeIndex switch
        {
            4 => "Ortadaki kollardan birini çevir. Dişliler diğerini ters yönde döndürür.",
            5 when Arms[1].Done => "Bariyer geçildi. Kalan kolları döndür.",
            5 when ButtonDown => "Bariyer indi. Sol kolu burada bırakıp sağdakini döndür.",
            5 => "Sol kolun ucunu altın düğmede bırak. Sağdaki bariyer iner.",
            6 when Flying => "Anahtar kilide gidiyor…",
            6 => "Sol üstteki kolla altın anahtara dokun.",
            7 => "Her kol yalnızca kendi okunun gösterdiği yönde döner.",
            8 when !HasRing => "Kalan kolları tam tur döndür.",
            8 when Arms[0].Angle - RingAngle >= RingTravel - .01f => "Turkuaz tutamaktan halkayı saat yönünde çevir.",
            8 when RingAngle - Arms[0].Angle >= RingTravel - .01f => "Halkayı saat yönünün tersine çevir ya da kolu ileri götür.",
            8 => "Kolu açıklıktan ilerlet. Takılınca turkuaz tutamaktan halkayı çevir.",
            9 when GateOpen => "Mıknatıslar birleşti! Sürgü açıldı, artık tüm kollar serbest.",
            9 => "Kırmızı ve mavi uçları buluştur. Alttaki sürgü geri çekilsin.",
            10 when !OnTrack => "Kalan kolları tam tur döndür.",
            10 when Arms[0].Origin.x <= 120 => "Vida yerinde. Kola dokun.",
            10 => "Ortadaki vidayı rayda sola kaydır. Sonra kola dokun.",
            11 when !Chained && !SecondChain.Attached => "İki zincir de koptu. Kalan kolları döndür.",
            11 => "İki zinciri de gevşet. Ortadaki kol tam tur atınca ikisi de kopar.",
            _ => DirectionHint
        };

        bool NeedsGuidance => PrototypeIndex switch
        {
            5 => !Arms[1].Done,
            6 => Locked,
            8 => HasRing,
            9 => !GateOpen,
            10 => OnTrack && Arms[0].Origin.x > 120,
            11 => Chained && SecondChain.Attached,
            _ => false
        };

        bool Guide()
        {
            if (!NeedsGuidance) return false;
            if (HasRing && Hit >= 0 && !Arms[Hit].Done)
            {
                Selected = Meter = Hit;
                Message = "Önce ışıklı kola dokun. Halka için yer aç.";
                return true;
            }
            int id = PrototypeIndex switch
            {
                5 when ButtonDown => 1,
                9 when Abs(Arms[0].Angle) < .01f => 1,
                11 when !float.IsPositiveInfinity(TapStop(0)) => Abs(Arms[1].Angle) > .01f ? 1 : 2,
                _ => 0
            };
            Selected = Meter = id;
            Message = PrototypeIndex == 11 ? id == 1 ? "Sol üstteki kolu sağa, yatay konuma getir." :
                id == 2 ? "Sağ alttaki kolu sola, yatay konuma getir." : "İki zincir de hazır. Ortadaki kolu döndür." : Instruction;
            return true;
        }

        bool TouchesKey(Arm arm) =>
            (Nearest(Key, arm.Origin, arm.Tip(arm.Angle)) - Key).sqrMagnitude <= 12 * 12;

        public bool Tick(float now)
        {
            if (!Flying || now < KeyAt + FlightTime) return false;
            Unlocked = true;
            Selected = Meter = 1;
            Message = "Kilit açıldı! Sağ üstteki kol serbest.";
            return true;
        }

        // A raised gate is a capsule across the sweep. Its centre projects onto the
        // arm whenever the segments cross, including a crossing between both tips.
        bool AcrossGate(Arm arm, float angle, out Vector2 point)
        {
            Vector2 a = Gate - GateAxis * 19, b = Gate + GateAxis * 19;
            Vector2 o = arm.Origin, p = arm.Tip(angle);
            Vector2 normal = Vector2.Perpendicular(GateAxis);
            float v = Vector2.Dot(p - o, normal);
            float t = Abs(v) < .0001f ? 0 : Clamp01(Vector2.Dot(Gate - o, normal) / v);
            Vector2 mid = Vector2.Lerp(o, p, t);
            return Touch(mid, Nearest(mid, a, b), Rail, 5, out point)
                || Touch(a, Nearest(a, o, p), 5, Rail, out point)
                || Touch(b, Nearest(b, o, p), 5, Rail, out point)
                || Touch(p, Nearest(p, a, b), Rail, 5, out point);
        }

        int MechanismStop(int id, float angle, out Vector2 point)
        {
            Arm arm = Arms[id];
            point = arm.Origin;
            if (!arm.Moving && Ratchet(id) * (angle - arm.Angle) < 0) return -4;
            if (HasRing && id == 0 && Abs(angle - RingAngle) > RingTravel)
            {
                point += Direction(angle) * RingRadius;
                return -5;
            }
            if (PrototypeIndex == 9 && !GateOpen && id < 2)
            {
                float offset = id == 0 ? -angle : angle - PI;
                if (offset < 0 || offset > PI * .5f) return -6;
            }
            if (!GateOpen && (PrototypeIndex == 5 && id == 1 || PrototypeIndex == 9 && id == 2)
                && AcrossGate(arm, angle, out point)) return -7;
            if (OnTrack && id == 0 && Touch(StopPin, Nearest(StopPin, arm.Origin, arm.Tip(angle)), 10, Rail, out point)) return -8;
            return -3;
        }

        void AfterTurn(int id, float now)
        {
            if (PrototypeIndex == 5 && id == 0)
            {
                var left = Arms[0]; var right = Arms[1];
                ButtonDown = !right.Done && !left.Done && Vector2.Distance(left.Tip(left.Angle), Button) < 15;
                // Don't raise the gate through a parked scraper.
                bool open = ButtonDown || GateOpen && !right.Done && AcrossGate(right, right.Angle, out _);
                if (open != GateOpen) { GateOpen = open; GateAt = now; }
            }
            if (PrototypeIndex != 9 || GateOpen || id > 1) return;
            if (Abs(Arms[0].Angle) > .12f || Abs(Arms[1].Angle - PI) > .12f) return;
            for (int i = 0; i < 2; i++)
            {
                Arm arm = Arms[i];
                float old = arm.Angle;
                arm.Angle = i * PI;
                Record(arm, arm.Angle - old);
            }
            GateOpen = true; GateAt = now; Message = Instruction;
        }

        public void TurnRing(float delta)
        {
            if (!HasRing) return;
            float a = Arms[0].Angle;
            RingAngle = Clamp(RingAngle + delta, a - RingTravel, a + RingTravel);
            Hit = -3;
            Message = "Şimdi kolu halkanın açıklığı boyunca döndür.";
        }

        public void SlidePivot(float x)
        {
            if (!OnTrack) return;
            Arm arm = Arms[0];
            float start = arm.Origin.x, target = Clamp(x, TrackLeft, TrackRight);
            int steps = CeilToInt(Abs(target - start) * 2);
            Hit = -3;
            for (int j = 1; j <= steps; j++)
            {
                Vector2 previous = arm.Origin;
                arm.Origin = new Vector2(Lerp(start, target, (float)j / steps), previous.y);
                if (Blocked(0, arm.Angle, out _) == -3) continue;
                arm.Origin = previous;
                Message = "Kol takıldı. Ucundan biraz çevirip vidayı tekrar kaydır.";
                return;
            }
            Message = arm.Origin.x > 120 ? Instruction : "Vida yerinde. Kolu ucundan tutup döndür.";
        }
    }
}
