using UnityEngine;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    internal enum Fixture
    {
        Gear, Bearing, ButtonBase, Button, Wire, Slot, Barrier, Lit, Lock, Shackle, Key,
        Clockwise, Counter, Ring, Positive, Negative, Bolt, Track, Carriage, Pin, Star, Stop
    }

    // All fixtures use the same vertex layout and light response as the scraper.
    internal sealed class MechanismMesh : HardwareMesh
    {
        static readonly Color32 Brass = new(247, 163, 42, 254), Gold = new(255, 204, 77, 254),
            Light = new(255, 237, 154, 254), Bronze = new(146, 74, 17, 254), Ink = new(28, 44, 53, 255),
            Red = new(242, 52, 39, 255), Blue = new(22, 122, 247, 255), Aqua = new(0, 231, 203, 255),
            Orange = new(255, 119, 6, 255), White = new(255, 254, 231, 255), Mint = new(106, 255, 167, 255);

        void Bar(float x, float y, float w, float h, float z, Color32 c, float angle = 0, float corner = .45f, float depth = .6f)
        {
            float r = Min(corner, Min(w, h) * .5f);
            Part(-w/2, w/2, h/2, r, z - depth, z, Min(depth * .7f, r), c, angle * Deg2Rad, x, y);
        }
        void Rivet(float x, float y, float z, float r = 1.6f)
        {
            Disc(r, z - .8f, z, .55f, Steel, x, y);
            Bar(x, y, r * 1.35f, .52f, z + .1f, Ink, 38);
        }

        // Swept, bevelled annulus. A partial sweep has solid end faces.
        void Arc(float radius, float width, float z, Color32 color, float start = 0, float span = 360,
                 float depth = 1.4f, float x = 0, float y = 0)
        {
            float b = Min(width * .28f, depth * .45f);
            int n = Max(8, CeilToInt(radius * span * Deg2Rad / 1.5f));
            Vector2 finish = new(0, color.a == 254 ? .6f : .12f);
            int first = Count;
            for (int i = 0; i <= n; i++)
            {
                float a = (start + span * i / n) * Deg2Rad;
                Vector3 dir = new(Cos(a), Sin(a), 0);
                for (int j = 0; j < 8; j++)
                {
                    int side = j < 4 ? -1 : 1;
                    int step = j < 4 ? j : 7 - j;
                    float t = Max(0, step - 1) * PI / 4;
                    Vector3 normal = dir * (side * Cos(t)) + Vector3.back * Sin(t);
                    var v = new Vector3(x,y,0) + dir * (radius + side * (width/2 - b))
                        + Vector3.back * (step == 0 ? z - depth : z - b) + b * normal;
                    int k = Count;
                    Vertex(v, normal, color, finish);
                    if (i == 0 || j == 0) continue;
                    Triangle(k - 9, k - 1, k);
                    Triangle(k - 9, k, k - 8);
                }
            }
            if (span >= 360) return;
            int end = first + 8 * n;
            for (int i = 1; i < 7; i++)
            {
                Triangle(first, first + i + 1, first + i);
                Triangle(end, end + i, end + i + 1);
            }
        }

        void Gear()
        {
            // Twelve teeth, 36 units between shafts. Half a tooth of phase on each neighbour.
            for (int j = 0; j < 12; j++)
            {
                float a = j * PI / 6;
                Bar(Cos(a)*17.4f, Sin(a)*17.4f, 5, 4.35f, 1.75f, Brass, j*30, .68f, 2.25f);
                if (j % 2 == 0)
                    Bar(Cos(a)*9, Sin(a)*9, 10, 3.4f, 1.52f, Brass, j*30, .7f, 2);
            }
            Arc(14.65f, 3.6f, 2.15f, Gold, depth: 2.85f);
            Arc(14.65f, .52f, 2.27f, Bronze);
            Disc(6.8f, -.5f, 2.12f, .8f, Gold);
            Arc(5.5f, .62f, 2.22f, Bronze);
            Disc(4.4f, 2, 2.34f, .22f, Graphite);
        }
        void Arrow(int sign)
        {
            Arc(16, 6.1f, 1.75f, Bronze, -105, 210, 2.1f);
            Arc(16, 5.2f, 2.3f, Orange, -105, 210);
            Arc(16, 2.1f, 2.54f, White, -97, 194);
            float a = sign * 101 * Deg2Rad;
            var forward = Vector2.Perpendicular(Board.Direction(a)) * sign;
            for (int j = 0; j < 9; j++)
            {
                Vector2 p = Board.Direction(a) * 16 + forward * (j - 1);
                Bar(p.x,p.y,13 - 1.38f*j,1.5f,2.6f,Orange,101*sign);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 p = Board.Direction(a) * (16 + side * 1.65f);
                Bar(p.x,p.y,6.2f,2.2f,2.88f,White,sign * (101 - side * 45));
            }
            for (int j = -3; j <= 3; j++)
            {
                var p = Board.Direction(j * .52f) * 10.3f;
                Bar(p.x,p.y,2.4f,1.4f,1.2f,Brass,j*30);
            }
        }
        void LockRing()
        {
            float radius = Board.RingRadius;
            Arc(radius, 10, 3.6f, Bronze, 36, 288, 4.2f);
            Arc(radius, 9.3f, 5.5f, Brass, 36, 288, 2.2f);
            Arc(radius, 6.6f, 5.8f, Gold, 36, 288);
            Arc(radius - 2.9f, .65f, 5.95f, Light, 36, 288);
            for (int j = -1; j <= 1; j += 2)
            {
                var p = Board.Direction(36 * j * Deg2Rad) * radius;
                Bar(p.x,p.y,10.4f,3.3f,6.2f,Graphite,j*36,1,5.8f);
                Rivet(p.x,p.y,6.7f,1.28f);
            }
            for (int j = 3; j <= 21; j++)
            {
                float angle = j * 15;
                Vector2 p = Board.Direction(angle * Deg2Rad) * (radius + 1.8f);
                Bar(p.x,p.y,j%3==0 ? 3f : 1.6f,.68f,6,Bronze,angle);
            }
            Arc(radius, 15, 6.7f, Ink, 164, 32, 6);
            Arc(radius, 13, 8, Aqua, 165, 30, 2.4f);
            for (int j = -2; j <= 2; j++)
            {
                Vector2 p = Board.Direction(PI + j * .066f) * radius;
                Bar(p.x,p.y,8,1.36f,8.7f,White,j*3.8f,.6f);
            }
        }
        void Magnet(bool positive)
        {
            Bar(0,0,14,14,5.15f,Ink,0,3.4f,5);
            Bar(0,0,13,13,6.9f,positive ? Red : Blue,0,3,2.1f);
            Bar(0,0,8,2.1f,7.2f,White);
            if (positive) Bar(0,0,2.1f,8,7.23f,White);
            Bar(5.9f,0,1.4f,10,7.05f,Steel,0,.6f,3);
        }
        void Rail()
        {
            float length = Board.TrackRight - Board.TrackLeft;
            Bar(0,0,length+19,18,-.6f,Steel,0,9,1.5f);
            Bar(0,0,length+16,15,-.3f,Graphite,0,7);
            Bar(0,0,length+9,8,0,Ink,0,4);
            for (int i=-4;i<=4;i++)
            {
                for (int j=-1;j<=1;j+=2)
                    Bar(i*12,j*5.55f,1.45f,2,.1f,Steel);
            }
            Rivet(-length/2,0,.5f,2.7f); Rivet(length/2,0,.5f,2.7f);
        }

        public Mesh Build(Fixture type)
        {
            switch (type)
            {
                case Fixture.Gear: Gear(); break;
                case Fixture.Bearing: Rivet(0,0,3.4f,3.6f); break;
                case Fixture.ButtonBase:
                    Disc(14,-1,.5f,1,Graphite); Disc(12.6f,.3f,1.1f,.78f,Gold);
                    Disc(11.3f,.9f,1.35f,.32f,Ink); break;
                case Fixture.Button:
                    Disc(10.1f,0,3.5f,1.3f,Bronze); Disc(9.8f,3,5,1.15f,Gold);
                    Bar(0,0,9,9,5.3f,Bronze,45,1.1f); Bar(0,0,7,7,5.6f,Light,45,.6f); break;
                case Fixture.Wire:
                    Bar(46.5f,0,93,3.6f,-.65f,Bronze); Bar(46.5f,0,93,1.6f,-.4f,Gold);
                    Bar(93,13,3.6f,28,-.65f,Bronze); Bar(93,13,1.6f,27,-.4f,Gold);
                    Disc(3.3f,-1,0,.8f,Brass,93); break;
                case Fixture.Slot:
                    Bar(0,0,54,15,-.6f,Steel,0,6,1.8f); Bar(0,0,52,13,-.35f,Ink,0,5);
                    Bar(0,0,43,4,-.15f,Mint,0,2); break;
                case Fixture.Barrier:
                    Bar(0,0,48,11,3.5f,Graphite,0,3,4);
                    Bar(0,0,46,9.5f,6,Red,0,2.5f,3);
                    for (int j=-1;j<=1;j++) Bar(10*j,0,4.2f,8.7f,6.24f,White,-29);
                    Rivet(-19,0,6.8f); Rivet(19,0,6.8f); break;
                case Fixture.Lit: Disc(3.8f,0,1,.7f,Mint); break;
                case Fixture.Lock:
                    Bar(0,0,24,20,5,Bronze,0,4,5); Bar(0,0,23,19,7,Gold,0,3.4f,3);
                    Disc(3,6.9f,7.3f,.32f,Ink,0,2); Bar(0,-2,3.4f,7,7.4f,Ink); break;
                case Fixture.Shackle:
                    Arc(7,4,4.7f,Steel,0,180,4,0,13);
                    Bar(-7,9,4,9,4.7f,Steel,0,1.8f,4); Bar(7,9,4,9,4.7f,Steel,0,1.8f,4); break;
                case Fixture.Key:
                    Bar(4,0,23,5,2.1f,Bronze,0,1.3f,2.3f);
                    Bar(4,.5f,23,4.4f,3.15f,Gold,0,1.2f,2);
                    Bar(13,-3,4,7,3.12f,Brass); Bar(7,-2,3,5,3.14f,Gold);
                    Arc(6.25f,4.8f,3.6f,Gold,0,360,3.5f,-9);
                    Arc(6.6f,.78f,3.7f,Light,0,360,.55f,-9); break;
                case Fixture.Clockwise: Arrow(-1); break;
                case Fixture.Counter: Arrow(1); break;
                case Fixture.Ring: LockRing(); break;
                case Fixture.Positive: Magnet(true); break;
                case Fixture.Negative: Magnet(false); break;
                case Fixture.Bolt:
                    Bar(-3,1,9,2,1.25f,Aqua,-26); Bar(3,-1,9,2,1.26f,White,-26);
                    Bar(0,0,2,6,1.3f,White); break;
                case Fixture.Track: Rail(); break;
                case Fixture.Carriage:
                    Bar(0,0,37,16,1.2f,Bronze,0,5,1.7f); Bar(0,0,36,15,2,Brass,0,4,1.3f);
                    for (int i=-1;i<=1;i+=2) for (int j=-1;j<=1;j+=2)
                        Bar(i*13,j*1.85f,5.8f,2,2.45f,White,-i*j*44);
                    break;
                case Fixture.Pin:
                    Disc(10,0,3,1.1f,Ink); Disc(9,2.8f,6.4f,1.1f,Steel);
                    Disc(7,6,7,.65f,Red); Bar(0,0,9,2.8f,7.2f,White); break;
                case Fixture.Stop:
                    Disc(3,0,2.3f,1,Brass); Rivet(0,0,2.7f); break;
                case Fixture.Star:
                    Bar(0,0,2,10,1,Light,0,1); Bar(0,0,8,2,1.05f,White,0,1); break;
            }
            return Finish(type.ToString());
        }
    }
}
