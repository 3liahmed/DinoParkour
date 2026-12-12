using System.Collections.Generic;
using UnityEngine;

namespace DinoParkour
{
    /// <summary>
    /// Generates every sprite / texture of the game in code (pixel art), so no image files are needed.
    /// </summary>
    public static class Pix
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static Material spriteMat;
        static bool matChecked;

        // ------------------------------------------------------------------ basics
        public static Material SpriteMaterial
        {
            get
            {
                if (!matChecked)
                {
                    matChecked = true;
                    var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                    if (sh == null) sh = Shader.Find("Sprites/Default");
                    if (sh != null) spriteMat = new Material(sh);
                }
                return spriteMat;
            }
        }

        public static SpriteRenderer AddSR(GameObject go, Sprite s, int order)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            if (SpriteMaterial != null) sr.sharedMaterial = SpriteMaterial;
            return sr;
        }

        public static SpriteRenderer AddTiled(GameObject go, Sprite s, int order, Vector2 size)
        {
            var sr = AddSR(go, s, order);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = size;
            return sr;
        }

        public static Texture2D NewTex(int w, int h, bool smooth)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        public static Sprite Make(Texture2D t, float ppu, Vector2 pivot)
        {
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, ppu, 0, SpriteMeshType.FullRect);
        }

        static Sprite Cached(string key, System.Func<Sprite> make)
        {
            Sprite s;
            if (!cache.TryGetValue(key, out s) || s == null)
            {
                s = make();
                cache[key] = s;
            }
            return s;
        }

        static Color32 Clear { get { return new Color32(0, 0, 0, 0); } }

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + s * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }

        static Color Shade(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, c.a); }

        /// <summary>Builds a texture from a text map. Row 0 is the TOP row. '.' = transparent.</summary>
        public static Texture2D FromMap(string[] rows, Dictionary<char, Color32> pal)
        {
            int h = rows.Length, w = 0;
            foreach (var r in rows) w = Mathf.Max(w, r.Length);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                string row = rows[h - 1 - y];
                for (int x = 0; x < w; x++)
                {
                    char c = x < row.Length ? row[x] : '.';
                    Color32 col;
                    px[y * w + x] = (c != '.' && pal.TryGetValue(c, out col)) ? col : Clear;
                }
            }
            var t = NewTex(w, h, false);
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        // ------------------------------------------------------------------ player
        static readonly string[] Head =
        {
            "....HHHHH...",
            "...HHHHHHH..",
            "...HHSSSSS..",
            "...HSSSSKS..",
            "...HSSSSSS..",
            "....SSSSS...",
        };

        static readonly string[] BodyIdle =
        {
            ".....TTT....",
            "....TTTTT...",
            "...TTTTTTT..",
            "...S.TTT.S..",
            "...S.TTT.S..",
            ".....PPP....",
            "....PP.PP...",
            "....PP.PP...",
            "....PP.PP...",
            "...BBB.BBB..",
        };

        static readonly string[] BodyRun1 =
        {
            ".....TTT....",
            "....TTTTTS..",
            "..STTTTTT...",
            ".....TTT....",
            ".....TTT....",
            ".....PPPP...",
            "....PP..PP..",
            "...PP....PP.",
            "..PP.....BB.",
            "..BB........",
        };

        static readonly string[] BodyRun2 =
        {
            ".....TTT....",
            "....TTTT....",
            "....TTTTS...",
            "....STTT....",
            ".....TTT....",
            ".....PPP....",
            ".....PPP....",
            "....PP.P....",
            "....PP.PP...",
            "...BBB.BB...",
        };

        static readonly string[] BodyJump =
        {
            "..S..TTT..S.",
            "..STTTTTTTS.",
            "....TTTTT...",
            ".....TTT....",
            ".....TTT....",
            ".....PPP....",
            "....PP.PP...",
            "...PP...PP..",
            "...BB....BB.",
            "............",
        };

        static Dictionary<char, Color32> PlayerPal()
        {
            return new Dictionary<char, Color32>
            {
                { 'H', new Color(0.25f, 0.15f, 0.08f) },
                { 'S', new Color(1f, 0.80f, 0.62f) },
                { 'K', new Color(0.08f, 0.08f, 0.10f) },
                { 'T', new Color(0.18f, 0.50f, 0.96f) },
                { 'P', new Color(0.20f, 0.22f, 0.36f) },
                { 'B', new Color(0.92f, 0.25f, 0.20f) },
            };
        }

        static string[] Join(string[] a, string[] b)
        {
            var r = new string[a.Length + b.Length];
            a.CopyTo(r, 0);
            b.CopyTo(r, a.Length);
            return r;
        }

        /// <summary>0 idle, 1 run1, 2 run2, 3 jump. Pivot at the feet.</summary>
        public static Sprite[] PlayerFrames()
        {
            var bodies = new[] { BodyIdle, BodyRun1, BodyRun2, BodyJump };
            var res = new Sprite[4];
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                res[i] = Cached("player" + k, () => Make(FromMap(Join(Head, bodies[k]), PlayerPal()), 10f, new Vector2(0.5f, 0f)));
            }
            return res;
        }

        // ------------------------------------------------------------------ dinosaur (22 x 18, faces right)
        static readonly string[] DinoTop =
        {
            "............GGGGGGGG..",
            "...........GGGGGGGGGG.",
            "...........GGWKGGGGGG.",
            "...........GGGGGGGGGG.",
            "...........GGGGGGGGGG.",
        };

        static readonly string[] DinoMouthClosed =
        {
            "...........GGGGGMMMMM.",
            "...........GGGGGWGWG..",
            "...........GGGGGGGG...",
        };

        static readonly string[] DinoMouthOpen =
        {
            "...........GGGGGWWWWW.",
            "...........GGGRRRRR...",
            "...........GGGGWWWW...",
        };

        static readonly string[] DinoBody =
        {
            "G.........GGGGGG......",
            "GG.......GGGDGGG......",
            "GGG....GGGDGGGGGGG....",
            "GGGGGDGGGGGLLLGG.G....",
            ".GGGGGGDGGGLLLLG......",
            "..GGGGGGGGGLLLG.......",
            "...GGGGGGGGGGG........",
        };

        static readonly string[] DinoLegsA =
        {
            "....GGG...GG..........",
            "....GG.....GG.........",
            "....GGG....GGG........",
        };

        static readonly string[] DinoLegsB =
        {
            ".....GGGGG............",
            "....GG..GG............",
            "...GGG...GGG..........",
        };

        static Dictionary<char, Color32> DinoPal()
        {
            return new Dictionary<char, Color32>
            {
                { 'G', new Color(0.82f, 0.14f, 0.12f) },   // red T-Rex
                { 'D', new Color(0.52f, 0.06f, 0.07f) },
                { 'L', new Color(1f, 0.74f, 0.48f) },
                { 'W', new Color(1f, 1f, 1f) },
                { 'K', new Color(0.05f, 0.05f, 0.05f) },
                { 'M', new Color(0.28f, 0.02f, 0.04f) },
                { 'R', new Color(0.30f, 0.0f, 0.06f) },
            };
        }

        /// <summary>0 run A, 1 run B, 2 chomp/roar. Pivot at the feet.</summary>
        public static Sprite[] DinoFrames()
        {
            return new[]
            {
                Cached("dino0", () => Make(FromMap(Join(Join(Join(DinoTop, DinoMouthClosed), DinoBody), DinoLegsA), DinoPal()), 7f, new Vector2(0.5f, 0f))),
                Cached("dino1", () => Make(FromMap(Join(Join(Join(DinoTop, DinoMouthClosed), DinoBody), DinoLegsB), DinoPal()), 7f, new Vector2(0.5f, 0f))),
                Cached("dino2", () => Make(FromMap(Join(Join(Join(DinoTop, DinoMouthOpen), DinoBody), DinoLegsA), DinoPal()), 7f, new Vector2(0.5f, 0f))),
            };
        }

        // ------------------------------------------------------------------ blood drop
        static readonly string[] DropMap =
        {
            "...R...",
            "..RRR..",
            "..RRR..",
            ".RRRRR.",
            ".RWRRR.",
            "RRWRRRR",
            "RRRRRRD",
            ".RRRRD.",
            "..DDD..",
        };

        public static Texture2D DropTexture(bool empty)
        {
            var pal = empty
                ? new Dictionary<char, Color32> { { 'R', new Color(0.22f, 0.16f, 0.17f) }, { 'W', new Color(0.32f, 0.26f, 0.27f) }, { 'D', new Color(0.15f, 0.10f, 0.11f) } }
                : new Dictionary<char, Color32> { { 'R', new Color(0.86f, 0.06f, 0.12f) }, { 'W', new Color(1f, 0.62f, 0.62f) }, { 'D', new Color(0.55f, 0.02f, 0.06f) } };
            return FromMap(DropMap, pal);
        }

        public static Sprite DropSprite()
        {
            return Cached("drop", () => Make(DropTexture(false), 14f, new Vector2(0.5f, 0.5f)));
        }

        public static Sprite Square()
        {
            return Cached("square", () =>
            {
                var t = NewTex(2, 2, false);
                t.SetPixels32(new Color32[] { Color.white, Color.white, Color.white, Color.white });
                t.Apply();
                return Make(t, 16f, new Vector2(0.5f, 0.5f));
            });
        }

        /// <summary>1x1 unit white sprite (for tinted rectangles).</summary>
        public static Sprite WhiteUnit()
        {
            return Cached("whiteunit", () =>
            {
                var t = NewTex(4, 4, false);
                var px = new Color32[16];
                for (int i = 0; i < 16; i++) px[i] = Color.white;
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 4f, new Vector2(0.5f, 0.5f));
            });
        }

        // ------------------------------------------------------------------ terrain
        public static Sprite GroundBody(Theme th)
        {
            return Cached("gbody" + th.Index, () =>
            {
                var t = NewTex(16, 16, false);
                var px = new Color32[256];
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        float n = Hash(x, y, 7);
                        Color c = th.Body;
                        if (n > 0.86f) c = th.BodyDark;
                        else if (n < 0.08f) c = Shade(th.Body, 1.15f);
                        // brick-ish lines every 8 px
                        if (y % 8 == 0 || (x == ((y / 8) % 2 == 0 ? 3 : 11))) c = Shade(c, 0.86f);
                        px[y * 16 + x] = c;
                    }
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 16f, new Vector2(0.5f, 0.5f));
            });
        }

        /// <summary>Grass / sand / snow strip that sits on top of platforms (16 x 8).</summary>
        public static Sprite GroundTop(Theme th)
        {
            return Cached("gtop" + th.Index, () =>
            {
                var t = NewTex(16, 8, false);
                var px = new Color32[128];
                for (int x = 0; x < 16; x++)
                {
                    int depth = 4 + (int)(Hash(x, 0, 3) * 3f);          // how far the grass hangs down
                    bool blade = Hash(x, 1, 5) > 0.55f;                     // little blade above surface
                    for (int y = 0; y < 8; y++)
                    {
                        int fromTop = 7 - y;
                        Color32 c = Clear;
                        if (fromTop == 0) { if (blade) c = th.Top; }
                        else if (fromTop <= depth)
                        {
                            c = fromTop == 1 ? (Color32)Shade(th.Top, 1.12f) : (fromTop >= depth ? (Color32)th.TopDark : (Color32)th.Top);
                        }
                        px[y * 16 + x] = c;
                    }
                }
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 16f, new Vector2(0.5f, 0.5f));
            });
        }

        public static Sprite Metal()
        {
            return Cached("metal", () =>
            {
                var t = NewTex(16, 8, false);
                var px = new Color32[128];
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        Color c = new Color(0.55f, 0.60f, 0.68f);
                        if (y == 7) c = new Color(0.80f, 0.85f, 0.92f);
                        if (y == 0) c = new Color(0.30f, 0.33f, 0.40f);
                        if (x == 0 || x == 15) c = new Color(0.38f, 0.42f, 0.50f);
                        if ((x == 3 || x == 12) && y == 4) c = new Color(0.25f, 0.27f, 0.32f);
                        if (y >= 2 && y <= 5 && x >= 6 && x <= 9) c = new Color(1f, 0.78f, 0.20f);
                        px[y * 16 + x] = c;
                    }
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 16f, new Vector2(0.5f, 0.5f));
            });
        }

        public static Sprite CrumbleTile()
        {
            return Cached("crumble", () =>
            {
                var t = NewTex(16, 8, false);
                var px = new Color32[128];
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        Color c = new Color(0.72f, 0.55f, 0.36f);
                        if (y == 7) c = new Color(0.86f, 0.70f, 0.48f);
                        if (y == 0) c = new Color(0.45f, 0.32f, 0.20f);
                        bool crack = (x == 5 && y > 2) || (x == 6 && y <= 2) || (x == 12 && y < 5) || (x == 11 && y >= 5) || (y == 3 && x > 6 && x < 11);
                        if (crack) c = new Color(0.32f, 0.22f, 0.13f);
                        px[y * 16 + x] = c;
                    }
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 16f, new Vector2(0.5f, 0.5f));
            });
        }

        public static Sprite SpikeTile()
        {
            return Cached("spike", () =>
            {
                var t = NewTex(16, 8, false);
                var px = new Color32[128];
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        float local = (x % 8) + 0.5f;
                        float halfW = (8 - y) * 0.5f;   // wide at bottom
                        float dx = local - 4f;
                        Color32 c = Clear;
                        if (Mathf.Abs(dx) <= halfW)
                        {
                            c = dx < 0 ? new Color(0.92f, 0.92f, 0.96f) : new Color(0.62f, 0.64f, 0.72f);
                            if (y >= 6) c = new Color(0.85f, 0.15f, 0.18f); // bloody tips
                        }
                        px[y * 16 + x] = c;
                    }
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 16f, new Vector2(0.5f, 0.5f));
            });
        }

        public static Sprite SawSprite()
        {
            return Cached("saw", () =>
            {
                const int S = 24;
                var t = NewTex(S, S, false);
                var px = new Color32[S * S];
                Vector2 c0 = new Vector2(S / 2f, S / 2f);
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        Vector2 d = new Vector2(x + 0.5f, y + 0.5f) - c0;
                        float r = d.magnitude;
                        float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 360f;
                        float tooth = (ang % 30f) / 30f;           // sawtooth
                        float outer = 8.5f + tooth * 3.2f;
                        Color32 c = Clear;
                        if (r < outer) c = new Color(0.70f, 0.72f, 0.78f);
                        if (r < 8f) c = new Color(0.52f, 0.55f, 0.62f);
                        if (r < 6.5f && r > 5.5f) c = new Color(0.40f, 0.42f, 0.48f);
                        if (r < 2.2f) c = new Color(0.20f, 0.20f, 0.24f);
                        if (r >= 8f && r < outer && tooth > 0.85f) c = new Color(0.85f, 0.12f, 0.15f);
                        px[y * S + x] = c;
                    }
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 16f, new Vector2(0.5f, 0.5f));
            });
        }

        public static Sprite PadSprite(bool squished)
        {
            return Cached("pad" + squished, () =>
            {
                var rows = squished
                    ? new[]
                    {
                        "................",
                        "................",
                        "................",
                        "................",
                        "YYYYYYYYYYYYYYYY",
                        "OOOOOOOOOOOOOOOO",
                        ".KKKKKKKKKKKKKK.",
                        "KKKKKKKKKKKKKKKK",
                    }
                    : new[]
                    {
                        "YYYYYYYYYYYYYYYY",
                        "OOOOOOOOOOOOOOOO",
                        "....S......S....",
                        ".....S....S.....",
                        "....S......S....",
                        ".....S....S.....",
                        ".KKKKKKKKKKKKKK.",
                        "KKKKKKKKKKKKKKKK",
                    };
                var pal = new Dictionary<char, Color32>
                {
                    { 'Y', new Color(1f, 0.85f, 0.15f) }, { 'O', new Color(0.90f, 0.50f, 0.10f) },
                    { 'S', new Color(0.75f, 0.75f, 0.80f) }, { 'K', new Color(0.25f, 0.25f, 0.30f) },
                };
                return Make(FromMap(rows, pal), 16f, new Vector2(0.5f, 0f));
            });
        }

        public static Sprite CheckpointSprite(bool active)
        {
            return Cached("cp" + active, () =>
            {
                var rows = new List<string>();
                for (int y = 0; y < 24; y++)
                {
                    char[] r = "..........".ToCharArray();
                    r[1] = 'P';
                    if (y >= 1 && y <= 7)
                    {
                        int len = 8 - Mathf.Abs(y - 4);
                        for (int x = 2; x < 2 + len && x < 10; x++) r[x] = 'F';
                    }
                    if (y == 0) { r[0] = 'K'; r[1] = 'K'; r[2] = 'K'; }
                    if (y == 23) { r[0] = 'B'; r[1] = 'B'; r[2] = 'B'; }
                    rows.Add(new string(r));
                }
                var pal = new Dictionary<char, Color32>
                {
                    { 'P', new Color(0.85f, 0.85f, 0.88f) }, { 'K', new Color(1f, 0.85f, 0.2f) }, { 'B', new Color(0.3f, 0.3f, 0.35f) },
                    { 'F', active ? new Color(0.20f, 0.90f, 0.35f) : new Color(0.75f, 0.20f, 0.20f) },
                };
                return Make(FromMap(rows.ToArray(), pal), 8f, new Vector2(0.1f, 0f));
            });
        }

        public static Sprite GoalSprite()
        {
            return Cached("goal", () =>
            {
                var rows = new List<string>();
                for (int y = 0; y < 32; y++)
                {
                    char[] r = "....................".ToCharArray();
                    r[2] = 'P'; r[3] = 'P';
                    if (y >= 1 && y <= 12)
                        for (int x = 4; x < 20; x++)
                            r[x] = (((x - 4) / 4 + (y - 1) / 4) % 2 == 0) ? 'W' : 'K';
                    if (y == 0) { r[1] = 'Y'; r[2] = 'Y'; r[3] = 'Y'; r[4] = 'Y'; }
                    if (y >= 30) for (int x = 0; x < 6; x++) r[x] = 'B';
                    rows.Add(new string(r));
                }
                var pal = new Dictionary<char, Color32>
                {
                    { 'P', new Color(0.9f, 0.9f, 0.92f) }, { 'W', new Color(1f, 1f, 1f) }, { 'K', new Color(0.1f, 0.1f, 0.12f) },
                    { 'Y', new Color(1f, 0.82f, 0.15f) }, { 'B', new Color(0.3f, 0.3f, 0.35f) },
                };
                return Make(FromMap(rows.ToArray(), pal), 8f, new Vector2(0.12f, 0f));
            });
        }

        // ------------------------------------------------------------------ background
        public static Sprite SkyGradient(Theme th)
        {
            return Cached("sky" + th.Index, () =>
            {
                var t = NewTex(1, 64, true);
                var px = new Color32[64];
                for (int y = 0; y < 64; y++) px[y] = Color.Lerp(th.SkyBottom, th.SkyTop, y / 63f);
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 1f, new Vector2(0.5f, 0.5f));
            });
        }

        /// <summary>Transparent at the top, solid colour at the bottom. Pivot top-centre.</summary>
        public static Sprite FadeDown(Color col, string key)
        {
            return Cached("fade" + key, () =>
            {
                var t = NewTex(1, 32, true);
                var px = new Color32[32];
                for (int y = 0; y < 32; y++)
                {
                    float a = Mathf.Clamp01((31 - y) / 5f); // top row transparent, solid ~5 rows down
                    px[y] = new Color(col.r, col.g, col.b, a);
                }
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 1f, new Vector2(0.5f, 1f));
            });
        }

        /// <summary>Seamless rolling hills, 64 x 40, pivot bottom-centre.</summary>
        public static Sprite Hills(Color col, int seed, string key)
        {
            return Cached("hill" + key, () =>
            {
                const int W = 64, H = 40;
                var t = NewTex(W, H, false);
                var px = new Color32[W * H];
                float p1 = seed * 1.7f, p2 = seed * 0.9f;
                Color light = Shade(col, 1.08f);
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W * Mathf.PI * 2f;
                    float h = 26f + 7f * Mathf.Sin(u + p1) + 4f * Mathf.Sin(u * 2f + p2) + 1.5f * Mathf.Sin(u * 5f);
                    for (int y = 0; y < H; y++)
                    {
                        Color32 c = Clear;
                        if (y < h) c = (h - y < 2.5f) ? light : col;
                        px[y * W + x] = c;
                    }
                }
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 6f, new Vector2(0.5f, 0f));
            });
        }

        public static Sprite Cloud()
        {
            return Cached("cloud", () =>
            {
                const int W = 32, H = 14;
                var t = NewTex(W, H, false);
                var px = new Color32[W * H];
                Vector3[] blobs = { new Vector3(8, 5, 5), new Vector3(15, 7, 6.5f), new Vector3(23, 5, 5), new Vector3(17, 4, 5) };
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        bool inside = false, shade = false;
                        foreach (var b in blobs)
                        {
                            float d = new Vector2(x - b.x, y - b.y).magnitude;
                            if (d < b.z) { inside = true; if (y < 3) shade = true; }
                        }
                        px[y * W + x] = inside ? (shade ? new Color32(220, 228, 240, 255) : new Color32(255, 255, 255, 255)) : Clear;
                    }
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 8f, new Vector2(0.5f, 0.5f));
            });
        }

        public static Sprite Orb(bool moon)
        {
            return Cached("orb" + moon, () =>
            {
                const int S = 20;
                var t = NewTex(S, S, false);
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float d = new Vector2(x - 9.5f, y - 9.5f).magnitude;
                        Color32 c = Clear;
                        if (moon)
                        {
                            float d2 = new Vector2(x - 13.5f, y - 12f).magnitude;
                            if (d < 8.5f && d2 > 6.5f) c = new Color(0.95f, 0.95f, 0.85f);
                        }
                        else
                        {
                            if (d < 9.5f) c = new Color(1f, 0.92f, 0.45f, 0.35f);
                            if (d < 7.5f) c = new Color(1f, 0.95f, 0.55f);
                        }
                        px[y * S + x] = c;
                    }
                t.SetPixels32(px);
                t.Apply();
                return Make(t, 4f, new Vector2(0.5f, 0.5f));
            });
        }

        // ------------------------------------------------------------------ GUI textures
        public static Texture2D SolidTex(Color c)
        {
            var t = NewTex(2, 2, false);
            t.SetPixels32(new Color32[] { c, c, c, c });
            t.Apply();
            return t;
        }

        /// <summary>Soft white disc for the touch buttons.</summary>
        public static Texture2D CircleTex()
        {
            const int S = 96;
            var t = NewTex(S, S, true);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = new Vector2(x - 47.5f, y - 47.5f).magnitude;
                    float a = Mathf.Clamp01(47.5f - d);                       // anti-aliased edge
                    float ring = d > 41f ? 1f : 0.55f;                         // brighter rim
                    px[y * S + x] = new Color(1f, 1f, 1f, a * ring);
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        public static Texture2D Vignette()
        {
            const int S = 64;
            var t = NewTex(S, S, true);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - 31.5f) / 31.5f, dy = (y - 31.5f) / 31.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((d - 0.55f) / 0.6f);
                    px[y * S + x] = new Color(1f, 1f, 1f, a * a);
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
