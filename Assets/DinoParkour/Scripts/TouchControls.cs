using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace DinoParkour
{
    /// <summary>
    /// On-screen buttons for phones/tablets (multi-touch: hold RIGHT and tap JUMP at the same time).
    /// In the Editor you can click them with the mouse to test. GInput reads these states.
    /// Layout is in the same 720-px-tall virtual space as the HUD.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class TouchControls : MonoBehaviour
    {
        public static TouchControls I;

        public static bool Left, Right, JumpHeld, JumpDown, DashDown, PauseDown;
        public static bool Enabled = true;

        public struct Btn { public Vector2 c; public float r; public string label; }
        public Btn BLeft, BRight, BJump, BDash, BPause;

        bool prevJump, prevDash, prevPause;
        float vw, vh;

        /// <summary>UI scale shared by HUD, menus and touch buttons. Works in portrait and landscape:
        /// the virtual canvas is always at least 1000 x 720.</summary>
        public static float UIScale { get { return Mathf.Max(0.01f, Mathf.Min(Screen.width / 1000f, Screen.height / 720f)); } }

        public static bool DeviceHasTouch
        {
            get
            {
                if (Application.isMobilePlatform) return true;
#if ENABLE_INPUT_SYSTEM
                return Touchscreen.current != null;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.touchSupported;
#else
                return false;
#endif
            }
        }

        void Awake()
        {
            I = this;
            Enabled = PlayerPrefs.GetInt("dp_touch", DeviceHasTouch ? 1 : 0) == 1;
        }

        public static void SetEnabled(bool on)
        {
            Enabled = on;
            PlayerPrefs.SetInt("dp_touch", on ? 1 : 0);
            PlayerPrefs.Save();
        }

        void Layout()
        {
            float scale = UIScale;
            vw = Screen.width / scale;
            vh = Screen.height / scale;
            bool portrait = Screen.height > Screen.width;
            float lift = portrait ? 60f : 0f;   // keep thumbs off the very bottom edge in portrait
            BLeft = new Btn { c = new Vector2(115f, vh - 115f - lift), r = 72f, label = "<" };
            BRight = new Btn { c = new Vector2(285f, vh - 115f - lift), r = 72f, label = ">" };
            BJump = new Btn { c = new Vector2(vw - 125f, vh - 130f - lift), r = 86f, label = "JUMP" };
            BDash = new Btn { c = new Vector2(vw - 310f, vh - 85f - lift), r = 60f, label = "DASH" };
            BPause = new Btn { c = new Vector2(vw - 52f, 168f), r = 36f, label = "II" };
        }

        static bool Inside(Btn b, Vector2 v, float slack) { return (v - b.c).sqrMagnitude <= (b.r * slack) * (b.r * slack); }

        void Press(Vector2 screenPos, ref bool l, ref bool r, ref bool j, ref bool d, ref bool p)
        {
            float scale = UIScale;
            var v = new Vector2(screenPos.x / scale, vh - screenPos.y / scale);
            if (Inside(BLeft, v, 1.25f)) l = true;
            else if (Inside(BRight, v, 1.25f)) r = true;
            if (Inside(BJump, v, 1.2f)) j = true;
            else if (Inside(BDash, v, 1.2f)) d = true;
            if (Inside(BPause, v, 1.3f)) p = true;
        }

        void Update()
        {
            Layout();
            bool l = false, r = false, j = false, d = false, p = false;

            if (Enabled)
            {
#if ENABLE_INPUT_SYSTEM
                var ts = Touchscreen.current;
                if (ts != null)
                {
                    foreach (TouchControl t in ts.touches)
                        if (t.press.isPressed) Press(t.position.ReadValue(), ref l, ref r, ref j, ref d, ref p);
                }
                var m = Mouse.current;
                if (m != null && m.leftButton.isPressed && (ts == null || !ts.press.isPressed))
                    Press(m.position.ReadValue(), ref l, ref r, ref j, ref d, ref p);
#elif ENABLE_LEGACY_INPUT_MANAGER
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    if (t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled) Press(t.position, ref l, ref r, ref j, ref d, ref p);
                }
                if (Input.touchCount == 0 && Input.GetMouseButton(0)) Press(Input.mousePosition, ref l, ref r, ref j, ref d, ref p);
#endif
            }

            Left = l;
            Right = r;
            JumpHeld = j;
            JumpDown = j && !prevJump;
            DashDown = d && !prevDash;
            PauseDown = p && !prevPause;
            prevJump = j;
            prevDash = d;
            prevPause = p;
        }
    }
}
