using UnityEngine;
using UnityEngine.UI;

namespace RotateCarve
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Pill : MaskableGraphic
    {
        public float Radius;
        public Color Border;
        public bool Shadow, Raised, Inset, Gloss;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Shadow || Raised)
            {
                Round(vh, -1.4f, -4, new Color32(4, 67, 76, 25));
                Round(vh, -.65f, -3, new Color32(4, 55, 65, 44));
                Round(vh, 0, -2, new Color32(4, 49, 57, 57));
            }
            if (Raised)
            {
                Round(vh, 0, -1.3f, color * new Color(.68f,.73f,.72f,1));
                Round(vh, 0, 0, Color.Lerp(color, Color.white, .55f));
            }
            if (Border.a > 0) Round(vh, 0, 0, Border);
            Round(vh, Border.a > 0 ? 1 : Raised ? .6f : 0, 0, color, Raised || Inset || Gloss);
        }
        void Round(VertexHelper vh, float pad, float offset, Color tint, bool gradient = false)
        {
            var r = rectTransform.rect;
            var half = r.size * .5f - Vector2.one * pad;
            if (half.x <= 0 || half.y <= 0) return;
            float radius = Mathf.Min(Radius - pad, Mathf.Min(half.x, half.y));
            var center = r.center + Vector2.up * offset;
            int start = vh.currentVertCount;
            vh.AddVert(center, tint, Vector2.zero);
            for (int i = 0; i < 4; i++)
            {
                var origin = center + new Vector2((i == 0 || i == 3 ? 1 : -1) * (half.x - radius), (i < 2 ? 1 : -1) * (half.y - radius));
                for (int j = 0; j <= 10; j++)
                {
                    var p = origin + Board.Direction((i + j * .1f) * Mathf.PI * .5f) * radius;
                    int k = vh.currentVertCount;
                    Color shade = tint;
                    if (gradient)
                    {
                        float t = Mathf.Clamp((p.y - center.y) / half.y, -1, 1);
                        float bevel = Inset ? .23f * Mathf.Max(0, t) : .15f * Mathf.Pow(Mathf.Max(0, -t), 3);
                        float sheen = Inset ? 0 : (Gloss ? .24f : .16f) * Mathf.Max(0, t);
                        shade = Color.Lerp(tint, Color.white, sheen) * new Color(1-bevel,1-bevel,1-bevel,1);
                    }
                    vh.AddVert(p, shade, Vector2.zero);
                    if (k > start + 1) vh.AddTriangle(start, k, k - 1);
                }
            }
            vh.AddTriangle(start, start + 1, vh.currentVertCount - 1);
        }
    }
}
