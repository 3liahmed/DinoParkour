using System.Collections.Generic;
using UnityEngine;

namespace DinoParkour
{
    /// <summary>
    /// The red T-Rex follows the exact path the player ran (so it "does the parkour" too).
    /// It is a bit slower than a sprinting player, so if you keep moving you escape —
    /// but stop, hesitate or fall and it catches up and BITES (damage + knockback).
    /// After a bite it staggers back a few metres so it can't chain-kill you.
    /// </summary>
    public class Dino : MonoBehaviour
    {
        const float BitePathGap = 1.7f;   // how close (along the path) it must get to bite
        const float BiteDistance = 2.0f;  // and in a straight line
        const float MinPathGap = 1.1f;    // never overlaps the player completely
        const float FarGap = 14f;
        const float KnockBack = 6f;       // metres the dino is pushed back after a bite

        readonly List<Vector2> pts = new List<Vector2>(8192);
        readonly List<float> dist = new List<float>(8192);
        int seg;
        float d;
        float speed, baseSpeed;
        int biteDamage;

        Player player;
        SpriteRenderer sr;
        Transform visual;
        Sprite[] frames;
        float animT, waitT, chompT, chompCd, roarT, staggerT;
        int lastFrame;
        int facing = 1;
        Vector2 lastPos;

        public bool Active;
        public float Gap { get; private set; }
        public bool Frustrated;

        public static Dino Create(Transform parent, Player p, int level)
        {
            var go = new GameObject("Dino");
            go.transform.SetParent(parent, false);
            var dino = go.AddComponent<Dino>();
            dino.player = p;
            dino.baseSpeed = Mathf.Min(6.4f + level * 0.035f, 7.9f);   // player sprints at 8.5
            dino.biteDamage = Mathf.Min(20 + level / 5, 35);
            return dino;
        }

        void Awake()
        {
            var v = new GameObject("Visual");
            v.transform.SetParent(transform, false);
            visual = v.transform;
            frames = Pix.DinoFrames();
            sr = Pix.AddSR(v, frames[0], 8);
            roarT = Random.Range(7f, 12f);
        }

        public void ResetBehind(Vector2 at)
        {
            pts.Clear();
            dist.Clear();
            seg = 0;
            for (int i = 0; i <= 10; i++) AddPoint(at + new Vector2(-12f + i * 1.2f, 0f));
            d = 0f;
            speed = 0f;
            transform.position = pts[0];
            lastPos = pts[0];
            waitT = 1.3f;
            chompT = 0.8f;
            staggerT = 0f;
            Gap = 12f;
        }

        void AddPoint(Vector2 p)
        {
            dist.Add(pts.Count == 0 ? 0f : dist[dist.Count - 1] + Vector2.Distance(p, pts[pts.Count - 1]));
            pts.Add(p);
        }

        public void Record(Vector2 p)
        {
            if (pts.Count == 0 || (p - pts[pts.Count - 1]).sqrMagnitude > 0.0225f) AddPoint(p);
        }

        Vector2 PointAt(float at)
        {
            if (pts.Count == 0) return transform.position;
            if (at <= 0f) return pts[0];
            if (pts.Count == 1) return pts[0];
            if (seg >= pts.Count - 1) seg = Mathf.Max(0, pts.Count - 2);
            while (seg > 0 && dist[seg] > at) seg--;
            while (seg < pts.Count - 2 && dist[seg + 1] < at) seg++;
            float a = dist[seg], b = dist[seg + 1];
            float k = b > a ? Mathf.Clamp01((at - a) / (b - a)) : 1f;
            return Vector2.Lerp(pts[seg], pts[seg + 1], k);
        }

