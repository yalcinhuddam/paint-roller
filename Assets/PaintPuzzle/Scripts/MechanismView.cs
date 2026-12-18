using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    internal sealed class MechanismView
    {
        readonly Transform root;
        readonly Material finish;
        readonly Dictionary<Fixture, Mesh> meshes = new();
        readonly List<WiperView.Part> pool = new();
        int used;
        bool changed;
        float press, gate;
        public MechanismView(Transform root, Material finish)
        {
            this.root = root;
            this.finish = finish;
        }
        public void Bind(Board board)
        {
            foreach (var part in pool) part.Hide();
            press = board.ButtonDown ? 1 : 0;
            gate = board.GateOpen ? 1 : 0;
        }
        void Draw(Fixture shape, Vector2 at, float rotation = 0, float lift = 0, float size = 1, float width = 1)
        {
            if (size < .001f) return;
            if (!meshes.TryGetValue(shape, out var mesh))
            {
                mesh = new MechanismMesh().Build(shape);
                meshes.Add(shape, mesh);
            }
            if (used == pool.Count) pool.Add(new WiperView.Part(root, "Mechanism " + used));
            var part = pool[used++];
            part.Bind(mesh, at, lift);
            changed |= part.Show(Quaternion.AngleAxis(-rotation * Rad2Deg, Vector3.forward),
                new Vector3(width,1,1) * size, finish);
        }
        static float Scale(Board.Arm a, float now) => a.Done ? 1 - SmoothStep(0,1,(now-a.Removed)/.31f) : 1;
        void Burst(Vector2 p, float t)
        {
            if (t < 0 || t > .48f) return;
            float u = t/.48f;
            for (int j = 0; j < 7; j++)
            {
                Vector2 v = Board.Direction(j * Board.Tau/7);
                Draw(Fixture.Star, p + v * (7 + (1 - (1-u)*(1-u)) * (19 + j%3*6)), j + u, 17, Sin(u*PI)*.82f);
            }
        }
        void Key(Board b, float now)
        {
            float age = now-b.KeyAt;
            if (age > 1.16f) return;
            var lockAt = b.Arms[1].Origin;
            float release = SmoothStep(0,1,(age-Board.FlightTime)/.36f);
            float rise = SmoothStep(0,1,(age-.54f)/.15f);
            Vector2 at = lockAt + new Vector2(13,39)*release;
            Draw(Fixture.Shackle,at + new Vector2(-3,-6)*rise,-.22f*rise,8,1-release);
            Draw(Fixture.Lock,at,release*.7f,8,1-release);
            float progress = SmoothStep(0,1,age/.5f);
            float insert = SmoothStep(0,1,(age-.5f)/.14f);
            var pos = Vector2.Lerp(Board.Key, lockAt - Vector2.right*14,progress);
            pos.y -= Sin(progress*PI)*36;
            pos.x += insert*14;
            Draw(Fixture.Key,pos,-.64f*(1-progress) + insert*PI*.5f, 10 + 8*progress, (1-insert*.9f)*(1-rise));
            if (age < 0)
            {
                float pulse = Clamp01(Sin(now*3));
                Draw(Fixture.Star,pos+new Vector2(-17,-8),now,14,pulse);
            }
            else if (progress < 1)
                for (int j=1; j<=3; j++)
                {
                    float t = Max(0,progress-.045f*j);
                    Draw(Fixture.Star,Vector2.Lerp(Board.Key,lockAt-Vector2.right*14,t)-Vector2.up*(Sin(t*PI)*36),t*3,13,.74f-.16f*j);
                }
            Burst(lockAt,age-Board.FlightTime);
        }

        void Gate(Board b, float now)
        {
            bool magnetic = b.PrototypeIndex == 9;
            if (magnetic && now-b.GateAt > .65f) return;
            float angle = magnetic ? PI*.5f : 0;
            gate = MoveTowards(gate,b.GateOpen ? 1 : 0,Time.unscaledDeltaTime*6);
            float u = SmoothStep(0,1,gate);
            float scale = magnetic ? 1 - SmoothStep(0,1,(now-b.GateAt-.32f)/.28f) : Scale(b.Arms[1],now);
            if (!magnetic)
            {
                press = MoveTowards(press,b.ButtonDown ? 1 : 0,Time.unscaledDeltaTime*9);
                Draw(Fixture.Wire,Board.Button,size:scale);
                Draw(Fixture.ButtonBase,Board.Button,size:scale);
                Draw(Fixture.Button,Board.Button,lift:1-4*press,size:scale);
                if (press>.01f) Draw(Fixture.Lit,Board.Button,lift:2,size:press*scale);
            }
            Draw(Fixture.Slot,b.Gate,angle,0,scale);
            if (magnetic)
                Draw(Fixture.Barrier,b.Gate + b.GateAxis*(u*22),angle,0,scale,1-.98f*u);
            else Draw(Fixture.Barrier,b.Gate,angle,-7*u,scale);
            Burst(b.Gate,now-b.GateAt);
        }

        public bool Render(Board b, float now)
        {
            if (b.IsPrototype && (b.PrototypeIndex < 4 || b.PrototypeIndex > 10)) return false;
            used = 0; changed = false;
            var a = b.Arms[0];
            float size = Scale(a,now);
            switch (b.PrototypeIndex)
            {
                case 4:
                    for (int i=0;i<4;i++)
                    {
                        Vector2 p = Vector2.Lerp(a.Origin,b.Arms[1].Origin,i/3f);
                        float angle = i%2==0 ? a.Angle : PI/12-a.Angle;
                        Draw(Fixture.Gear,p,angle,-2.16f,size);
                        if (i==1 || i==2) Draw(Fixture.Bearing,p,0,-2.1f,size);
                    }
                    break;
                case 5: Gate(b,now); break;
                case 6: Key(b,now); break;
                case -1:
                case 7:
                    for (int i=0; i<b.Arms.Length; i++)
                    {
                        var arm = b.Arms[i];
                        if (!arm.ReverseNext && b.Ratchet(i) == 0) continue;
                        Draw(arm.ReverseNext ? Fixture.Counter : Fixture.Clockwise,arm.Origin,
                            arm.Angle+PI,-.7f,Scale(arm,now));
                    }
                    break;
                case 8: Draw(Fixture.Ring,a.Origin,b.RingAngle,0,size); break;
                case 9:
                    Gate(b,now);
                    float age = now-b.GateAt;
                    float fade = 1-SmoothStep(0,1,(age-.06f)/.31f);
                    for (int i=0;i<2;i++)
                    {
                        var arm = b.Arms[i];
                        Draw(i==0 ? Fixture.Positive : Fixture.Negative,arm.Tip(arm.Angle),arm.Angle,0,fade);
                        if (!b.GateOpen)
                        {
                            Draw(Fixture.Stop,arm.Origin+new Vector2(i==0 ? 9 : -9,19));
                            Draw(Fixture.Stop,arm.Origin+new Vector2(i==0 ? -9 : 9,-19));
                        }
                    }
                    if (!b.GateOpen)
                    {
                        Vector2 l=a.Tip(a.Angle), r=b.Arms[1].Tip(b.Arms[1].Angle);
                        var gap = r-l;
                        if (gap.magnitude<42)
                            Draw(Fixture.Bolt,(l+r)*.5f,Atan2(gap.y,gap.x),7,.87f+.13f*Sin(now*23),Max(.55f,(gap.magnitude-11)/12));
                    }
                    Burst(new Vector2(160,155),age); break;
                case 10:
                    Draw(Fixture.Track,new Vector2((Board.TrackLeft+Board.TrackRight)/2,a.Origin.y),size:size);
                    Draw(Fixture.Carriage,a.Origin,size:size);
                    Draw(Fixture.Pin,Board.StopPin,size:size);
                    break;
            }
            for (int i=used; i<pool.Count; i++) changed |= pool[i].Hide();
            return changed;
        }
        public void Dispose()
        {
            foreach (var mesh in meshes.Values) Object.Destroy(mesh);
        }
    }
}
