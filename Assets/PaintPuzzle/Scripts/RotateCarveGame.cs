using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    internal enum PainterStyle { GoldArm, VelvetRoller }

    public sealed class RotateCarveGame : MonoBehaviour
    {
        [SerializeField] Camera fieldCamera;
        [Tooltip("Zeminden bakış açısı. 90° tam tepeden gösterir.")]
        [SerializeField, Range(50, 90)] float cameraTilt = 50;
        public Texture2D tapHand;
        public Mesh capsule;
        public Material water, capsuleMaterial;
        public AudioClip paintSound;
        public Shader wiperShader, iceShader;
#if UNITY_EDITOR
        [Header("Editor preview (Play Mode)")]
        [SerializeField] bool prototypeBoards = false;
        [SerializeField, Min(1)] int startLevel = 1;
#endif
        [Header("Painter")]
        [Tooltip("Altın kollu boya başlığı veya kadife rulo. Oyun başlarken uygulanır.")]
        [SerializeField] PainterStyle painterStyle = PainterStyle.GoldArm;
        [Header("3D Model Scale")]
        [Tooltip("Görsel ölçek. X uzunluk, Y genişlik, Z yükseklik. Boyama ve çarpışma ölçülerini değiştirmez.")]
        [SerializeField] Vector3 wiperScale = Vector3.one;
        [Tooltip("Zincirin iki bağlantı noktasının ortasına göre görsel ölçeği. Çarpışma eğrisini değiştirmez.")]
        [SerializeField] Vector3 chainScale = Vector3.one;
        public Board Puzzle { get; private set; }
        public CarveSound Sound { get; private set; }
        static readonly string[] PrototypeNames = { "Temel", "Zincir", "Gergin zincir", "Buz", "Dişliler",
            "Düğme ve bariyer", "Altın anahtar", "Tek yön", "Kilit halkası", "Mıknatıslı uçlar", "Raylı vida", "Çoklu zincir" };
        const string SaveKey = "PaintPuzzle.Campaign";
        const float ContinueAfter = 1.05f;
        WiperView wipers;
        [SerializeField] Font interfaceFont;
        RectTransform root, hud, header, menu, knob, stagePanel, scrim;
        Pill toggle;
        Text menuTitle, stageName;
        float loadedAt, shownProgress;
        Canvas canvas;
        Font font;
        PaintField field;
        PaintMask mask;
        PaintDrops chips;
        Pill progress;
        Text percent;
        int displayedPercent = -1;
        public int Painted => field.Painted;
        public int TileCount => field.TileCount;

        Text title, message, iceCount;
        int displayedIce;
        float icePulseAt;
        Pill iceBadge, pause;
        CanvasGroup notice, opening;
        sealed class ComboBadge
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Text Multiplier;

            public float Started;
        }
        ComboBadge combo;
        const float ComboLifetime = .9f;
        Board.Arm previousFinish;
        TurnGuide guide;
        float noticeUntil;
        int pointer = -1;
        enum Grip { None, Ring, Screw }
        Grip grip;
        float gripOffset;
        bool dirty;
        Rect safe;
        Vector2 screen;
        float fittedTilt;
        int Count => Puzzle.IsPrototype ? PrototypeNames.Length : Campaign.Count;
        static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, -y);
            return r;
        }
        Text Label(string str, float x, float y, float w, float h, int size, string hex = "fff2d3", TextAnchor align = TextAnchor.MiddleLeft, Transform parent = null)
        {
            var t = Box(parent ? parent : root, str, x, y, w, h).gameObject.AddComponent<Text>();
            t.raycastTarget = false; t.font = font; t.fontSize = size; t.fontStyle = interfaceFont ? FontStyle.Normal : FontStyle.Bold;
            t.color = Hex(hex); t.text = str; t.alignment = align; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false; return t;
        }
        Pill Shape(Transform parent, string name, float x, float y, float w, float h, float radius, string hex)
        {
            var p = Box(parent, name, x, y, w, h).gameObject.AddComponent<Pill>();
            p.Radius = radius;
            p.color = Hex(hex);
            p.raycastTarget = false;
            return p;
        }
        Pill Button(Transform parent, string label, float x, float y, float w, float h, UnityEngine.Events.UnityAction action, string tint = "fffae9", string ink = "123e48")
        {
            var p = Shape(parent, label, x, y, w, h, h * .5f, tint);
            p.Raised = true;
            p.raycastTarget = true;
            var button = p.gameObject.AddComponent<Button>();
            button.targetGraphic = p;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
            if (label.Length > 0) Label(label, 0, -1, w, h, 15, ink, TextAnchor.MiddleCenter, p.transform);
            return p;
        }

        // Fit the full turning circles in the safe area. The water extends underneath
        // the system bars. Camera, touch input and paint mask use the same transform.
        void Layout() => FitScreen(new Vector2(Screen.width, Screen.height), Screen.safeArea);

        void FitScreen(Vector2 size, Rect safeArea)
        {
            fittedTilt = cameraTilt;
            screen = size;
            safe = safeArea;
            if (safe.width < 1 || safe.height < 1) safe = new Rect(Vector2.zero, screen);
            canvas.scaleFactor = Min(safe.width / 320, safe.height / (safe.width > safe.height ? 420 : 510));
            Vector2 units = safe.size / canvas.scaleFactor;
            Vector2 center = (safe.center - screen * .5f) / canvas.scaleFactor;
            hud.sizeDelta = new Vector2(320, units.y);
            hud.anchoredPosition = center;
            scrim.sizeDelta = screen / canvas.scaleFactor;
            scrim.anchoredPosition = -center;
            dirty = true;
            // Keep room for the opening label, combo and prompt even between fades.
            bool landscape = safe.width > safe.height && !Puzzle.IsPrototype && !Puzzle.IsBunny;
            bool side = Puzzle.IsBunny && units.x > 740;
            Vector2 room = new(units.x - 24, units.y - 132);
            Vector2 target = center + Vector2.down * 8;
            header.anchoredPosition = Vector2.zero;
            if (side)
            {
                header.anchoredPosition = new Vector2(160 - units.x * .5f, 0);
                room = new Vector2(units.x - 342, units.y - 80);
                target = center + new Vector2(156, 20);
            }
            field.Fit(Puzzle, screen / canvas.scaleFactor, target, room, cameraTilt, landscape);
            if (guide.enabled) guide.SetVerticesDirty();
            chips.SetVerticesDirty();
            if (Puzzle.Frozen) PositionIceBadge();
        }

        // The HUD stays in screen space. Project gameplay markers onto that same canvas.
        Vector2 Project(Vector2 p)
        {
            Vector3 uv = fieldCamera.WorldToViewportPoint(new Vector3(p.x, WiperMesh.SpongeHeight, -p.y));
            return new Vector2(uv.x * screen.x, (uv.y - 1) * screen.y) / canvas.scaleFactor;
        }

        void PositionIceBadge()
        {
            var arm = Puzzle.Arms[Puzzle.IceIndex];
            var middle = arm.Blades > 1 ? arm.Origin : (arm.Origin + arm.Tip(arm.Angle)) * .5f;
            iceBadge.rectTransform.anchoredPosition = Project(middle) + new Vector2(-9, 10);
        }

        void BuildInterface()
        {
            // A scene already open during a script reload can predate the camera field.
            if (!fieldCamera) fieldCamera = Camera.main;
            if (!fieldCamera)
            {
                fieldCamera = new GameObject("Board Camera").AddComponent<Camera>();
                fieldCamera.transform.SetParent(transform, false);
            }
            font = interfaceFont ? interfaceFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var ui = new GameObject("Paint Puzzle", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            ui.transform.SetParent(transform, false);
            canvas = ui.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            mask = new PaintMask();
            field = new PaintField(transform, fieldCamera, capsule, capsuleMaterial, water, painterStyle);
            root = Box(ui.transform, "Board", 0, 0, 0, 0);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            wipers = new WiperView(transform, wiperShader, iceShader, painterStyle);
            chips = Box(root, "Paint splashes", 0, 0, Board.Width, Board.Height).gameObject.AddComponent<PaintDrops>();
            chips.raycastTarget = false;
            chips.Project = Project;
            guide = Box(root, "First turn", 0, 0, Board.Width, Board.Height).gameObject.AddComponent<TurnGuide>();
            guide.raycastTarget = false;
            guide.Project = Project;
            var hand = Box(guide.transform, "Tap hand", 0, 0, 48, 48).gameObject.AddComponent<RawImage>();
            hand.texture = tapHand;
            hand.raycastTarget = false;
            hand.rectTransform.pivot = new Vector2(.414f, .91f); // Fingertip
            guide.Hand = hand;
            iceBadge = Shape(root, "Ice counter", 0, 0, 18, 18, 6, "163e63");
            iceBadge.Border = Hex("eafbff");
            iceCount = Label("", 0, 0, 18, 18, 14, "ffffff", TextAnchor.MiddleCenter, iceBadge.transform);

            hud = Box(ui.transform, "HUD", 0, 0, 320, 510);
            hud.anchorMin = hud.anchorMax = hud.pivot = Vector2.one * .5f;
            header = Box(hud, "Header", 0, 0, 320, 74);
            var tag = Shape(header, "Stage", 19, 12, 238, 33, 17, "fff7df");
            tag.Raised = true;
            stagePanel = tag.rectTransform;
            title = Label("", 6, -1, 72, 33, 14, "143e48", TextAnchor.MiddleCenter, tag.transform);
            var track = Shape(tag.transform, "Coverage", 81, 10, 105, 13, 7, "d9d8c6");
            track.Inset = true;
            progress = Shape(track.transform, "Paint", 0, 0, 0, 13, 7, "ffffff");
            progress.Gloss = true;
            percent = Label("", 187, -1, 51, 33, 14, "143e48", TextAnchor.MiddleCenter, tag.transform);
            pause = Button(header, "", 267, 9, 39, 39, () => ShowMenu(true));
            pause.name = "Pause";
            Shape(pause.transform, "Left bar", 13, 11, 4.3f, 16, 2.2f, "153e47");
            Shape(pause.transform, "Right bar", 21.7f, 11, 4.3f, 16, 2.2f, "153e47");
            stageName = Label("", 10, 49, 300, 21, 14, "164a51", TextAnchor.MiddleCenter, header);
            opening = stageName.gameObject.AddComponent<CanvasGroup>();
            combo = CreateComboBadge();

            var banner = Shape(hud, "Prompt", 15, -51, 290, 40, 20, "103e48ee");
            banner.Shadow = true;
            banner.rectTransform.anchorMin = banner.rectTransform.anchorMax = Vector2.zero;
            notice = banner.gameObject.AddComponent<CanvasGroup>();
            message = Label("", 8, -1, 274, 40, 13, "fff6df", TextAnchor.MiddleCenter, banner.transform);
            message.resizeTextForBestFit = true;
            message.resizeTextMinSize = 10;
            message.resizeTextMaxSize = 13;
            menu = Box(hud, "Pause menu", 0, 0, 232, 252);
            menu.anchorMin = menu.anchorMax = menu.pivot = Vector2.one * .5f;
            var dim = Shape(menu, "Scrim", 0, 0, 0, 0, 0, "002e4375");
            dim.raycastTarget = true;
            scrim = dim.rectTransform;
            scrim.anchorMin = scrim.anchorMax = scrim.pivot = Vector2.one * .5f;
            Shape(menu, "Panel", 0, 0, 232, 252, 26, "fff6de").Raised = true;
            Label("Duraklatıldı", 0, 14, 232, 32, 22, "143e48", TextAnchor.MiddleCenter, menu);
            menuTitle = Label("", 8, 45, 216, 20, 12, "466963", TextAnchor.MiddleCenter, menu);
            Button(menu, "Devam et", 18, 77, 196, 44, () => ShowMenu(false), "086a65", "ffffff");
            Button(menu, "İpucu", 18, 135, 92, 42, () =>
            {
                ShowMenu(false);
                Puzzle.Hint();
                guide.Highlight(Puzzle);
                ShowNotice(Puzzle.Message);
            }, "e0ebdd");
            Button(menu, "Baştan", 122, 135, 92, 42, () => Load(Puzzle.Level), "e0ebdd");
            var audioRow = Button(menu, "", 18, 192, 196, 42, () =>
            {
                Sound.Toggle();
                SyncSoundSwitch();
            });
            audioRow.name = "Sound";
            audioRow.Raised = false;
            audioRow.color = Color.clear;
            Label("Ses", 9, 0, 80, 42, 15, "143e48", TextAnchor.MiddleLeft, audioRow.transform);
            toggle = Shape(audioRow.transform, "Switch", 144, 9, 44, 24, 12, "08786c");
            knob = Shape(toggle.transform, "Knob", 23, 3, 18, 18, 9, "fffdf1").rectTransform;
            SyncSoundSwitch();
        }

        void SyncSoundSwitch()
        {
            toggle.color = Hex(Sound.Muted ? "74888a" : "08786c");
            knob.anchoredPosition = new Vector2(Sound.Muted ? 3 : 23, -3);
        }

        ComboBadge CreateComboBadge()
        {
            var pill = Shape(header, "Combo", 160, 62, 104, 23, 12, "103c3f");
            pill.Shadow = true;
            var rect = pill.rectTransform;
            rect.pivot = Vector2.one * .5f;
            var group = pill.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            Label("Kombo", 0, 0, 66, 23, 13, "fff8da", TextAnchor.MiddleCenter, rect);
            var badge = Shape(rect, "Multiplier", 64, 2, 38, 19, 10, "ffcf42");
            var multiplier = Label("", 0, 0, 38, 19, 14, "133c36", TextAnchor.MiddleCenter, badge.transform);
            return new ComboBadge { Rect = rect, Group = group, Multiplier = multiplier };
        }

        void FinishCutter(Board.Arm arm)
        {
            dirty = true;
            int count = Puzzle.ComboCount;
            Sound.Complete(count, Puzzle.Won);
            if (count >= 2)
            {
                if (count == 2 && arm.Removed - previousFinish.Removed < .29f)
                    chips.ComboBurst(previousFinish, count);
                chips.ComboBurst(arm, count);
                combo.Started = arm.Removed;
                combo.Multiplier.text = "×" + count;
                combo.Rect.gameObject.SetActive(true);
            }
            if (arm.stoppedByImpact) noticeUntil = 0;
            previousFinish = arm;
        }

        void RenderCombo(float now)
        {
            if (!combo.Rect.gameObject.activeSelf) return;
            float t = (now - combo.Started) / ComboLifetime;
            if (t >= 1)
            {
                combo.Rect.gameObject.SetActive(false);
                return;
            }
            float pop = Sin(PI * Clamp01(t * 4));
            float fade = SmoothStep(0, 1, (t - .52f) / .48f);
            combo.Group.alpha = 1 - fade;
            combo.Rect.localScale = Vector3.one * (.91f + .09f * pop - .08f * fade);
        }

        void ShowMenu(bool open)
        {
            ReleaseGrip();
            menu.gameObject.SetActive(open);
            header.gameObject.SetActive(!open);
            guide.gameObject.SetActive(!open);
            pause.gameObject.SetActive(!open && !Puzzle.Won);
        }
        void ShowNotice(string text)
        {
            message.text = text;
            noticeUntil = Time.unscaledTime + 3.6f;
            notice.alpha = 1;
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            Sound = gameObject.AddComponent<CarveSound>();
            Sound.PaintClip = paintSound;
            BuildInterface();
#if UNITY_EDITOR
            Load(Clamp(startLevel - 1, 0, (prototypeBoards ? PrototypeNames.Length : Campaign.Count) - 1));
#else
            Load(Clamp(PlayerPrefs.GetInt(SaveKey, 0), 0, Campaign.Count - 1));
#endif
        }

#if UNITY_EDITOR
        // Unity restores the scene objects on a script reload, but the board,
        // its callbacks and the GPU wrappers are managed objects lost on reload.
        int reloadLevel;
        bool rebuildAfterReload;

        void BeforeReload()
        {
            if (Puzzle == null) return;
            reloadLevel = Puzzle.Level;
            rebuildAfterReload = true;
            ReleaseViews();
            Destroy(canvas.gameObject);
        }

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
            if (!rebuildAfterReload) return;
            rebuildAfterReload = false;
            BuildInterface();
            Load(reloadLevel);
        }

        void OnDisable() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;

        [ContextMenu("Seçili bölümü yükle (Play Mode)")]
        void Preview()
        {
            if (Application.isPlaying)
                Load(Clamp(startLevel - 1, 0, (prototypeBoards ? PrototypeNames.Length : Campaign.Count) - 1));
        }
