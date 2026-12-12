using System.Collections.Generic;
using UnityEngine;

namespace DinoParkour
{
    /// <summary>
    /// Parkour controller: run, variable-height jump, double jump, wall slide, wall jump, dash,
    /// coyote time + jump buffering, health with knockback and blood.
    /// </summary>
    public class Player : MonoBehaviour
    {
        // ---- tuning
        const float MaxSpeed = 8.5f, GroundAccel = 85f, GroundDecel = 70f, AirAccel = 55f;
        const float JumpVel = 16f, AirJumpVel = 14f;
        const float RiseGravity = 4f, FallGravity = 6.5f, LowJumpGravity = 9f, MaxFall = 24f;
        const float CoyoteTime = 0.1f, BufferTime = 0.13f;
        const float WallSlideSpeed = 2.6f, WallJumpX = 9.5f, WallJumpY = 15.5f, WallJumpLock = 0.16f;
        const float DashSpeed = 21f, DashTime = 0.15f, DashCooldown = 0.45f;
        public const int MaxHP = 100;

        public int HP = MaxHP;
        public bool Dead;
        public bool ControlsEnabled = true;
        public int Facing = 1;
        public Rigidbody2D Body;

        BoxCollider2D col;
        SpriteRenderer sr;
        Transform visual;
        Sprite[] frames;

        float inputX;
        bool jumpHeld, dashQueued;
        float bufferT, coyoteT, wallLockT, dashT, dashCdT, invulnT, hurtLockT, padBoostT, animT, ghostT;
        int airJumps, dashDir = 1, wallDir;
        bool canDash, grounded, wasGrounded, sliding;
        float lastVy;
        Mover groundMover;
        readonly List<Collider2D> hits = new List<Collider2D>(8);
        ContactFilter2D filter;

        public bool Grounded { get { return grounded; } }
        public bool CanBeHurt { get { return !Dead && invulnT <= 0f; } }
        public string LastDamageSource = "parkour";

        public static Player Create(Vector2 pos, Transform parent)
        {
            var go = new GameObject("Player");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.AddComponent<Player>();
        }

        void Awake()
        {
            Body = gameObject.AddComponent<Rigidbody2D>();
            Body.freezeRotation = true;
            Body.gravityScale = RiseGravity;
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            col = gameObject.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.6f, 1.4f);
            col.edgeRadius = 0.05f;          // rounded corners → no snagging on seams between blocks
            col.offset = new Vector2(0f, 0.75f);
            var mat = new PhysicsMaterial2D("PlayerNoFriction");
            mat.friction = 0f;
            mat.bounciness = 0f;
            col.sharedMaterial = mat;

            var v = new GameObject("Visual");
            v.transform.SetParent(transform, false);
            visual = v.transform;
            frames = Pix.PlayerFrames();
            sr = Pix.AddSR(v, frames[0], 10);

            filter = new ContactFilter2D();
            filter.useTriggers = false;
        }

        // ------------------------------------------------------------------ input
        void Update()
        {
            if (!Dead && ControlsEnabled && Time.timeScale > 0f)
            {
                inputX = GInput.Horizontal();
                jumpHeld = GInput.JumpHeld();
                if (GInput.JumpPressed()) bufferT = BufferTime;
                if (GInput.DashPressed()) dashQueued = true;
            }
            else
            {
                inputX = 0f;
                jumpHeld = false;
            }
            Animate();
        }

        bool Overlaps(Vector2 center, Vector2 size, out Collider2D found)
        {
            hits.Clear();
            Physics2D.OverlapBox(center, size, 0f, filter, hits);
            for (int i = 0; i < hits.Count; i++)
            {
                if (hits[i] != null && hits[i] != col) { found = hits[i]; return true; }
            }
            found = null;
            return false;
        }