        public void IntroRoar()
        {
            chompT = 1.0f;
            Sfx.Play(Sfx.I != null ? Sfx.I.Roar : null, 0.9f, 0f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            animT += dt;
            chompT -= dt;
            chompCd -= dt;

            if (Active && player != null && pts.Count > 0)
            {
                if (waitT > 0f) waitT -= dt;
                else if (staggerT > 0f) { staggerT -= dt; UpdateGap(); }
                else Chase(dt);
            }

            // --- animation
            Vector2 pos = transform.position;
            Vector2 moved = pos - lastPos;
            lastPos = pos;
            if (Mathf.Abs(moved.x) > 0.002f) facing = moved.x > 0f ? 1 : -1;
            bool running = moved.magnitude > 0.004f;

            int frame;
            if (chompT > 0f || Frustrated) frame = 2;
            else if (running) frame = ((int)(animT * (6f + speed * 0.9f)) % 2);
            else frame = 0;
            sr.sprite = frames[frame];
            sr.flipX = facing < 0;
            sr.color = staggerT > 0f && ((int)(staggerT * 12f)) % 2 == 0 ? new Color(1f, 0.75f, 0.75f) : Color.white;
            float bob = running ? Mathf.Abs(Mathf.Sin(animT * (6f + speed * 0.9f) * Mathf.PI * 0.5f)) * 0.12f : 0f;
            visual.localPosition = new Vector3(0f, bob, 0f);
            if (Frustrated || staggerT > 0f) visual.localPosition += new Vector3(Random.Range(-0.05f, 0.05f), 0f, 0f);

            if (running && frame != lastFrame && frame == 0 && player != null && GameManager.I != null && GameManager.I.Rig != null)
            {
                float dd = Vector2.Distance(pos, player.transform.position);
                if (dd < 9f) GameManager.I.Rig.Shake(0.05f + (9f - dd) * 0.012f);
                if (Random.value < 0.25f) Fx.Puff(pos + new Vector2(-facing * 0.6f, 0f), 2, new Color(0.85f, 0.8f, 0.7f, 0.7f));
            }
            lastFrame = frame;
        }

        float PathLengthToPlayer()
        {
            Vector2 pp = player.transform.position;
            return dist[dist.Count - 1] + Vector2.Distance(pp, pts[pts.Count - 1]);
        }

        void UpdateGap() { Gap = PathLengthToPlayer() - d; }

        void Chase(float dt)
        {
            Vector2 pp = player.transform.position;
            float L = PathLengthToPlayer();
            float gap = L - d;

            float target = baseSpeed;
            if (gap > FarGap) target = baseSpeed * 1.9f;   // rubber band: never falls off screen
            else if (gap > 8f) target = baseSpeed * 1.25f;
            if (player.Dead) target = baseSpeed * 0.5f;
            speed = Mathf.MoveTowards(speed, target, 14f * dt);

            d = Mathf.Min(d + speed * dt, L - MinPathGap);
            if (d < 0f) d = 0f;
            Vector2 pos = PointAt(d);
            transform.position = pos;
            Gap = L - d;

            // ---- BITE
            float straight = Vector2.Distance(pos + Vector2.up, pp + Vector2.up * 0.75f);
            if (!player.Dead && Gap <= BitePathGap && straight <= BiteDistance && player.CanBeHurt)
            {
                chompT = 0.45f;
                chompCd = 1.1f;
                Sfx.Play(Sfx.I != null ? Sfx.I.Chomp : null, 1f, 0f);
                Sfx.Play(Sfx.I != null ? Sfx.I.Roar : null, 0.4f, 0.15f);
                player.Hurt(biteDamage, pos + new Vector2(-facing * 1f, 0.5f), "dino");
                if (GameManager.I != null)
                {
                    GameManager.I.Rig.Shake(0.6f);
                    if (!player.Dead) GameManager.I.Banner("BITTEN!  -" + biteDamage, new Color(1f, 0.2f, 0.15f), 1.1f);
                }
                // stagger back so the player gets a chance to run
                d = Mathf.Max(0f, d - KnockBack);
                speed = 0f;
                staggerT = 1.4f;
                transform.position = PointAt(d);
                return;
            }

            // warning snap when it is right behind you
            if (Gap <= BitePathGap + 1.5f && chompCd <= 0f && !player.Dead)
            {
                chompT = 0.3f;
                chompCd = 0.9f;
                Sfx.Play(Sfx.I != null ? Sfx.I.Chomp : null, 0.6f);
                if (GameManager.I != null) GameManager.I.Rig.Shake(0.15f);
            }

            roarT -= dt;
            if (roarT <= 0f)
            {
                roarT = Random.Range(8f, 14f);
                chompT = 0.9f;
                Sfx.Play(Sfx.I != null ? Sfx.I.Roar : null, 0.6f, 0.1f);
                if (GameManager.I != null && Gap < 16f) GameManager.I.Rig.Shake(0.35f);
            }
        }
    }
}
