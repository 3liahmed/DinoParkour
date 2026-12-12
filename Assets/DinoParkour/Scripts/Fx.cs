using System.Collections.Generic;
using UnityEngine;

namespace DinoParkour
{
    /// <summary>Lightweight particles: blood drops that splat and stick to the ground, dust puffs, sparkles, dash ghosts.</summary>
    public static class Fx
    {
        public static int Alive;
        const int MaxAlive = 450;

        static Transform Root { get { return GameManager.I != null ? GameManager.I.LevelRoot : null; } }

        static Particle Spawn(Sprite s, Vector2 pos, Vector2 vel, float gravity, float life, Color col, float size, bool stick, int order)
        {
            if (Alive >= MaxAlive) return null;
            var go = new GameObject("fx");
            if (Root != null) go.transform.SetParent(Root, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            var p = go.AddComponent<Particle>();
            p.Init(s, vel, gravity, life, col, stick, order);
            return p;
        }

        /// <summary>Spray of blood drops. They fly, fall and leave stains where they land.</summary>
        public static void Blood(Vector2 at, Vector2 dir, int count, float power = 1f)
        {
            var sq = Pix.Square();
            var drop = Pix.DropSprite();
            for (int i = 0; i < count; i++)
            {
                Vector2 v = dir.normalized * Random.Range(2f, 8f) * power + Random.insideUnitCircle * 4.5f * power + Vector2.up * Random.Range(2f, 6f);
                float r = Random.Range(0.55f, 0.95f);
                Color c = new Color(r, Random.Range(0f, 0.06f), Random.Range(0.02f, 0.08f));
                bool big = Random.value < 0.25f;
                Spawn(big ? drop : sq, at + Random.insideUnitCircle * 0.25f, v, 28f, 3f, c,
                      big ? Random.Range(0.45f, 0.8f) : Random.Range(0.6f, 1.6f), true, 12);
            }
        }

        public static void Puff(Vector2 at, int count, Color c, float spread = 1f)
        {
            var sq = Pix.Square();
            for (int i = 0; i < count; i++)
            {
                Vector2 v = new Vector2(Random.Range(-2.5f, 2.5f) * spread, Random.Range(0.3f, 2f));
                Spawn(sq, at + new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0f, 0.15f)), v, -1f, Random.Range(0.25f, 0.5f), c, Random.Range(1.2f, 2.4f), false, 11);
            }
        }

        public static void Ring(Vector2 at, Color c)
        {
            var sq = Pix.Square();
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f;
                Vector2 v = new Vector2(Mathf.Cos(a) * 4f, Mathf.Sin(a) * 2f - 1.5f);
                Spawn(sq, at, v, 0f, 0.3f, c, 1.4f, false, 11);
            }
        }

        public static void Sparkle(Vector2 at, Color c, int count = 10)
        {
            var sq = Pix.Square();
            for (int i = 0; i < count; i++)
            {
                Vector2 v = Random.insideUnitCircle.normalized * Random.Range(2f, 5f);
                Spawn(sq, at, v, 4f, Random.Range(0.35f, 0.7f), c, Random.Range(0.8f, 1.6f), false, 13);
            }
        }

        public static void Debris(Vector2 at, float width, Color c)
        {
            var sq = Pix.Square();
            for (int i = 0; i < 12; i++)
            {
                Vector2 p = at + new Vector2(Random.Range(-width / 2f, width / 2f), 0f);
                Spawn(sq, p, new Vector2(Random.Range(-1.5f, 1.5f), Random.Range(0f, 3f)), 25f, 0.9f, c, Random.Range(1.5f, 3f), false, 11);
            }
        }

        public static void Ghost(Sprite s, Vector3 pos, bool flip, Color c)
        {
            var p = Spawn(s, pos, Vector2.zero, 0f, 0.22f, c, 1f, false, 9);
            if (p != null) p.SetFlip(flip);
        }

        public static void Confetti(Vector2 at)
        {
            var sq = Pix.Square();
            Color[] cols = { Color.red, Color.yellow, Color.green, Color.cyan, Color.magenta, Color.white };
            for (int i = 0; i < 60; i++)
            {
                Vector2 v = new Vector2(Random.Range(-6f, 6f), Random.Range(6f, 15f));
                Spawn(sq, at, v, 14f, Random.Range(1.2f, 2.2f), cols[i % cols.Length], Random.Range(1.2f, 2f), false, 13);
            }
        }

        static readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(8);
        static ContactFilter2D solidFilter;
        static bool filterReady;

        /// <summary>First solid (non-trigger, non-player) collider between a and b.</summary>
        public static bool LineSolid(Vector2 a, Vector2 b, out RaycastHit2D result)
        {
            if (!filterReady)
            {
                solidFilter = new ContactFilter2D();
                solidFilter.useTriggers = false;
                filterReady = true;
            }
            hits.Clear();
            Physics2D.Linecast(a, b, solidFilter, hits);
            result = default(RaycastHit2D);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Count; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.GetComponent<Player>() != null) continue;
                if (h.distance < best) { best = h.distance; result = h; found = true; }
            }
            return found;
        }
    }

    public class Particle : MonoBehaviour
    {
        SpriteRenderer sr;
        Vector2 vel;
        float gravity, life, maxLife;
        bool stick, stuck;
        Color baseCol;

        public void Init(Sprite s, Vector2 v, float g, float l, Color c, bool stickToGround, int order)
        {
            sr = Pix.AddSR(gameObject, s, order);
            sr.color = c;
            baseCol = c;
            vel = v;
            gravity = g;
            life = maxLife = l;
            stick = stickToGround;
            Fx.Alive++;
        }

        public void SetFlip(bool f) { if (sr != null) sr.flipX = f; }

        void OnDestroy() { Fx.Alive--; }

        void Update()
        {
            float dt = Time.deltaTime;
            if (stuck)
            {
                life -= dt;
                if (life < 1.5f) sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, Mathf.Clamp01(life / 1.5f));
                if (life <= 0f) Destroy(gameObject);
                return;
            }

            Vector2 p = transform.position;
            vel.y -= gravity * dt;
            Vector2 np = p + vel * dt;

            if (stick)
            {
                RaycastHit2D hit;
                if (Fx.LineSolid(p, np, out hit))
                {
                    stuck = true;
                    life = Random.Range(6f, 10f);
                    transform.position = hit.point + hit.normal * 0.02f;
                    var s = transform.localScale;
                    transform.localScale = Mathf.Abs(hit.normal.y) > 0.5f
                        ? new Vector3(s.x * Random.Range(1.4f, 2.4f), s.y * 0.55f, 1f)
                        : new Vector3(s.x * 0.55f, s.y * Random.Range(1.4f, 2.4f), 1f);
                    baseCol = new Color(baseCol.r * 0.75f, baseCol.g * 0.6f, baseCol.b * 0.6f, 1f);
                    sr.color = baseCol;
                    sr.sortingOrder = 3;
                    // ride along with moving / crumbling platforms
                    var gfx = hit.collider.transform.Find("Gfx");
                    transform.SetParent(gfx != null ? gfx : hit.collider.transform, true);
                    return;
                }
            }

            transform.position = np;
            life -= dt;
            if (!stick) sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, Mathf.Clamp01(life / (maxLife * 0.6f)));
            if (life <= 0f) Destroy(gameObject);
        }
    }
}