        // ------------------------------------------------------------------ physics
        void FixedUpdate()
        {
            if (Dead) return;
            float dt = Time.fixedDeltaTime;
            Vector2 v = Body.GetV();
            Vector2 p = Body.position;

            // ---- ground check
            grounded = false;
            groundMover = null;
            Collider2D g;
            if (Overlaps(p + new Vector2(0f, -0.04f), new Vector2(0.58f, 0.1f), out g))
            {
                var mv = g.GetComponent<Mover>();
                float platVy = mv != null ? mv.Velocity.y : 0f;
                if (v.y <= 0.5f + Mathf.Max(0f, platVy))
                {
                    grounded = true;
                    groundMover = mv;
                    var cr = g.GetComponent<Crumble>();
                    if (cr != null) cr.Touch();
                }
            }

            // ---- wall check
            wallDir = 0;
            Collider2D w;
            if (!grounded)
            {
                if (Overlaps(p + new Vector2(0.42f, 0.85f), new Vector2(0.1f, 0.9f), out w)) wallDir = 1;
                else if (Overlaps(p + new Vector2(-0.42f, 0.85f), new Vector2(0.1f, 0.9f), out w)) wallDir = -1;
            }

            // ---- landing
            if (grounded && !wasGrounded && lastVy < -6f)
            {
                visual.localScale = new Vector3(1.25f, 0.75f, 1f);
                Fx.Puff(p, 5, new Color(0.9f, 0.9f, 0.85f, 0.8f));
                if (lastVy < -12f) Sfx.Play(Sfx.I != null ? Sfx.I.Land : null, 0.6f);
            }

            if (grounded) { coyoteT = CoyoteTime; airJumps = 1; canDash = true; }
            else coyoteT -= dt;
            if (wallDir != 0) { airJumps = 1; canDash = true; }

            bufferT -= dt; wallLockT -= dt; dashCdT -= dt; hurtLockT -= dt; padBoostT -= dt;

            // ---- dash start
            if (dashQueued)
            {
                dashQueued = false;
                if (canDash && dashCdT <= 0f && hurtLockT <= 0f)
                {
                    dashT = DashTime;
                    dashCdT = DashCooldown;
                    canDash = grounded;
                    dashDir = Mathf.Abs(inputX) > 0.1f ? (int)Mathf.Sign(inputX) : Facing;
                    Facing = dashDir;
                    Sfx.Play(Sfx.I != null ? Sfx.I.Dash : null, 0.6f);
                    Fx.Puff(p + Vector2.up * 0.6f, 6, new Color(1f, 1f, 1f, 0.7f), 0.6f);
                }
            }

            float platVx = groundMover != null ? groundMover.Velocity.x : 0f;

            if (dashT > 0f)
            {
                dashT -= dt;
                v = new Vector2(dashDir * DashSpeed, 0f);
                Body.gravityScale = 0f;
                if (dashT <= 0f) v.x = dashDir * MaxSpeed;
            }
            else
            {
                // ---- horizontal
                float target = inputX * MaxSpeed + platVx;
                float rate;
                if (hurtLockT > 0f) rate = 8f;
                else if (grounded) rate = Mathf.Abs(inputX) > 0.01f ? GroundAccel : GroundDecel;
                else rate = Mathf.Abs(inputX) > 0.01f ? AirAccel : AirAccel * 0.35f;
                if (wallLockT > 0f) rate *= 0.15f;
                v.x = Mathf.MoveTowards(v.x, target, rate * dt);

                // stick to platforms moving down
                if (grounded && groundMover != null && groundMover.Velocity.y < 0f && bufferT <= 0f)
                    v.y = groundMover.Velocity.y;

                // ---- jumps
                if (bufferT > 0f && hurtLockT <= 0f)
                {
                    if (coyoteT > 0f)
                    {
                        float platVy = groundMover != null ? Mathf.Max(0f, groundMover.Velocity.y) : 0f;
                        v.y = JumpVel + platVy;
                        coyoteT = 0f; bufferT = 0f; grounded = false;
                        visual.localScale = new Vector3(0.75f, 1.3f, 1f);
                        Fx.Puff(p, 4, new Color(0.9f, 0.9f, 0.85f, 0.8f));
                        Sfx.Play(Sfx.I != null ? Sfx.I.Jump : null, 0.5f);
                    }
                    else if (wallDir != 0)
                    {
                        v = new Vector2(-wallDir * WallJumpX, WallJumpY);
                        wallLockT = WallJumpLock;
                        Facing = -wallDir;
                        bufferT = 0f;
                        visual.localScale = new Vector3(0.8f, 1.25f, 1f);
                        Fx.Puff(p + new Vector2(wallDir * 0.4f, 0.8f), 5, new Color(0.9f, 0.9f, 0.85f, 0.8f), 0.5f);
                        Sfx.Play(Sfx.I != null ? Sfx.I.WallJump : null, 0.5f);
                    }
                    else if (airJumps > 0)
                    {
                        airJumps--;
                        v.y = AirJumpVel;
                        bufferT = 0f;
                        visual.localScale = new Vector3(0.8f, 1.25f, 1f);
                        Fx.Ring(p + Vector2.up * 0.1f, new Color(1f, 1f, 1f, 0.8f));
                        Sfx.Play(Sfx.I != null ? Sfx.I.AirJump : null, 0.45f);
                    }
                }

                // ---- wall slide
                sliding = !grounded && wallDir != 0 && v.y < 0f && Mathf.Abs(inputX) > 0.1f && (int)Mathf.Sign(inputX) == wallDir;
                if (sliding)
                {
                    if (v.y < -WallSlideSpeed) v.y = -WallSlideSpeed;
                    if (Random.value < 0.2f) Fx.Puff(p + new Vector2(wallDir * 0.4f, 1.2f), 1, new Color(0.9f, 0.9f, 0.85f, 0.6f), 0.2f);
                }

                // ---- better gravity
                if (grounded) Body.gravityScale = RiseGravity;
                else if (v.y < 0f) Body.gravityScale = FallGravity;
                else if (!jumpHeld && padBoostT <= 0f && wallLockT <= 0f) Body.gravityScale = LowJumpGravity;
                else Body.gravityScale = RiseGravity;

                if (v.y < -MaxFall) v.y = -MaxFall;
            }

            Body.SetV(v);

            if (dashT <= 0f && wallLockT <= 0f && hurtLockT <= 0f && Mathf.Abs(inputX) > 0.1f)
                Facing = inputX > 0f ? 1 : -1;
            if (sliding) Facing = -wallDir;

            wasGrounded = grounded;
            lastVy = v.y;

            var gm = GameManager.I;
            if (gm != null)
            {
                if (gm.Dino != null) gm.Dino.Record(Body.position);
                if (gm.Data != null && Body.position.y < gm.Data.KillY) gm.OnPlayerFell();
            }
        }

