using System.Collections.Generic;
using UnityEngine;

namespace DinoParkour
{
    public class LevelData
    {
        public Vector2 Start;
        public float KillY;
        public float EndX;
        public int TotalDrops;
        public float MinTop;
        public Theme Theme;
    }

    /// <summary>
    /// Procedural parkour courses. The same level number always builds the same course (seeded),
    /// difficulty and new obstacle types ramp up with the level number.
    /// </summary>
    public static class LevelBuilder
    {
        const float MinGY = -4f, MaxGY = 12f;
        const float DeepBottom = MinGY - 16f;

        static System.Random rng;
        static Transform root;
        static LevelData data;
        static Theme th;
        static float x, gy, D;
        static int level;

        static float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
        static bool Chance(float p) { return rng.NextDouble() < p; }

        enum Seg { Run, Gap, Stairs, Spikes, Islands, JumpPad, BigGap, MovingPlat, Crumble, WallShaft, Saws, Lift }

        struct SegInfo { public Seg seg; public int minLevel; public float weight; public SegInfo(Seg s, int m, float w) { seg = s; minLevel = m; weight = w; } }

        static readonly SegInfo[] Pool =
        {
            new SegInfo(Seg.Run, 1, 1.0f),
            new SegInfo(Seg.Gap, 1, 1.3f),
            new SegInfo(Seg.Stairs, 1, 1.0f),
            new SegInfo(Seg.Spikes, 2, 1.1f),
            new SegInfo(Seg.Islands, 2, 1.1f),
            new SegInfo(Seg.JumpPad, 3, 0.8f),
            new SegInfo(Seg.BigGap, 3, 0.7f),
            new SegInfo(Seg.MovingPlat, 4, 0.9f),
            new SegInfo(Seg.Crumble, 5, 1.0f),
            new SegInfo(Seg.WallShaft, 6, 0.9f),
            new SegInfo(Seg.Saws, 7, 1.0f),
            new SegInfo(Seg.Lift, 8, 0.7f),
        };

        public static LevelData Build(int lvl, Transform parent)
        {
            level = lvl;
            root = parent;
            rng = new System.Random(lvl * 7919 + 101);
            th = Theme.ForLevel(lvl);
            data = new LevelData { Theme = th, MinTop = 0f };
            D = Mathf.Clamp01((lvl - 1) / 45f);

            // start area (the dino waits on the left)
            x = -22f; gy = 0f;
            Ground(x, 34f);
            data.Start = new Vector2(2f, gy);
            if (lvl == 1) DropArc(7f, gy + 1f, 3, 1f, 0.5f);
            x = 12f;

            int segs = 9 + Mathf.Min(lvl, 30) + rng.Next(0, 3);
            var cps = new HashSet<int>();
            if (segs >= 16) { cps.Add(segs / 3); cps.Add(2 * segs / 3); }
            else cps.Add(segs / 2);

            Seg last = Seg.Run;
            for (int i = 0; i < segs; i++)
            {
                if (cps.Contains(i)) { CheckpointSeg(); continue; }
                Seg s = Pick(last);
                last = s;
                Do(s);
            }

            // finish line
            Ground(x, 20f);
            var goal = new GameObject("Goal");
            goal.transform.SetParent(root, false);
            goal.transform.position = new Vector3(x + 9f, gy, 0f);
            goal.AddComponent<Goal>().Init();
            data.EndX = x + 9f;
            x += 20f;

            data.KillY = data.MinTop - 7f;
            Abyss(-40f, x + 30f);
            return data;
        }

        static Seg Pick(Seg last)
        {
            float total = 0f;
            foreach (var s in Pool)
                if (s.minLevel <= level && s.seg != last) total += Weight(s);
            float r = R(0f, total);
            foreach (var s in Pool)
            {
                if (s.minLevel > level || s.seg == last) continue;
                r -= Weight(s);
                if (r <= 0f) return s.seg;
            }
            return Seg.Gap;
        }

        static float Weight(SegInfo s)
        {
            float w = s.weight;
            if (s.seg == Seg.Run) w *= 1.2f - D * 0.8f;           // fewer breathers later
            if (s.minLevel == level) w *= 2.2f;                     // show off the newly unlocked obstacle
            return w;
        }

        static void Do(Seg s)
        {
            switch (s)
            {
                case Seg.Run: Run(); break;
                case Seg.Gap: Gap(); break;
                case Seg.Stairs: Stairs(); break;
                case Seg.Spikes: SpikeField(); break;
                case Seg.Islands: Islands(); break;
                case Seg.JumpPad: JumpPadSeg(); break;
                case Seg.BigGap: BigGap(); break;
                case Seg.MovingPlat: MovingPlatSeg(); break;
                case Seg.Crumble: CrumbleSeg(); break;
                case Seg.WallShaft: WallShaft(); break;
                case Seg.Saws: Saws(); break;
                case Seg.Lift: Lift(); break;
            }
        }

