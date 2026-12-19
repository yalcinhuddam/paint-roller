namespace RotateCarve
{
    // Portrait board coordinates, measured from the top left. Every load gets fresh arms.
    public static class Campaign
    {
        public sealed class Stage
        {
            public readonly string Name, Prompt;
            public readonly int Ice;
            public bool IsBunny { get; private set; }

            internal Stage Bunny()
            {
                IsBunny = true;
                return this;
            }
            public int IceGoal { get; private set; }
            readonly (int x, int y, int radius, int degrees)[] layout;
            readonly (int index, int blades) group;
            readonly int[] directions;
            (int near, int far, int length) tether;

            internal Stage ThawAfter(int completions)
            {
                if (Ice < 0 || completions < 1 || completions >= layout.Length)
                    throw new System.ArgumentOutOfRangeException(nameof(completions));
                IceGoal = completions;
                return this;
            }

            // Zero-based indices. Positive angles turn clockwise on the portrait board.
            internal Stage OneWay(int index)
            {
                directions[index] = 1;
                return this;
            }

            internal Stage Link(int near, int far, int length)
            {
                if (near == far || near < 0 || far < 0 || near >= layout.Length || far >= layout.Length || length <= 0)
                    throw new System.ArgumentOutOfRangeException();
                tether = (near, far, length);
                return this;
            }

            internal Board.Tether CreateChain(Board.Arm[] arms) => tether.length == 0 ? null :
                new Board.Tether(arms[tether.near], arms[tether.far], tether.length);

            public Stage(string name, string prompt, int ice,
                params (int x, int y, int radius, int degrees)[] layout)
                : this(name, prompt, ice, (-1, 1), layout) { }

            public Stage(string name, string prompt, int ice, (int index, int blades) group,
                params (int x, int y, int radius, int degrees)[] layout)
            {
                this.group = group;
                Name = name;
                Prompt = prompt;
                Ice = ice;
                IceGoal = ice < 0 ? 0 : 1;
                this.layout = layout;
                directions = new int[layout.Length];
            }

            public Board.Arm[] CreateArms()
            {
                var arms = new Board.Arm[layout.Length];
                for (int i = 0; i < arms.Length; i++)
                {
                    var p = layout[i];
                    arms[i] = new Board.Arm(p.x, p.y, p.radius, p.degrees, i == group.index ? group.blades : 1, directions[i]);
                }
                return arms;
            }
        }

        static readonly Stage[] stages =
        {
            new("İki büyük daire", "Ruloya dokun. Daireyi boyayınca kaybolur.", -1,
                (160,206,147,45), (160,515,147,-135)),
            new("Küçük ada", "Birden fazla ruloyu aynı anda çalıştır.", -1,
                (139,202,132,35), (261,353,48,-148), (158,539,151,-37)),
            new("İlk temas", "Çarpan kol geri seker. Önce dıştakilere dokun.", -1,
                (160,185,137,130), (96,359,89,175), (224,359,89,-180),
                (160,533,137,-95)),
            new("Geri sekme", "Çarpıp durunca tekrar dokun. Ters yönde döner.", -1,
                (86,131,77,75), (232,129,75,150), (158,298,149,-65),
                (84,461,75,-95), (232,456,75,-175), (101,574,92,100),
                (219,578,88,-100)),
            new("İkili kol", "İki uç birlikte döner. İkisine de yol aç.", -1, (index: 4, blades: 2),
                (102,157,92,30), (221,156,91,-145), (90,287,80,-65),
                (241,274,71,-100), (161,441,151,-50), (88,607,78,-165),
                (237,610,75,-165)),
            new("Beşli döngü", "Bir kol takılırsa komşusuna dokun.", -1,
                (99,154,91,0), (223,141,78,115), (82,274,74,-65),
                (237,239,64,45), (181,357,111,-110), (83,441,75,40),
                (235,478,66,60), (100,573,92,-140), (225,589,76,-165)),
            new("Önce yer aç", "Komşu kollara sırayla dokunarak yol aç.", -1,
                (160,169,153,90), (83,341,76,120), (237,329,76,-115),
                (83,453,76,-25), (226,440,87,-80), (86,565,79,30),
                (226,557,87,-180)),
            new("Buz ve üç kol", "Buzu kır. Üç kol birlikte döner.", 0, (index: 4, blades: 3),
                (99,142,85,-45), (209,147,90,55), (89,279,75,-175),
                (237,257,62,130), (181,353,93,-25), (87,436,73,-65),
                (235,451,64,125), (103,554,89,-95), (214,558,85,-55)),
            new Stage("Dört düğüm", "Üç kolu bitir, sonra buzu aş.", 5,
                (92,126,76,130), (228,126,76,50), (87,222,73,-35),
                (233,222,73,150), (93,316,75,65), (227,316,75,120),
                (93,410,75,55), (227,410,75,-40), (87,504,73,95),
                (233,504,73,75), (92,600,76,-65), (228,600,76,-150)).ThawAfter(3),
            new Stage("Dörtlü kol", "Altta iki kol bitir. Dörtlüye yer aç.", 2, (index: 2, blades: 4),
                (89,142,82,-40), (231,142,82,75), (160,302,148,-26),
                (102,458,94,-24), (218,458,94,45), (160,569,106,-116)).ThawAfter(2),
            new("Karşı akış", "İkili kol için üst geçidi aç.", -1, (index: 2, blades: 2),
                (92,162,59,-5), (206,184,81,55), (140,302,107,-80),
                (180,424,107,50), (121,538,88,-95), (235,574,52,-155)),
            new Stage("Dar köşe", "Üç kol bitir. Buzlu köşeyi aç.", 4,
                (104,170,97,-40), (223,153,80,105), (78,309,71,90),
                (229,295,74,20), (179,376,69,-55), (81,457,74,100),
                (233,451,70,55), (87,600,80,-65), (206,583,97,-115)).ThawAfter(3),
            new Stage("Çifte çıkış", "İki kolu bitir, üçlü kolu çöz.", 2, (index: 2, blades: 3),
                (116,198,82,40), (236,172,56,145), (177,320,115,80),
                (108,438,74,145), (240,445,52,-65), (107,574,73,30),
                (210,565,82,-70)).ThawAfter(2),
            new("Çapraz geçiş", "Geçitleri açmak için çiftleri sırayla çöz.", -1,
                (74,143,66,160), (161,125,48,0), (245,141,63,145),
                (142,234,59,-145), (233,265,75,-150), (69,273,61,85),
                (156,353,49,-65), (245,397,63,-70), (73,379,65,-45),
                (174,467,57,85), (240,530,68,-100), (82,492,74,35),
                (96,604,88,-150), (240,624,68,10)),
            new Stage("Buzlu merkez", "Dört kol bitir. Merkezdeki buzu kır.", 4, (index: 4, blades: 4),
                (101,142,84,90), (222,147,89,100), (82,246,65,-190),
                (231,291,80,-35), (134,347,91,-45), (99,456,82,90),
                (245,443,66,35), (102,576,85,-5), (228,578,83,120)).ThawAfter(4),
            new Stage("Okun izi", "Oklar ruloların dönüş yönünü gösterir.", -1,
                (160,204,150,25), (160,517,150,-155))
                .OneWay(0).OneWay(1),
            new Stage("Arkadaki kol", "Ortadaki okun yolunu iki uçtan aç.", -1,
                (105,150,82,-65), (212,153,85,135), (160,350,137,-110),
                (104,550,81,-90), (211,545,86,-85))
                .OneWay(2),
            new Stage("Tek geçit", "Oklu kola yer açmak için komşusuna dokun.", -1,
                (101,150,90,-68), (220,149,89,170), (94,285,83,0),
                (227,287,82,-70), (94,431,83,45), (218,424,91,105),
                (102,580,91,-125), (216,578,93,-70))
                .OneWay(0).OneWay(6),
            new Stage("Büyük yaylar", "Büyük kolların yolunu sırayla aç.", -1,
                (160,197,151,112), (55,336,48,120), (265,383,48,140),
                (160,522,151,-40))
                .OneWay(0).OneWay(3),
            new Stage("Buzlu dönüş", "Üç kol bitir. Okların yönüne dikkat et.", 4,
                (107,144,91,-138), (224,142,89,-155), (97,276,81,-10),
                (232,280,81,-120), (99,398,83,-110), (226,420,87,80),
                (72,500,56,70), (214,563,99,-130), (82,596,66,-140))
                .OneWay(0).OneWay(7).ThawAfter(3),
            new("Serbest tur", "En geniş yaydan başlayabilirsin.", -1, (index: 3, blades: 2),
                (156,226,145,-170), (78,379,67,115), (230,378,71,160),
                (156,531,145,-170)),
            new Stage("Önce dış halka", "İki kolu bitir. İkiliye yer aç.", 3, (index: 4, blades: 2),
                (99,162,91,-20), (211,158,87,95), (81,278,73,95),
                (230,276,68,115), (153,430,145,-105), (80,594,72,-25),
                (221,589,77,-30))
                .OneWay(0).ThawAfter(2),
            new Stage("Merkezden kenara", "Dört kol bitir. Buzdaki oku serbest bırak.", 4,
                (97,134,81,130), (216,149,96,35), (80,249,64,-70),
                (233,279,79,-125), (138,363,105,135), (81,476,65,130),
                (235,444,77,60), (98,578,82,155), (220,568,92,-130))
                .OneWay(4).ThawAfter(4),
            new Stage("İki çift", "Oklu kolları açmak için komşularına dokun.", -1,
                (99,179,87,25), (209,178,86,60), (94,321,82,-15),
                (219,311,76,125), (95,451,83,95), (215,446,80,120),
                (98,587,86,-75), (211,589,84,-85))
                .OneWay(3).OneWay(6),
            new Stage("Üç ok", "Üç okun yolunu sırayla aç.", -1,
                (95,107,82,5), (221,114,89,100), (84,220,71,-140),
                (232,225,81,-180), (93,331,80,85), (233,343,77,80),
                (98,456,85,-140), (223,456,87,-140), (75,571,62,162),
                (246,570,64,-180), (159,586,48,20))
                .OneWay(0).OneWay(5).OneWay(8),
            new Stage("İlk zincir", "Üst kolu tamamla. Zincir kopacak.", -1,
                (159,204,147,-35), (160,513,148,-103))
                .Link(0, 1, 212),
            new Stage("Biraz yaklaş", "Zincir gerilirse diğer ucuna dokun.", -1,
                (91,163,83,-20), (228,166,79,120), (158,358,149,-55),
                (98,545,90,-90), (208,594,99,-95))
                .Link(0, 1, 126),
            new Stage("Kısa mesafe", "Önce zinciri gevşetecek kolu bul.", -1,
                (103,136,94,-30), (218,128,88,80), (89,287,80,20),
                (228,292,78,-130), (97,417,88,-65), (216,421,90,170),
                (94,564,85,-20), (219,562,87,125))
                .Link(2, 3, 125),
            new Stage("Yol kenarı", "Üst yayı aç. Sonra zincirli kollara dokun.", -1,
                (159,176,148,115), (85,370,74,-15), (222,387,85,125),
                (107,539,96,-15), (224,552,83,115))
                .Link(1, 2, 122),
            new Stage("Dar yay", "Zincirli kollara yer açarak ilerle.", -1,
                (89,163,80,60), (227,164,81,-155), (89,270,80,-150),
                (229,271,79,-85), (91,375,81,25), (229,379,79,-130),
                (92,489,83,120), (228,489,80,-180), (94,611,85,15),
                (224,612,84,-85))
                .Link(4, 5, 124),
            new Stage("Tavşan", "Kulaklardan başla. Rulolarla resmi tamamla.", -1,
                (81,114,75,-108), (239,114,75,-72), (160,300,154,168),
                (74,630,68,120), (246,630,68,60), (160,530,133,-6))
                .Bunny()
        };

        // Zero-based indices of the first full turn shown in the tutorial.
        public static int GuideArm(int level) => level switch
        {
            0 or 1 or 2 => 0,
            3 => 5,
            7 => 7,
            15 or 25 => 0,
            _ => -1
        };

        // One-based cutter IDs, in the order they can be used to open a path
        // when no cutter has a clear sweep. Other taps remain unrestricted.
        internal static int[] OpeningTaps(int level) => (level + 1) switch
        {
            4 => new[] { 3 },
            5 => new[] { 2 },
            7 => new[] { 7, 4, 3 },
            8 => new[] { 4, 9 },
            9 => new[] { 11, 8, 3 },
            12 => new[] { 8 },
            13 => new[] { 5 },
            14 => new[] { 11 },
            15 => new[] { 6 },
            18 => new[] { 6 },
            19 => new[] { 3 },
            22 => new[] { 5 },
            23 => new[] { 3 },
            24 => new[] { 8, 5 },
            25 => new[] { 11 },
            27 => new[] { 1, 2 },
            29 => new[] { 4, 2, 3 },
            30 => new[] { 10 },
            _ => System.Array.Empty<int>()
        };

        public static int Count => stages.Length;
        public static Stage Get(int index) => stages[index];
    }
}
