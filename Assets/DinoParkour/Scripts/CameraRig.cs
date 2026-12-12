using System.Collections.Generic;
using UnityEngine;

namespace DinoParkour
{
    /// <summary>Smooth follow camera with look-ahead, screen shake and parallax background.</summary>
    public class CameraRig : MonoBehaviour
    {
        class Layer { public Transform t; public float fx, fy, oy; }

        public Transform Target;
        Camera cam;
        Vector3 basePos, vel;
        float trauma, lookX;
        readonly List<Layer> layers = new List<Layer>();
        SpriteRenderer sky;
        Transform orb;

        void Awake()
        {
            cam = GetComponent<Camera>();
            basePos = transform.position;
        }

        public void Shake(float amount) { trauma = Mathf.Min(1f, trauma + amount); }

        public void Snap()
        {
            if (Target == null) return;
            basePos = Desired();
            vel = Vector3.zero;
            transform.position = basePos;
            UpdateLayers();
        }

        Vector3 Desired()
        {
            Vector2 tp = Target.position;
            var gm = GameManager.I;
            int facing = gm != null && gm.Player != null ? gm.Player.Facing : 1;
            lookX = Mathf.MoveTowards(lookX, facing * 2.2f, 5f * Time.deltaTime);
            var d = new Vector3(tp.x + lookX, tp.y + 1.8f, -10f);
            if (gm != null && gm.Data != null)
            {
                float minY = gm.Data.KillY + (cam != null ? cam.orthographicSize : 7.5f) - 1f;
                if (d.y < minY) d.y = minY;
            }
            return d;
        }

        void LateUpdate()
        {
            // portrait or landscape: always show at least ~14 units of width so you can see what's coming
            if (cam != null && cam.aspect > 0f) cam.orthographicSize = Mathf.Max(7.5f, 7f / cam.aspect);
            if (Target != null)
                basePos = Vector3.SmoothDamp(basePos, Desired(), ref vel, 0.14f);

            trauma = Mathf.Max(0f, trauma - Time.deltaTime * 1.8f);
            float s = trauma * trauma;
            float t = Time.time * 28f;
            var off = new Vector3((Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f, 0f) * s * 0.7f;
            transform.position = basePos + off;
            transform.rotation = Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t * 0.5f, 5f) - 0.5f) * s * 4f);
            UpdateLayers();
        }

        void UpdateLayers()
        {
            foreach (var l in layers)
            {
                if (l.t == null) continue;
                l.t.position = new Vector3(basePos.x * l.fx, basePos.y * l.fy + l.oy, 0f);
            }
            if (sky != null && cam != null)
            {
                float h = cam.orthographicSize * 2f + 2f;
                float w = h * cam.aspect + 2f;
                sky.transform.localScale = new Vector3(w, h / 64f, 1f);
                if (orb != null) orb.localPosition = new Vector3(cam.orthographicSize * cam.aspect * 0.62f, cam.orthographicSize * 0.56f, 29f);
            }
        }

        /// <summary>Builds sky, sun/moon, clouds and two hill layers for the level theme.</summary>
        public void SetupBackground(Theme th, Transform levelRoot)
        {
            layers.Clear();
            if (sky == null)
            {
                var sg = new GameObject("Sky");
                sg.transform.SetParent(transform, false);
                sg.transform.localPosition = new Vector3(0f, 0f, 30f);
                sky = Pix.AddSR(sg, Pix.SkyGradient(th), -100);
                var og = new GameObject("SunMoon");
                og.transform.SetParent(transform, false);
                orb = og.transform;
                Pix.AddSR(og, Pix.Orb(false), -98);
            }
            sky.sprite = Pix.SkyGradient(th);
            orb.GetComponent<SpriteRenderer>().sprite = Pix.Orb(th.Night);
            if (cam != null) cam.backgroundColor = th.SkyBottom;

            const float W = 1400f;
            AddHills(levelRoot, Pix.Hills(th.HillFar, 1, "far" + th.Index), th.HillFar, W, -92, 0.82f, 0.9f, -3.5f);
            AddHills(levelRoot, Pix.Hills(th.HillNear, 4, "near" + th.Index), th.HillNear, W, -88, 0.62f, 0.8f, -5.0f);

            // clouds
            var cl = new GameObject("Clouds");
            cl.transform.SetParent(levelRoot, false);
            var rnd = new System.Random(th.Index * 31 + 7);
            for (int i = 0; i < 70; i++)
            {
                var c = new GameObject("Cloud");
                c.transform.SetParent(cl.transform, false);
                c.transform.localPosition = new Vector3(-60f + i * 13f + (float)rnd.NextDouble() * 6f, 3f + (float)rnd.NextDouble() * 5f, 0f);
                float sc = 0.7f + (float)rnd.NextDouble() * 0.8f;
                c.transform.localScale = new Vector3(sc, sc, 1f);
                var sr = Pix.AddSR(c, Pix.Cloud(), -95);
                sr.color = new Color(th.Cloud.r, th.Cloud.g, th.Cloud.b, th.Night ? 0.35f : 0.85f);
            }
            layers.Add(new Layer { t = cl.transform, fx = 0.9f, fy = 0.95f, oy = 0f });

            // stars at night
            if (th.Night)
            {
                var st = new GameObject("Stars");
                st.transform.SetParent(levelRoot, false);
                for (int i = 0; i < 260; i++)
                {
                    var s = new GameObject("Star");
                    s.transform.SetParent(st.transform, false);
                    s.transform.localPosition = new Vector3(-80f + (float)rnd.NextDouble() * 900f, -2f + (float)rnd.NextDouble() * 14f, 0f);
                    var sr = Pix.AddSR(s, Pix.Square(), -97);
                    sr.color = new Color(1f, 1f, 0.9f, 0.4f + (float)rnd.NextDouble() * 0.6f);
                }
                layers.Add(new Layer { t = st.transform, fx = 0.97f, fy = 0.98f, oy = 0f });
            }
            UpdateLayers();
        }

        void AddHills(Transform parent, Sprite s, Color fill, float width, int order, float fx, float fy, float oy)
        {
            var g = new GameObject("Hills");
            g.transform.SetParent(parent, false);
            var top = new GameObject("Top");
            top.transform.SetParent(g.transform, false);
            Pix.AddTiled(top, s, order, new Vector2(width, s.bounds.size.y));
            top.transform.localPosition = Vector3.zero; // pivot is bottom-centre
            var below = new GameObject("Fill");
            below.transform.SetParent(g.transform, false);
            var fs = Pix.AddSR(below, Pix.WhiteUnit(), order);
            fs.color = fill;
            below.transform.localPosition = new Vector3(0f, -20f + 0.05f, 0f);
            below.transform.localScale = new Vector3(width, 40f, 1f);
            layers.Add(new Layer { t = g.transform, fx = fx, fy = fy, oy = oy });
        }
    }
}
