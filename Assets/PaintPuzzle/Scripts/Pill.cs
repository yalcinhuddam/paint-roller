using UnityEngine;
using UnityEngine.UI;

namespace RotateCarve
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Pill : MaskableGraphic
    {
        public float Radius;
        public Color Border;
        public bool Shadow;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Shadow) Round(vh, 0, -2, new Color32(6, 44, 52, 255));
            if (Border.a > 0) Round(vh, 0, 0, Border);
            Round(vh, Border.a > 0 ? 1 : 0, 0, color);
        }
        void Round(VertexHelper vh, float pad, float offset, Color tint)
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
                    vh.AddVert(p, tint, Vector2.zero);
                    if (k > start + 1) vh.AddTriangle(start, k, k - 1);
                }
            }
            vh.AddTriangle(start, start + 1, vh.currentVertCount - 1);
        }
    }
}
