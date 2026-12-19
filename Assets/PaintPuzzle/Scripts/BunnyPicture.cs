using UnityEngine;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    // One sample per capsule. Mirroring the artwork keeps the features aligned
    // with the diamond rows, including the individual highlights in each eye.
    internal static class BunnyPicture
    {
        public static readonly Color Fur = new Color32(181, 125, 255, 255);
        static readonly Color Shade = new Color32(145, 88, 225, 255);
        static readonly Color Blush = new Color32(255, 116, 171, 255);
        static readonly Color Rose = new Color32(236, 78, 143, 255);
        static readonly Color Cream = new Color32(255, 238, 212, 255);
        static readonly Color Plum = new Color32(69, 26, 73, 255);
        static readonly Color Nose = new Color32(132, 29, 94, 255);

        public static bool Sample(Vector2 point, out Color ink, out float motion)
        {
            float x = Abs(point.x - Board.Width * .5f);
            float y = point.y;
            bool Oval(float cx, float cy, float width, float height)
            {
                float dx = (x - cx) / width, dy = (y - cy) / height;
                return dx * dx + dy * dy <= 1;
            }

            motion = 0;
            ink = Color.clear;
            if (Oval(0, 529, 115, 137))
                ink = Oval(0, 506, 110, 137) ? Fur : Shade;
            if (Oval(0, 556, 76, 98)) ink = Cream;
            if (Oval(88, 511, 35, 60)) ink = Oval(86, 501, 32, 57) ? Fur : Shade;
            if (Oval(90, 630, 60, 69))
            {
                ink = Oval(90, 622, 60, 66) ? Fur : Shade;
                if (Oval(90, 635, 38, 44)) ink = Cream;
                if (Oval(90, 647, 23, 18) || Oval(69, 619, 8, 10) ||
                    Oval(90, 612, 8, 10) || Oval(111, 619, 8, 10)) ink = Blush;
            }

            float ear = 81 - (y - 121) * .26f;
            if (Oval(ear, 131, 45, 91))
            {
                ink = Oval(ear, 125, 42, 89) ? Fur : Shade;
                if (Oval(ear, 135, 23, 70)) ink = y < 98 ? Rose : Blush;
                motion = -InverseLerp(185, 45, y);
            }

            if (Oval(0, 314, 147, 125) || Oval(82, 326, 60, 80))
            {
                motion = 0;
                ink = Oval(0, 302, 142, 118) ? Fur : Shade;
                if (Oval(0, 353, 68, 50)) ink = Cream;
                if (Oval(101, 337, 25, 20)) ink = Blush;
                if (Oval(58, 292, 22, 31))
                {
                    ink = Oval(58, 273, 6, 6) ? Color.white : Plum;
                    // Keep a curved row visible when the other eye cells blink.
                    if (Abs(y - (294 + .026f * (x - 58) * (x - 58))) > 6.5f) motion = 1;
                }
                if (Oval(0, 346, 17, 11) || Oval(0, 355, 9, 7)) ink = Nose;
                float smile = 374 - .045f * (x - 15) * (x - 15);
                if (Oval(0, 360, 6, 13) || (x <= 32 && Abs(y - smile) < 6)) ink = Plum;
            }
            return ink.a > 0;
        }
    }
}
