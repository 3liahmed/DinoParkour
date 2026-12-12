using UnityEngine;

namespace DinoParkour
{
    /// <summary>Damages the player on contact (spikes, saws).</summary>
    public class Hazard : MonoBehaviour
    {
        public int Damage = 20;
        public bool Spiky; // spikes knock the player straight up

        void OnTriggerStay2D(Collider2D c)
        {
            var p = c.GetComponent<Player>();
            if (p == null) return;
            Vector2 from = Spiky
                ? (Vector2)p.transform.position + new Vector2(p.Facing * 0.6f, -1f)
                : (Vector2)transform.position;
            p.Hurt(Damage, from, Spiky ? "spikes" : "saw");
        }
    }

    /// <summary>Moves a kinematic body back and forth between A and B (moving platforms, saws).</summary>
    public class Mover : MonoBehaviour
    {
        public Vector2 A, B;
        public float Speed = 3f;
        public Vector2 Velocity;
        Rigidbody2D rb;
        float t, len;

        public void Init(Vector2 a, Vector2 b, float speed, float phase)
        {
            A = a; B = b; Speed = speed;
            len = Mathf.Max(0.01f, Vector2.Distance(a, b));
            t = phase * len / Mathf.Max(0.01f, speed);
            rb = GetComponent<Rigidbody2D>();
            Vector2 p = Eval();
            transform.position = p;
            if (rb != null) rb.position = p;
        }

        Vector2 Eval()
        {
            float k = Mathf.PingPong(t * Speed / len, 1f);
            k = Mathf.SmoothStep(0f, 1f, k);
            return Vector2.Lerp(A, B, k);
        }

        void FixedUpdate()
        {
            if (rb == null) return;
            float dt = Time.fixedDeltaTime;
            t += dt;
            Vector2 np = Eval();
            Velocity = (np - rb.position) / dt;
            rb.MovePosition(np);
        }
    }

    public class Spin : MonoBehaviour
    {
        public float Speed = -540f;
        void Update() { transform.Rotate(0f, 0f, Speed * Time.deltaTime); }
    }

    /// <summary>Shakes when stepped on, falls, then comes back.</summary>
    public class Crumble : MonoBehaviour
    {
        Transform gfx;
        BoxCollider2D col;
        SpriteRenderer[] srs;
        float shakeT = -1f, respawnT, fallV;
        bool fallen;
        float width;

        public void Init(float w)
        {
            width = w;
            gfx = transform.Find("Gfx");
            col = GetComponent<BoxCollider2D>();
            srs = GetComponentsInChildren<SpriteRenderer>();
        }

        public void Touch()
        {
            if (shakeT < 0f && !fallen)
            {
                shakeT = 0.45f;
                Sfx.Play(Sfx.I != null ? Sfx.I.Crumble : null, 0.6f);
            }
        }

        void SetAlpha(float a)
        {
            foreach (var s in srs)
            {
                if (s == null) continue;
                var c = s.color; c.a = a; s.color = c;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (!fallen && shakeT >= 0f)
            {
                shakeT -= dt;
                gfx.localPosition = new Vector3(Random.Range(-0.06f, 0.06f), Random.Range(-0.04f, 0.04f), 0f);
                if (shakeT < 0f)
                {
                    fallen = true;
                    col.enabled = false;
                    respawnT = 2.8f;
                    fallV = 0f;
                    Fx.Debris(transform.position, width, new Color(0.6f, 0.45f, 0.3f));
                }
            }
            else if (fallen)
            {
                fallV += 30f * dt;
                gfx.localPosition += Vector3.down * fallV * dt;
                respawnT -= dt;
                SetAlpha(Mathf.Clamp01((respawnT - 1.6f) / 1.2f));
                if (respawnT <= 0f)
                {
                    fallen = false;
                    shakeT = -1f;
                    gfx.localPosition = Vector3.zero;
                    col.enabled = true;
                    SetAlpha(1f);
                }
            }
        }
    }

    public class JumpPad : MonoBehaviour
    {
        public float Power = 24f;
        SpriteRenderer sr;
        Sprite up, down;
        float squishT;