        // ------------------------------------------------------------------ visuals
        void Animate()
        {
            float dt = Time.deltaTime;
            animT += dt;
            Vector2 v = Body != null ? Body.GetV() : Vector2.zero;
            float relVx = v.x - (groundMover != null ? groundMover.Velocity.x : 0f);

            Sprite s;
            if (!grounded) s = sliding ? frames[0] : frames[3];
            else if (Mathf.Abs(relVx) > 0.6f) s = ((int)(animT * 11f) % 2 == 0) ? frames[1] : frames[2];
            else s = frames[0];
            if (dashT > 0f) s = frames[1];
            sr.sprite = s;
            sr.flipX = Facing < 0;

            visual.localScale = Vector3.Lerp(visual.localScale, Vector3.one, 12f * dt);
            visual.localRotation = Quaternion.Euler(0f, 0f, dashT > 0f ? -dashDir * 12f : 0f);

            invulnT -= dt;
            bool blink = invulnT > 0f && ((int)(invulnT * 16f)) % 2 == 0;
            sr.enabled = !Dead && !blink;
            sr.color = hurtLockT > 0f ? new Color(1f, 0.45f, 0.45f) : Color.white;

            if (dashT > 0f)
            {
                ghostT -= dt;
                if (ghostT <= 0f)
                {
                    ghostT = 0.025f;
                    Fx.Ghost(s, visual.position, sr.flipX, new Color(0.5f, 0.8f, 1f, 0.6f));
                }
            }
        }

        // ------------------------------------------------------------------ health
        public void Hurt(int dmg, Vector2 from, string source = "parkour")
        {
            if (Dead || invulnT > 0f) return;
            LastDamageSource = source;
            if (GameManager.I != null && GameManager.I.State != GameState.Playing) return;
            HP = Mathf.Max(0, HP - dmg);
            invulnT = 1.1f;
            hurtLockT = 0.25f;
            dashT = 0f;
            Vector2 center = Body.position + Vector2.up * 0.8f;
            float kx = Mathf.Sign(Body.position.x - from.x);
            Body.SetV(new Vector2(kx * 7f, 11f));
            Fx.Blood(center, center - from, 26);
            Sfx.Play(Sfx.I != null ? Sfx.I.Hurt : null, 0.7f);
            if (GameManager.I != null) GameManager.I.OnPlayerHurt(dmg);
            if (HP <= 0) Die();
        }

        /// <summary>Fell into a pit. Returns true if still alive.</summary>
        public bool FallDamage(int dmg)
        {
            if (Dead) return false;
            HP = Mathf.Max(0, HP - dmg);
            LastDamageSource = "fall";
            Sfx.Play(Sfx.I != null ? Sfx.I.Hurt : null, 0.7f);
            if (HP <= 0) { Die(); return false; }
            return true;
        }

        void Die()
        {
            Dead = true;
            HP = 0;
            Vector2 c = Body.position + Vector2.up * 0.8f;
            Fx.Blood(c, Vector2.up, 70, 1.4f);
            Body.SetV(Vector2.zero);
            Body.simulated = false;
            sr.enabled = false;
            Sfx.Play(Sfx.I != null ? Sfx.I.Die : null, 0.8f, 0f);
            if (GameManager.I != null) GameManager.I.OnPlayerDied();
        }

        public void HealBy(int amount)
        {
            if (Dead) return;
            HP = Mathf.Min(MaxHP, HP + amount);
        }

        public void Bounce(float vy)
        {
            if (Dead) return;
            dashT = 0f;
            padBoostT = 0.5f;
            airJumps = 1;
            canDash = true;
            var v = Body.GetV();
            v.y = vy;
            Body.SetV(v);
            visual.localScale = new Vector3(0.7f, 1.35f, 1f);
        }

        public void Respawn(Vector2 at)
        {
            Body.position = at;
            transform.position = at;
            Body.SetV(Vector2.zero);
            invulnT = 1.2f;
            dashT = 0f;
            bufferT = 0f;
            Fx.Sparkle(at + Vector2.up * 0.8f, Color.white, 14);
        }
    }
}
