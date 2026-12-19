using UnityEngine;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    // A soft stamp for each foot, in board coordinates. Generated only on level load.
    // Mip levels provide a cheap penumbra without a second camera or a shadow pass.
    internal sealed class Waterline
    {
        const int Margin = 32, Step = 2;
        const int W = (Board.Width + 2 * Margin) / Step, H = (Board.Height + 2 * Margin) / Step;
        readonly Texture2D mask = new(W, H, TextureFormat.R8, true, true) {
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "Island silhouette"
        };
        readonly byte[] pixels = new byte[W * H];
        readonly Material water;
        static readonly int Ripple = Shader.PropertyToID("_Ripple");

        public Waterline(Material source, MeshRenderer renderer)
        {
            renderer.sharedMaterial = water = new Material(source);
            water.SetTexture("_Shore", mask);
            water.SetVector("_Map", new Vector4(Margin, Margin, 1f / (W * Step), 1f / (H * Step)));
        }

        public void Reset()
        {
            System.Array.Clear(pixels, 0, pixels.Length);
            water.SetVector(Ripple, Vector4.zero);
        }

        public void Stamp(Vector2 p, float pitch)
        {
            Vector2 center = (p + Vector2.one * (Margin - Step * .5f)) / Step;
            float r = pitch * .58f / Step;
            int x0 = RoundToInt(center.x), y0 = RoundToInt(center.y);
            for (int y = y0 - 5; y <= y0 + 5; ++y)
            for (int x = x0 - 5; x <= x0 + 5; ++x)
            {
                float dx = x - center.x, dy = y - center.y;
                int i = y * W + x;
                float value = Clamp01(.5f + (r * r - dx * dx - dy * dy) / (5 * r));
                pixels[i] = (byte)Max(pixels[i], RoundToInt(value * 255));
            }
        }

        public void Bake()
        {
            mask.SetPixelData(pixels, 0);
            mask.Apply(true);
        }

        public void Animate(Board.Tether chain, float now, float entry)
        {
            water.SetFloat("_Entry", entry);
            if (chain == null || chain.Attached) return;
            float t = (now - chain.ReleasedAt - .23f) / .87f;
            if (t < 0) return;
            var p = (chain.Start + chain.End) * .5f;
            water.SetVector(Ripple, new Vector4(p.x, p.y, t * 235, 1 - Clamp01(t)));
        }

        public void Dispose()
        {
            Object.Destroy(mask);
            Object.Destroy(water);
        }
    }
}