#endif
        public void Load(int level)
        {
            displayedPercent = -1;
            loadedAt = Time.unscaledTime;
            stagePanel.anchoredPosition = new Vector2(19,-12);
            shownProgress = 0;
            Sound.ResetSounds(); chips.Clear(); ReleaseGrip();
            displayedIce = 0;
            icePulseAt = float.NegativeInfinity;
#if UNITY_EDITOR
            Puzzle = new Board(level, prototypeBoards);
#else
            Puzzle = new Board(level);
#endif
            Puzzle.IsAreaCleared = arm =>
            {
                RefreshMask();
                return field.Covers(mask, arm);
            };
            Puzzle.Carved += (arm, a, b) => dirty = true;
            Puzzle.RailStroke += (arm, from, to) =>
            {
                mask.TrackStroke(Puzzle, arm, from, to);
                dirty = true;
            };
            Puzzle.Impact += (a, b, d) =>
            {
                Sound.OnImpact(Puzzle, a, b, d);
                chips.Spark(Puzzle.Contact);
            };
            Puzzle.ToothClick += Sound.Click;
            combo.Rect.gameObject.SetActive(false);
            previousFinish = null;
            Puzzle.Finished += FinishCutter;
            field.Build(Puzzle);
            wipers.SetPaint(field.Ink);
            progress.color = chips.Ink = field.Ink;
            Layout();
            ShowMenu(false);
            ShowNotice(Puzzle.Message);

            guide.Bind(Puzzle);
            title.text = (Puzzle.IsPrototype ? "Test " : "Bölüm ") + (level + 1);
            stageName.text = Puzzle.IsPrototype ? PrototypeNames[level] : Campaign.Get(level).Name;
            menuTitle.text = title.text + "  ·  " + stageName.text;
            dirty = true; Refresh(); Render();
        }

        void Refresh()
        {
            Board b = Puzzle;
            iceBadge.gameObject.SetActive(b.Frozen);
            if (b.Frozen)
            {
                if (displayedIce != b.IceRemaining)
                {
                    if (displayedIce > 0) icePulseAt = Time.unscaledTime;
                    displayedIce = b.IceRemaining;
                    iceCount.text = displayedIce.ToString();
                }
                PositionIceBadge();
            }
            if (guide.enabled) guide.Refresh(b);
            if (b.Won)
            {
                pause.gameObject.SetActive(false);
                stageName.text = "Tamamlandı!";
                stagePanel.anchoredPosition = new Vector2(41, -12);
                message.text = b.Level == Count - 1 ? "Başa dönmek için dokun" : "Devam etmek için dokun";
#if !UNITY_EDITOR
                PlayerPrefs.SetInt(SaveKey, (b.Level + 1) % Count);
                PlayerPrefs.Save();
#endif
            }
            else if (b.HitAt == Time.unscaledTime || b.IsPrototype || b.IceBrokenAt == Time.unscaledTime)
                ShowNotice(b.Message);
        }

        void RefreshMask()
        {
            if (!dirty) return;
            mask.Rasterize(Puzzle);
            field.NeedsSync = true;
            dirty = false;
        }

        void Render()
        {
            var b = Puzzle; float now = Time.unscaledTime;
            RenderCombo(now);
            if (b.Frozen)
            {
                float pulse = Sin(PI * Clamp01((now - icePulseAt) / .25f));
                iceBadge.rectTransform.localScale = Vector3.one * (1 + .19f * pulse);
            }
            if (dirty || field.NeedsSync)
            {
                RefreshMask();
                Sound.Paint(field.Apply(mask));
                int value = b.Won ? 100 : Min(99, FloorToInt(100f * Painted / Max(1, TileCount)));
                if (displayedPercent != value)
                {
                    displayedPercent = value;
                    percent.text = value + "%";
                    progress.enabled = value > 0;
                }
            }
            float elapsed = b.Won ? now - b.CompletedAt : 0;
            if (shownProgress != displayedPercent)
            {
                shownProgress = MoveTowards(shownProgress, displayedPercent, Time.unscaledDeltaTime * 155);
                progress.rectTransform.sizeDelta = new Vector2(1.05f * shownProgress, 13);
            }
            opening.alpha = combo.Rect.gameObject.activeSelf ? 0 : b.Won
                ? SmoothStep(0, 1, (elapsed - .85f) / .22f)
                : b.InMotion || b.Progress > 0 ? 0 : 1 - SmoothStep(0, 1, (now - loadedAt - 1) / .42f);
            notice.alpha = b.Won ? SmoothStep(0, 1, (elapsed - (b.IsBunny ? 1.12f : .78f)) / .28f) : Clamp01((noticeUntil - now) * 3);
            bool flash = b.Hit != -3 && now - b.HitAt < .43f;
            wipers.Render(b, now, flash, wiperScale, chainScale);
        }

        Vector2 Local(Vector2 screenPoint)
        {
            return field.BoardPoint(screenPoint.x / screen.x, screenPoint.y / screen.y);
        }
        void ReleaseGrip()
        {
            pointer = -1;
            grip = Grip.None;
        }

        Vector2 TapPoint(Vector2 screenPoint)
        {
            if (Puzzle.IsPrototype) return Local(screenPoint);
            var ray = fieldCamera.ViewportPointToRay(new Vector3(screenPoint.x / screen.x, screenPoint.y / screen.y, 0));
            Vector2 p = wipers.TouchPoint(ray);
            // Keep the outer roller edges tappable below the raised housing.
            return Puzzle.Pick(p, includeFrozen: true) >= 0 ? p : Local(screenPoint);
        }

        void PressScreen(Vector2 screenPoint)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(pause.rectTransform, screenPoint))
                Press(TapPoint(screenPoint));
        }

        public void Press(Vector2 p)
        {
            if (menu.gameObject.activeSelf || Puzzle.Won || p.x < 0 || p.y < 0 || p.x > Board.Width || p.y > Puzzle.PlayHeight) return;
            ReleaseGrip();
            var main = Puzzle.Arms[0];
            Vector2 offset = p - main.Origin;
            int id = Puzzle.Pick(p, includeFrozen: true);
            if (Puzzle.HasRing && Abs(offset.magnitude - Board.RingRadius) < 14 &&
                Abs(Mathf.DeltaAngle(main.Angle * Rad2Deg, Atan2(offset.y, offset.x) * Rad2Deg)) > 12)
            {
                id = 0; grip = Grip.Ring;
                gripOffset = Atan2(offset.y, offset.x);
            }
            if (Puzzle.OnTrack && offset.magnitude < 16)
            {
                id = 0; grip = Grip.Screw;
                gripOffset = offset.x;
            }
            if (id < 0) return;
            if (!Puzzle.CanMove(id))
            {
                ReleaseGrip();
                Puzzle.Message = Puzzle.Frozen ? Puzzle.IceHint : Puzzle.Instruction;
                Sound.Click();
                ShowNotice(Puzzle.Message);
                Refresh();
                return;
            }
            if (grip == Grip.None)
            {
                if (!Puzzle.Tap(id)) return;
            }
            else if (Puzzle.Arms[id].Moving) { ReleaseGrip(); return; }
            else
            {
                Puzzle.Selected = Puzzle.Meter = id;
                Puzzle.Hit = -3;
            }
            if (!Puzzle.IsPrototype) noticeUntil = 0;

            Puzzle.Message = grip == Grip.Ring ? "Halkayı çevirerek kola yer aç." : Puzzle.Instruction;
            Refresh();
        }
        public void Slide(Vector2 p)
        {
            if (grip == Grip.None || Puzzle.Arms[0].Moving) return;
            if (grip == Grip.Screw)
            {
                var arm = Puzzle.Arms[0];
                float x = arm.Origin.x;
                Puzzle.SlidePivot(p.x - gripOffset);
                if (FloorToInt(x / 12) != FloorToInt(arm.Origin.x / 12)) Sound.Click();
                Refresh(); return;
            }
            if (grip == Grip.Ring)
            {
                Vector2 v = p - Puzzle.Arms[0].Origin;
                if (v.magnitude < 10) return;
                float a = Atan2(v.y, v.x);
                float previous = Puzzle.RingAngle;
                Puzzle.TurnRing(DeltaAngle(gripOffset * Rad2Deg, a * Rad2Deg) * Deg2Rad);
                gripOffset = a;
                if (FloorToInt(previous * 4) != FloorToInt(Puzzle.RingAngle * 4)) Sound.Click();
                Refresh(); return;
            }
        }
        void DriveTurn()
        {
            bool frozen = Puzzle.Frozen;
            bool open = Puzzle.GateOpen, flying = Puzzle.Flying;
            Puzzle.AdvanceTurn(Min(.05f, Time.unscaledDeltaTime), Time.unscaledTime);
            if (!flying && Puzzle.Flying) Sound.Key();
            if (open != Puzzle.GateOpen)
            {
                Sound.Gate(Puzzle.GateOpen);
                chips.Spark(Puzzle.PrototypeIndex == 9 ? new Vector2(160, 155) : Board.Button);
            }
            if (frozen && !Puzzle.Frozen) Sound.BreakIce();
            Refresh();
        }
        void Update()
        {
            if (screen.x != Screen.width || screen.y != Screen.height || safe != Screen.safeArea ||
                cameraTilt != fittedTilt) Layout();
            if (Puzzle.Won)
            {
                bool tap = Input.touchCount > 0 ? Input.GetTouch(0).phase == TouchPhase.Began : Input.GetMouseButtonDown(0);
                if (Time.unscaledTime - Puzzle.CompletedAt >= (Puzzle.IsBunny ? 1.4f : ContinueAfter) && (tap || Input.GetKeyDown(KeyCode.Return)))
                    Load((Puzzle.Level + 1) % Count);
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) ShowMenu(!menu.gameObject.activeSelf);
            if (menu.gameObject.activeSelf) return;
            if (Puzzle.Tick(Time.unscaledTime))
            {
                chips.Spark(Puzzle.Arms[1].Origin);
                Sound.Gate(true); Refresh();
            }
            if (Puzzle.InMotion) DriveTurn();
            if (Puzzle.Won) return;
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    if (t.phase == TouchPhase.Began && pointer < 0)
                    {
                        PressScreen(t.position);
                        if (grip != Grip.None) pointer = t.fingerId;
                    }
                    if (t.fingerId != pointer) continue;
                    if (t.phase == TouchPhase.Moved) Slide(Local(t.position));
                    if (t.phase == TouchPhase.Canceled || t.phase == TouchPhase.Ended) ReleaseGrip();
                }
            }
            else
            {
                if (pointer >= 0) ReleaseGrip();
                if (Input.GetMouseButtonDown(0)) PressScreen(Input.mousePosition);
                else if (grip != Grip.None && Input.GetMouseButton(0)) Slide(Local(Input.mousePosition));
                if (Input.GetMouseButtonUp(0)) ReleaseGrip();
            }
            if (grip != Grip.None) return;
            if (Input.GetKeyDown(KeyCode.Space))
            {
                Puzzle.Selected = Puzzle.NextAvailable(Puzzle.Selected);
                Puzzle.Meter = Puzzle.Selected; Refresh();
            }
            int direction = Input.GetKeyDown(KeyCode.RightArrow) ? 1 : Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : 0;
            if (direction != 0 || Input.GetKeyDown(KeyCode.Return))
            {
                if (direction != 0 && Input.GetKey(KeyCode.LeftShift) && Puzzle.HasRing) Puzzle.TurnRing(direction * 5 * Deg2Rad);
                else if (direction != 0 && Input.GetKey(KeyCode.LeftShift) && Puzzle.OnTrack) Puzzle.SlidePivot(Puzzle.Arms[0].Origin.x + direction * 4);
                else if (!Puzzle.Tap(Puzzle.Selected)) return;
                Refresh();
            }
        }
        void LateUpdate()
        {
            Render();
            Sound.Brush(Puzzle.InMotion && !Puzzle.Won && !menu.gameObject.activeSelf);
            field.Animate();
            field.Draw();
        }
        void OnApplicationFocus(bool focus) { if (!focus) ReleaseGrip(); }
        void ReleaseViews() { wipers?.Dispose(); mask?.Dispose(); field?.Dispose(); }
        void OnDestroy() => ReleaseViews();
    }
}
