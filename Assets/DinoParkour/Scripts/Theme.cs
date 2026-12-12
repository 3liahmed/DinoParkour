using UnityEngine;

namespace DinoParkour
{
    /// <summary>Colour palette of a world. Every 10 levels is a new world.</summary>
    public class Theme
    {
        public int Index;          // 0..4 (palette)
        public int World;          // 1..10
        public string Name;
        public Color SkyTop, SkyBottom, Top, TopDark, Body, BodyDark, HillFar, HillNear, Cloud, Abyss;
        public bool Night;

        static readonly string[] Names = { "Green Jungle", "Scorching Desert", "Frozen Peaks", "Volcano Rush", "Midnight Ruins" };

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

        public static Theme ForLevel(int level)
        {
            int w = (level - 1) / 10;
            int idx = w % 5;
            var t = new Theme { Index = idx, World = w + 1 };
            t.Name = Names[idx] + (w >= 5 ? " II" : "");
            switch (idx)
            {
                case 0: // jungle
                    t.SkyTop = C(0.36f, 0.66f, 0.98f); t.SkyBottom = C(0.80f, 0.93f, 1f);
                    t.Top = C(0.36f, 0.78f, 0.27f); t.TopDark = C(0.20f, 0.55f, 0.18f);
                    t.Body = C(0.56f, 0.36f, 0.20f); t.BodyDark = C(0.42f, 0.26f, 0.14f);
                    t.HillFar = C(0.55f, 0.78f, 0.66f); t.HillNear = C(0.30f, 0.62f, 0.38f);
                    t.Cloud = C(1f, 1f, 1f); t.Abyss = C(0.05f, 0.18f, 0.12f);
                    break;
                case 1: // desert
                    t.SkyTop = C(0.98f, 0.62f, 0.35f); t.SkyBottom = C(1f, 0.88f, 0.62f);
                    t.Top = C(0.98f, 0.84f, 0.48f); t.TopDark = C(0.86f, 0.68f, 0.33f);
                    t.Body = C(0.80f, 0.56f, 0.30f); t.BodyDark = C(0.66f, 0.44f, 0.22f);
                    t.HillFar = C(0.97f, 0.74f, 0.50f); t.HillNear = C(0.88f, 0.60f, 0.36f);
                    t.Cloud = C(1f, 0.96f, 0.88f); t.Abyss = C(0.35f, 0.18f, 0.08f);
                    break;
                case 2: // snow
                    t.SkyTop = C(0.52f, 0.70f, 0.92f); t.SkyBottom = C(0.90f, 0.95f, 1f);
                    t.Top = C(0.97f, 0.99f, 1f); t.TopDark = C(0.75f, 0.85f, 0.95f);
                    t.Body = C(0.50f, 0.56f, 0.68f); t.BodyDark = C(0.38f, 0.43f, 0.55f);
                    t.HillFar = C(0.82f, 0.88f, 0.97f); t.HillNear = C(0.64f, 0.73f, 0.88f);
                    t.Cloud = C(1f, 1f, 1f); t.Abyss = C(0.10f, 0.16f, 0.30f);
                    break;
                case 3: // volcano
                    t.SkyTop = C(0.20f, 0.06f, 0.08f); t.SkyBottom = C(0.62f, 0.22f, 0.10f);
                    t.Top = C(0.40f, 0.33f, 0.32f); t.TopDark = C(0.95f, 0.38f, 0.10f);
                    t.Body = C(0.24f, 0.18f, 0.18f); t.BodyDark = C(0.16f, 0.11f, 0.11f);
                    t.HillFar = C(0.40f, 0.14f, 0.10f); t.HillNear = C(0.24f, 0.09f, 0.08f);
                    t.Cloud = C(0.45f, 0.38f, 0.38f); t.Abyss = C(1f, 0.40f, 0.05f);
                    break;
                default: // night
                    t.SkyTop = C(0.03f, 0.05f, 0.16f); t.SkyBottom = C(0.18f, 0.18f, 0.40f);
                    t.Top = C(0.30f, 0.62f, 0.55f); t.TopDark = C(0.18f, 0.42f, 0.40f);
                    t.Body = C(0.26f, 0.23f, 0.33f); t.BodyDark = C(0.18f, 0.16f, 0.25f);
                    t.HillFar = C(0.16f, 0.19f, 0.38f); t.HillNear = C(0.10f, 0.12f, 0.27f);
                    t.Cloud = C(0.55f, 0.58f, 0.75f); t.Abyss = C(0.30f, 0.05f, 0.45f);
                    t.Night = true;
                    break;
            }
            return t;
        }
    }
}