        static float StepDelta(float maxUp, float maxDown)
        {
            float dh = R(-maxDown, maxUp);
            if (gy + dh > MaxGY) dh = -Mathf.Abs(dh);
            if (gy + dh < MinGY) dh = Mathf.Abs(dh);
            return Mathf.Round(dh * 2f) / 2f;
        }

        // ================================================================== segments
        static void Run()
        {
            float len = R(6f, 10f);
            Ground(x, len);
            if (level >= 2 && len > 7.5f && Chance(0.45f))
            {
                float sl = R(1.2f, 2.2f);
                Spikes(x + len / 2f - sl / 2f, sl, gy);
                DropArc(x + len / 2f, gy + 2.2f, 3, 0.9f, 1.2f);
            }
            else if (Chance(0.7f)) DropArc(x + len / 2f, gy + 1f, 3, 1f, 0.6f);
            x += len;
        }

        static void Gap()
        {
            float dh = StepDelta(2f, 3f);
            float gap = R(2.4f, 3.4f) + D * 2.2f;
            if (dh > 0f) gap = Mathf.Min(gap, 4.2f);
            DropArc(x + gap / 2f, Mathf.Max(gy, gy + dh) + 2.2f, 3, 1.1f, 0.8f);
            x += gap;
            gy += dh;
            float len = R(3.5f, 6f);
            Ground(x, len);
            x += len;
        }

        static void Stairs()
        {
            int n = rng.Next(3, 5);
            bool up = gy < 6f ? Chance(0.7f) : false;
            for (int i = 0; i < n; i++)
            {
                x += R(1.6f, 2.6f) + D * 1.2f;
                float dy = up ? R(1.2f, 2.0f) : -R(0.8f, 1.6f);
                gy = Mathf.Clamp(gy + dy, MinGY, MaxGY);
                float w = Mathf.Max(1.4f, R(1.8f, 2.8f) - D * 0.8f);
                Float(x, w, gy);
                if (Chance(0.6f)) Drop(x + w / 2f, gy + 0.9f);
                x += w;
            }
            x += R(1.6f, 2.4f) + D;
            float len = R(3.5f, 5.5f);
            Ground(x, len);
            x += len;
        }

        static void SpikeField()
        {
            float sl = Mathf.Min(R(2.2f, 3.2f) + D * 1.8f, 4.8f);
            float len = sl + 5f;
            Ground(x, len);
            Spikes(x + 2.5f, sl, gy);
            DropArc(x + 2.5f + sl / 2f, gy + 2.7f, 3, 0.9f, 0.8f);
            x += len;
        }

        static void Islands()
        {
            int n = rng.Next(2, 5);
            float y = gy;
            for (int i = 0; i < n; i++)
            {
                x += R(2.2f, 3.2f) + D * 1.4f;
                y = Mathf.Clamp(y + R(-1.5f, 1.5f), MinGY, MaxGY);
                float w = Mathf.Max(1.2f, R(1.6f, 2.6f) - D * 0.7f);
                Float(x, w, y);
                if (Chance(0.6f)) Drop(x + w / 2f, y + 1f);
                x += w;
            }
            gy = y;
            x += R(2.2f, 3f) + D;
            float len = R(3.5f, 5f);
            Ground(x, len);
            x += len;
        }

        static void JumpPadSeg()
        {
            float H = R(4.8f, 6.2f);
            if (gy + H > MaxGY) { Gap(); return; }
            Ground(x, 6.5f);
            var pad = new GameObject("JumpPad");
            pad.transform.SetParent(root, false);
            pad.transform.position = new Vector3(x + 2.6f, gy, 0f);
            var bc = pad.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = new Vector2(1f, 0.5f);
            bc.offset = new Vector2(0f, 0.25f);
            pad.AddComponent<JumpPad>().Init();
            Drop(x + 2.6f, gy + 2.5f);
            Drop(x + 3.4f, gy + 4.6f);
            x += 6.5f;
            gy += H;
            float len = R(4f, 6f);
            Ground(x, len);
            Drop(x + 1.2f, gy + 1f);
            x += len;
        }

        static void BigGap()
        {
            float gap = R(6.4f, 7.6f) + D * 0.8f;   // needs the double jump (or a dash)
            DropArc(x + gap / 2f, gy + 3.2f, 5, 1.2f, 1.6f);
            x += gap;
            float len = R(4f, 6f);
            Ground(x, len);
            x += len;
        }