        public void Init()
        {
            up = Pix.PadSprite(false);
            down = Pix.PadSprite(true);
            sr = Pix.AddSR(gameObject, up, 4);
        }

        void OnTriggerEnter2D(Collider2D c)
        {
            var p = c.GetComponent<Player>();
            if (p == null || p.Dead) return;
            p.Bounce(Power);
            squishT = 0.18f;
            sr.sprite = down;
            Sfx.Play(Sfx.I != null ? Sfx.I.Spring : null, 0.8f);
            Fx.Puff(transform.position, 6, new Color(1f, 0.9f, 0.4f));
        }

        void Update()
        {
            if (squishT > 0f)
            {
                squishT -= Time.deltaTime;
                if (squishT <= 0f) sr.sprite = up;
            }
        }
    }

    /// <summary>Collectible blood drop: heals the player.</summary>
    public class BloodPickup : MonoBehaviour
    {
        public int Heal = 10;
        Transform gfx;
        float phase;
        Vector3 home;

        public void Init()
        {
            home = transform.position;
            phase = home.x * 0.7f;
            var g = new GameObject("Gfx");
            g.transform.SetParent(transform, false);
            gfx = g.transform;
            Pix.AddSR(g, Pix.DropSprite(), 5);
            var cc = gameObject.AddComponent<CircleCollider2D>();
            cc.isTrigger = true;
            cc.radius = 0.4f;
        }

        void Update()
        {
            float t = Time.time * 3f + phase;
            gfx.localPosition = new Vector3(0f, Mathf.Sin(t) * 0.12f, 0f);
            float s = 1f + Mathf.Sin(t * 2f) * 0.08f;
            gfx.localScale = new Vector3(s, s, 1f);
        }

        void OnTriggerEnter2D(Collider2D c)
        {
            var p = c.GetComponent<Player>();
            if (p == null || p.Dead) return;
            p.HealBy(Heal);
            if (GameManager.I != null) GameManager.I.CollectDrop();
            Sfx.Play(Sfx.I != null ? Sfx.I.Pickup : null, 0.7f, 0.1f);
            Fx.Sparkle(transform.position, new Color(1f, 0.25f, 0.3f), 8);
            Destroy(gameObject);
        }
    }

    public class Checkpoint : MonoBehaviour
    {
        SpriteRenderer sr;
        bool active;

        public void Init()
        {
            sr = Pix.AddSR(gameObject, Pix.CheckpointSprite(false), 3);
            var bc = gameObject.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = new Vector2(1.4f, 3.2f);
            bc.offset = new Vector2(0.3f, 1.6f);
        }

        void OnTriggerEnter2D(Collider2D c)
        {
            if (active) return;
            var p = c.GetComponent<Player>();
            if (p == null || p.Dead) return;
            active = true;
            sr.sprite = Pix.CheckpointSprite(true);
            p.HealBy(20);
            Sfx.Play(Sfx.I != null ? Sfx.I.Checkpoint : null, 0.8f, 0f);
            Fx.Sparkle((Vector2)transform.position + new Vector2(0.6f, 2.4f), new Color(0.3f, 1f, 0.4f), 16);
            if (GameManager.I != null) GameManager.I.SetCheckpoint(transform.position + new Vector3(0.4f, 0.05f, 0f));
        }
    }

    public class Goal : MonoBehaviour
    {
        bool done;
        Transform gfx;

        public void Init()
        {
            var g = new GameObject("Gfx");
            g.transform.SetParent(transform, false);
            gfx = g.transform;
            Pix.AddSR(g, Pix.GoalSprite(), 3);
            var bc = gameObject.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = new Vector2(2f, 5f);
            bc.offset = new Vector2(0.6f, 2.5f);
        }

        void Update()
        {
            if (gfx != null) gfx.localScale = new Vector3(1f + Mathf.Sin(Time.time * 4f) * 0.03f, 1f, 1f);
        }

        void OnTriggerEnter2D(Collider2D c)
        {
            if (done) return;
            var p = c.GetComponent<Player>();
            if (p == null || p.Dead) return;
            done = true;
            Fx.Confetti((Vector2)transform.position + new Vector2(1f, 3f));
            if (GameManager.I != null) GameManager.I.CompleteLevel();
        }
    }
}
