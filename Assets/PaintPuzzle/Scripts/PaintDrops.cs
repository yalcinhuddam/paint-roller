using UnityEngine;
using UnityEngine.UI;

namespace RotateCarve
{
    // A fixed-size pool drawn as one UI mesh, shared by all active rollers.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PaintDrops : MaskableGraphic
    {
        struct Drop
        {
            public Vector2 Position, Velocity;
            public float Start, Size;
            public Color Color;
        }
        readonly Drop[] pool = new Drop[224];
        int cursor;
        float until;
        public System.Func<Vector2,Vector2> Project;
        public Color Ink;
        public void Clear()
        {
            System.Array.Clear(pool, 0, pool.Length);
            cursor = 0;
            until = 0;
            SetVerticesDirty();
        }
        void Emit(Vector2 p, float power, Color tint)
        {
            pool[cursor] = new Drop {
                Position=p, Velocity=Random.insideUnitCircle*power+Vector2.up*power,
                Start=Time.unscaledTime, Size=Random.Range(.48f,1.14f), Color=tint
            };
            cursor = (cursor+1) % pool.Length;
            until = Time.unscaledTime + .4f;
            SetVerticesDirty();
        }
        public void Splash(Vector2 p)
        {
            Emit(p, 62, new Color(1, 1, 1, .72f));
        }
        public void Spark(Vector2 p)
        {
            for(int i=0;i<12;i++) Emit(p,100,new Color32(255,212,86,255));
        }
        public void ComboBurst(Board.Arm arm, int combo)
        {
            for(int i=0;i<Mathf.Min(60,10*combo);i++)
                Emit(arm.Origin,170,i%3==0 ? Color.white : Ink);
        }
        void LateUpdate()
        {
            if(until == 0) return;
            if(Time.unscaledTime >= until) until = 0;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            foreach(var drop in pool)
            {
                float t = Time.unscaledTime - drop.Start;
                if(drop.Size == 0 || t >= .4f) continue;
                Vector2 p = Project(drop.Position) + t * (drop.Velocity - Vector2.up*340*t);
                float r = drop.Size * (1 - t/.4f);
                int k = vh.currentVertCount;
                vh.AddVert(p, Color.Lerp(drop.Color,Color.white,.38f), Vector2.zero);
                for(int j=0;j<8;j++)
                {
                    vh.AddVert(p+Board.Direction(Board.Tau*j/8)*r, drop.Color, Vector2.zero);
                    vh.AddTriangle(k, k+1+(j+1)%8, k+1+j);
                }
            }
        }
    }
}