        static void MovingPlatSeg()
        {
            float W = R(8f, 10.5f) + D * 3f;
            float pw = Mathf.Max(2.2f, 3f - D * 0.6f);
            float y = gy - 0.25f;
            var a = new Vector2(x + 0.4f + pw / 2f, y);
            var b = new Vector2(x + W - 0.4f - pw / 2f, y);
            MovingPlatform(a, b, pw, R(2.6f, 3.4f) + D * 1.5f, 0f);
            DropArc(x + W / 2f, gy + 1.3f, 4, 1.2f, 0.4f);
            x += W;
            float len = R(3.5f, 5f);
            Ground(x, len);
            x += len;
        }

        static void Lift()
        {
            float dh = R(4f, 6.5f);
            if (gy + dh > MaxGY) dh = -Mathf.Min(dh, gy - MinGY);
            if (Mathf.Abs(dh) < 2f) { MovingPlatSeg(); return; }
            float W = 4.6f, pw = 2.4f;
            var a = new Vector2(x + W / 2f, gy - 0.25f);
            var b = new Vector2(x + W / 2f, gy + dh - 0.25f);
            MovingPlatform(a, b, pw, R(2f, 2.8f), 0f);
            Drop(x + W / 2f, Mathf.Max(gy, gy + dh) + 1.2f);
            x += W;
            gy += dh;
            float len = R(4f, 5.5f);
            Ground(x, len);
            x += len;
        }

        static void CrumbleSeg()
        {
            int n = rng.Next(3, 6);
            float y = gy;
            for (int i = 0; i < n; i++)
            {
                x += R(1.8f, 2.8f) + D * 1f;
                y = Mathf.Clamp(y + R(-0.8f, 0.8f), MinGY, MaxGY);
                const float w = 2f;
                var go = Solid(x, x + w, y, y - 0.5f, Kind.Crumble);
                go.AddComponent<Crumble>().Init(w);
                if (Chance(0.5f)) Drop(x + w / 2f, y + 0.9f);
                x += w;
            }
            gy = y;
            x += R(2f, 2.8f);
            float len = R(3.5f, 5f);
            Ground(x, len);
            x += len;
        }

        static void WallShaft()
        {
            float H = R(6.5f, 8f);
            if (gy + H > MaxGY) { Islands(); return; }
            // approach + shaft floor
            Ground(x, 7f);
            // left wall hangs from the air: run under it, then wall-jump between it and the cliff
            Solid(x + 3f, x + 4f, gy + H + 0.5f, gy + 2.5f, Kind.Ground);
            Drop(x + 5.5f, gy + 2.5f);
            Drop(x + 5.5f, gy + 4.5f);
            Drop(x + 5.5f, gy + 6.5f);
            float cliffX = x + 7f;
            gy += H;
            float len = R(4f, 6f);
            Ground(cliffX, len);
            x = cliffX + len;
        }

        static void Saws()
        {
            float len = R(9f, 12f);
            Ground(x, len);
            int n = len > 10.5f ? 2 : 1;
            if (level > 20 && len > 11f) n = 3;
            float spacing = (len - 4f) / n;
            for (int i = 0; i < n; i++)
            {
                float sx = x + 3f + i * spacing;
                Saw(new Vector2(sx, gy + 0.8f), new Vector2(sx, gy + 4.8f), R(3f, 4.2f) + D * 1.5f, i * 0.5f);
            }
            x += len;
        }

        static void CheckpointSeg()
        {
            Ground(x, 7f);
            var cp = new GameObject("Checkpoint");
            cp.transform.SetParent(root, false);
            cp.transform.position = new Vector3(x + 3.5f, gy, 0f);
            cp.AddComponent<Checkpoint>().Init();
            x += 7f;
        }

        // ================================================================== building blocks
        enum Kind { Ground, Crumble, Metal }

        static void Ground(float x0, float len) { Solid(x0, x0 + len, gy, DeepBottom, Kind.Ground); }

        static void Float(float x0, float len, float top) { Solid(x0, x0 + len, top, top - 0.8f, Kind.Ground); }

