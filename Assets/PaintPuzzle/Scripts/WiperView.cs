using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    internal sealed class WiperView
    {
        const int ModelLayer = 0;
        readonly Transform root, cutters;
        readonly Transform fixtures;
        readonly Material normal, selected, contact, silver;
        readonly Texture2D velvet;
        readonly PainterStyle style;
        readonly Dictionary<(float radius, bool hub), Mesh> meshes = new();
        readonly Dictionary<(float length, int slot), ChainMesh> chains = new();
        readonly ChainMesh[] links = new ChainMesh[2];
        readonly Part[] ropes = new Part[2];
        readonly MechanismView mechanisms;
        readonly List<Part[]> models = new();
        readonly List<IceShell> ice = new();
        readonly Shader iceShader;
        readonly Material[] steel = new Material[2];
        static readonly int Glint = Shader.PropertyToID("_Glint");
        Board current;


        public WiperView(Transform parent, Shader shader, Shader iceShader, PainterStyle style)
        {
            this.iceShader = iceShader;
            root = new GameObject("3D Wipers").transform;
            root.SetParent(parent, false);
            root.localRotation = Quaternion.Euler(90, 0, 0);
            cutters = new GameObject("Paint rollers").transform;
            cutters.SetParent(root, false);
            fixtures = new GameObject("Locks and chains").transform;
            fixtures.SetParent(root, false);
            fixtures.localPosition = Vector3.back * (16 + WiperMesh.TouchPlane);

            this.style = style;
            if (style == PainterStyle.VelvetRoller) velvet = BakeVelvet();
            Material Finish(string label, Color32 color, bool cutter = true)
            {
                var material = new Material(shader) { name = label };
                material.SetColor("_Enamel", color);
                material.SetFloat("_Contour", cutter ? 1 : 0);
                if (cutter && velvet)
                {
                    material.SetTexture("_Velvet", velvet);
                    material.SetVector("_Sleeve", new Vector4(WiperMesh.SpongeCenterZ,
                        WiperMesh.CollarRadius, WiperMesh.SpongeRadius, WiperMesh.GrooveRadius));
                }
                return material;
            }
            normal = Finish("Paint", new Color32(9, 201, 194, 255));
            selected = Finish("Active paint", new Color32(255, 180, 23, 255));
            contact = Finish("Impact", new Color32(255, 157, 37, 255));
            silver = Finish("Chain steel", new Color32(161, 180, 197, 255), cutter: false);
            for (int i = 0; i < ropes.Length; i++)
            {
                ropes[i] = new Part(fixtures, "Chain " + (i + 1));
                steel[i] = new Material(silver);
            }
            mechanisms = new MechanismView(fixtures, silver);
        }

        // Bake one seamless revolution, shared by every length and paint colour.
        // R = velvet nap, G = relief, B = signed slope, A = exposed liquid ink.
        static Texture2D BakeVelvet()
        {
            const int width = 256, height = 512;
            var tile = new Texture2D(width, height, TextureFormat.RGBA32, true, true)
            {
                name = "Velvet spiral",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            var pixels = new Color32[width * height];
            var random = new System.Random(149);
            // Short, overlapping fibres lean with the nap. Wrap their tips
            // so no seam passes the camera as the sleeve rolls.
            for (int i = 0; i < pixels.Length; i++)
            {
                int x = random.Next(width), y = random.Next(height);
                int lean = random.Next(-1, 2);
                int shade = random.Next(40, 236);
                for (int j = 0; j < 3; j++)
                {
                    int column = (x + width + (j == 2 ? lean : 0)) % width;
                    pixels[(y + j) % height * width + column].r = (byte)(shade + j * 9);
                }
            }
            // Store the same spiral cross-section at each angular offset.
            var profile = new Color32[height];
            for (int i = 0; i < height; i++)
            {
                float phase = Repeat((i + .5f) / height + .5f, 1) - .5f;
                float distance = Abs(phase);
                float wet = 1 - SmoothStep(0, 1, (distance - .039f) / .013f);
                float ridge = WiperMesh.Profile(phase * Board.Tau);
                float slope = Sign(phase) * (1 - SmoothStep(0, 1, (distance - .06f) / .32f));
                // The paint in the trough has a convex meniscus.
                slope = Lerp(slope, -phase * 17, wet);
                profile[i].g = (byte)RoundToInt(ridge * 255);
                profile[i].b = (byte)RoundToInt((.5f + .5f * slope) * 255);
                profile[i].a = (byte)RoundToInt(wet * 255);
            }
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int index = y * width + x;
                var sample = profile[(x * (height / width) + height - y) % height];
                sample.r = pixels[index].r;
                pixels[index] = sample;
            }
            tile.SetPixels32(pixels);
            tile.Apply(true, true);
            return tile;
        }

        public void SetPaint(Color color)
        {
            normal.SetColor("_Enamel", color);
            selected.SetColor("_Enamel", Color.Lerp(color, Color.white, .022f));
            normal.SetColor("_SpongePaint", color);
            selected.SetColor("_SpongePaint", color);
            contact.SetColor("_SpongePaint", color);
        }

        // Intersect in cutter space so camera tilt and housing height affect
        // touch placement without moving any of the board's cutting circles.
        public Vector2 TouchPoint(Ray ray)
        {
            Vector3 p = cutters.InverseTransformPoint(ray.origin);
            Vector3 d = cutters.InverseTransformVector(ray.direction);
            p += d * ((-WiperMesh.SpongeHeight - p.z) / d.z);
            return new Vector2(p.x, -p.y);
        }

        // The pivot belongs to the puzzle. The child transform belongs to the artist.
        internal sealed class Part
        {
            readonly Transform pivot;
            readonly MeshFilter filter;
            readonly MeshRenderer renderer;
            Material lastFinish;
            MaterialPropertyBlock properties;
            static readonly int Opacity = Shader.PropertyToID("_Opacity");
            float lastOpacity = 1, lastRoll, lastPress, lastBrush, lastFrozen;
            static readonly int Roll = Shader.PropertyToID("_Roll");
            static readonly int SpongePress = Shader.PropertyToID("_SpongePress");
            static readonly int BrushDirection = Shader.PropertyToID("_BrushDirection");
            static readonly int Frozen = Shader.PropertyToID("_Frozen");
            public Transform Model => filter.transform;

            public Part(Transform parent, string name, int layer = ModelLayer)
            {
                pivot = new GameObject(name + " Pivot").transform;
                pivot.SetParent(parent, false);
                var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                item.layer = layer;
                item.transform.SetParent(pivot, false);
                filter = item.GetComponent<MeshFilter>();
                renderer = item.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            public void Bind(Mesh mesh, Vector2 origin, float lift = 0)
            {
                if (filter.sharedMesh != mesh)
                {
                    filter.sharedMesh = mesh;
                    pivot.hasChanged = true;
                }
                Position(origin, lift);
            }

            public void Position(Vector2 origin, float lift = 0)
            {
                var position = new Vector3(origin.x, -origin.y, -lift);
                if (pivot.localPosition != position) pivot.localPosition = position;
            }

            public bool Hide()
            {
                if (!pivot.gameObject.activeSelf) return false;
                pivot.gameObject.SetActive(false);
                return true;
            }

            public bool Show(Quaternion rotation, Vector3 scale, Material finish, float opacity = 1, float roll = 0, float press = 0, float brush = 0, float frozen = 0)
            {
                bool changed = false;
                if (lastOpacity != opacity || lastRoll != roll || lastPress != press || lastBrush != brush || lastFrozen != frozen)
                {
                    properties ??= new MaterialPropertyBlock();
                    properties.SetFloat(Opacity, opacity);
                    properties.SetFloat(Roll, roll);
                    properties.SetFloat(SpongePress, press);
                    properties.SetFloat(BrushDirection, brush);
                    properties.SetFloat(Frozen, frozen);
                    renderer.SetPropertyBlock(properties);
                    lastOpacity = opacity;
                    lastRoll = roll;
                    lastPress = press;
                    lastBrush = brush;
                    lastFrozen = frozen;
                    changed = true;
                }
                if (!pivot.gameObject.activeSelf)
                {
                    pivot.gameObject.SetActive(true);
                    changed = true;
                }
                if (lastFinish != finish)
                {
                    renderer.sharedMaterial = lastFinish = finish;
                    changed = true;
                }
                if (pivot.localRotation != rotation) pivot.localRotation = rotation;
                if (pivot.localScale != scale) pivot.localScale = scale;
                var model = filter.transform;
                changed |= model.hasChanged || pivot.hasChanged;
                model.hasChanged = pivot.hasChanged = false;
                return changed;
            }
        }

        void Bind(Board board)
        {
            mechanisms.Bind(board);
            current = board;
            foreach (var shell in ice) shell.Hide();
            if (board.Frozen)
            {
                var frozen = board.Arms[board.IceIndex];
                for (int j = 0; j < frozen.Blades; j++)
                {
                    if (j == ice.Count) ice.Add(new IceShell(cutters, ModelLayer, iceShader));
                    ice[j].Bind(frozen);
                }
            }
            for (int i = 0; i < links.Length; i++)
            {
                var tether = i == 0 ? board.Chain : board.SecondChain;
                links[i] = null;
                if (tether == null) continue;
                if (!chains.TryGetValue((tether.Length, i), out links[i]))
                {
                    links[i] = new ChainMesh(tether.Length);
                    chains.Add((tether.Length, i), links[i]);
                }
                links[i].Reset(tether);
                ropes[i].Bind(links[i].Mesh, links[i].Origin);
            }
            for (int i = 0; i < board.Arms.Length; i++)
            {
                var arm = board.Arms[i];
                if (i == models.Count) models.Add(new Part[Board.Arm.MaxBlades]);
                for (int j = 0; j < arm.Blades; j++)
                {
                    var key = (arm.Radius, j == 0);
                    if (!meshes.TryGetValue(key, out var mesh))
                    {
                        var builder = new WiperMesh();
                        mesh = style == PainterStyle.GoldArm ? builder.BuildGoldArm(arm.Radius, j == 0)
                            : builder.Build(arm.Radius, j == 0);
                        meshes.Add(key, mesh);
                    }
                    var model = models[i][j] ??= new Part(cutters, "Wiper " + (i + 1) + (j == 0 ? "" : " Blade " + (j + 1)), ModelLayer);
                    model.Bind(mesh, arm.Origin, WiperMesh.RollerPlane);
                }
                for (int j = arm.Blades; j < models[i].Length; j++) models[i][j]?.Hide();
            }
            for (int i = board.Arms.Length; i < models.Count; i++)
                foreach (var model in models[i]) model?.Hide();
        }

        public void Render(Board board, float now, bool flash, Vector3 wiperScale, Vector3 chainScale)
        {
            if (current != board) Bind(board);
            mechanisms.Render(board, now);
            for (int i = 0; i < links.Length; i++)
            {
                var tether = i == 0 ? board.Chain : board.SecondChain;
                if (links[i] != null && now - tether.ReleasedAt < ChainMesh.FallTime)
                {
                    links[i].Update(tether, now);
                    ropes[i].Position(links[i].Origin);
                    bool taut = flash && board.Hit == -1 && board.Taut == tether && tether.Attached;
                    var span = tether.End - tether.Start;
                    var axis = span / Max(1, span.sqrMagnitude);
                    steel[i].SetVector(Glint, taut
                        ? new Vector4(axis.x, -axis.y, (now - board.HitAt) / .36f - .56f, .85f)
                        : Vector4.zero);
                    ropes[i].Show(Quaternion.identity, chainScale, steel[i]);
                }
                else ropes[i].Hide();
            }
            for (int i = 0; i < board.Arms.Length; i++)
            {
                var arm = board.Arms[i];
                float exit = arm.Done ? Clamp01((now - arm.Removed) / .205f) : 0;
                float opacity = 1 - SmoothStep(0, 1, (exit - .67f) / .33f);
                float press = arm.Moving && !arm.Recoiling ? Sin(PI * Clamp01(arm.elapsed / .12f)) : 0;
                var scale = wiperScale;
                scale.z *= 1 - .05f * press;
                scale.x *= 1 - .85f * SmoothStep(0, 1, exit);
                scale.y *= 1 - .49f * exit * exit;
                var finish = now - arm.ImpactAt < .43f ? contact
                    : arm.Moving || board.Selected == i ? selected : normal;
                for (int j = 0; j < arm.Blades; j++)
                {
                    var model = models[i][j];
                    var rotation = Quaternion.AngleAxis(-arm.BladeAngle(j) * Rad2Deg, Vector3.forward);
                    float plane = WiperMesh.RollerPlane - (style == PainterStyle.GoldArm ? 2.6f : 0);
                    model.Position(arm.Origin, plane - press * 1.45f);
                    if (opacity <= 0) model.Hide();
                    else if (style == PainterStyle.GoldArm) model.Show(rotation, scale, finish, opacity);
                    else
                    {
                        float roll = WiperMesh.Spin(arm.Radius, arm.Angle);
                        float brush = arm.motion == Board.Motion.Forward ? 1 : arm.motion == Board.Motion.Reverse ? -1 : 0;
                        float frozen = board.Frozen && i == board.IceIndex ? 1 : 0;
                        model.Show(rotation, scale, finish, opacity, roll, arm.Moving ? 1 : .25f, brush, frozen);
                    }
                    if (i == board.IceIndex) ice[j].Render(model.Model, now - board.IceBrokenAt, 1f - (float)board.IceRemaining / board.IceGoal);
                }
            }

        }

        public void Dispose()
        {
            if (root) Object.Destroy(root.gameObject);
            foreach (var shell in ice) shell.Dispose();
            mechanisms.Dispose();
            foreach (var mesh in meshes.Values) Object.Destroy(mesh);
            foreach (var chainMesh in chains.Values) Object.Destroy(chainMesh.Mesh);
            foreach (var mat in steel) Object.Destroy(mat);
            Object.Destroy(velvet);
            Object.Destroy(silver);
            Object.Destroy(normal);
            Object.Destroy(selected);
            Object.Destroy(contact);
        }
    }
}