        static GameObject Solid(float x0, float x1, float top, float bottom, Kind kind)
        {
            float w = x1 - x0, h = top - bottom;
            var go = new GameObject(kind + " Block");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(x0 + w / 2f, bottom + h / 2f, 0f);
            var bc = go.AddComponent<BoxCollider2D>();
            bc.size = new Vector2(w, h);

            var gfx = new GameObject("Gfx");
            gfx.transform.SetParent(go.transform, false);

            if (kind == Kind.Ground)
            {
                var body = new GameObject("Body");
                body.transform.SetParent(gfx.transform, false);
                Pix.AddTiled(body, Pix.GroundBody(th), 0, new Vector2(w, h));
                var topS = new GameObject("Top");
                topS.transform.SetParent(gfx.transform, false);
                topS.transform.localPosition = new Vector3(0f, h / 2f - 0.25f + 0.125f, 0f);
                Pix.AddTiled(topS, Pix.GroundTop(th), 1, new Vector2(w + 0.1f, 0.5f));
            }
            else
            {
                Pix.AddTiled(gfx, kind == Kind.Metal ? Pix.Metal() : Pix.CrumbleTile(), 1, new Vector2(w, h));
            }

            if (top < data.MinTop) data.MinTop = top;
            return go;
        }

        static void Spikes(float x0, float len, float y)
        {
            var go = new GameObject("Spikes");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(x0 + len / 2f, y + 0.25f, 0f);
            Pix.AddTiled(go, Pix.SpikeTile(), 2, new Vector2(len, 0.5f));
            var bc = go.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = new Vector2(Mathf.Max(0.3f, len - 0.2f), 0.35f);
            bc.offset = new Vector2(0f, -0.05f);
            var hz = go.AddComponent<Hazard>();
            hz.Damage = 20;
            hz.Spiky = true;
        }

        static void Saw(Vector2 a, Vector2 b, float speed, float phase)
        {
            // rail
            var rail = new GameObject("SawRail");
            rail.transform.SetParent(root, false);
            rail.transform.position = (a + b) / 2f;
            var rs = Pix.AddSR(rail, Pix.WhiteUnit(), -1);
            rs.color = new Color(0f, 0f, 0f, 0.35f);
            float l = Vector2.Distance(a, b);
            rail.transform.localScale = new Vector3(Mathf.Abs(b.x - a.x) > 0.01f ? l : 0.12f, Mathf.Abs(b.y - a.y) > 0.01f ? l : 0.12f, 1f);

            var go = new GameObject("Saw");
            go.transform.SetParent(root, false);
            go.transform.position = a;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var cc = go.AddComponent<CircleCollider2D>();
            cc.isTrigger = true;
            cc.radius = 0.62f;
            var hz = go.AddComponent<Hazard>();
            hz.Damage = 25;
            var vis = new GameObject("Gfx");
            vis.transform.SetParent(go.transform, false);
            Pix.AddSR(vis, Pix.SawSprite(), 6);
            vis.AddComponent<Spin>();
            go.AddComponent<Mover>().Init(a, b, speed, phase);
        }

        static void MovingPlatform(Vector2 a, Vector2 b, float width, float speed, float phase)
        {
            var go = new GameObject("MovingPlatform");
            go.transform.SetParent(root, false);
            go.transform.position = a;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var bc = go.AddComponent<BoxCollider2D>();
            bc.size = new Vector2(width, 0.5f);
            var gfx = new GameObject("Gfx");
            gfx.transform.SetParent(go.transform, false);
            Pix.AddTiled(gfx, Pix.Metal(), 1, new Vector2(width, 0.5f));
            go.AddComponent<Mover>().Init(a, b, speed, phase);
            float top = Mathf.Min(a.y, b.y) + 0.25f;
            if (top < data.MinTop) data.MinTop = top;
        }

        static void Drop(float px, float py)
        {
            var go = new GameObject("BloodDrop");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(px, py, 0f);
            go.AddComponent<BloodPickup>().Init();
            data.TotalDrops++;
        }

        static void DropArc(float cx, float y, int n, float spacing, float arcH)
        {
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 0.5f : i / (float)(n - 1);
                float px = cx + (i - (n - 1) / 2f) * spacing;
                Drop(px, y + arcH * 4f * t * (1f - t));
            }
        }

        static void Abyss(float x0, float x1)
        {
            float top = data.MinTop - 1.5f;
            var go = new GameObject("Abyss");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3((x0 + x1) / 2f, top, 0f);
            Pix.AddSR(go, Pix.FadeDown(th.Abyss, th.Index.ToString()), -5);
            go.transform.localScale = new Vector3(x1 - x0, 1.2f, 1f);  // sprite is 32 units tall → ~38 units

            if (th.Index == 3)
            {
                // glowing lava surface
                var lava = new GameObject("LavaGlow");
                lava.transform.SetParent(root, false);
                lava.transform.position = new Vector3((x0 + x1) / 2f, data.KillY + 1f, 0f);
                var ls = Pix.AddSR(lava, Pix.WhiteUnit(), -4);
                ls.color = new Color(1f, 0.55f, 0.1f, 0.85f);
                lava.transform.localScale = new Vector3(x1 - x0, 0.35f, 1f);
            }
        }
    }
}
