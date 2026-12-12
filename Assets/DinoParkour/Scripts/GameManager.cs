using UnityEngine;

namespace DinoParkour
{
    public enum GameState { Menu, LevelSelect, Playing, Paused, LevelComplete, GameOver, Online, Leaderboard }

    /// <summary>
    /// Boots the whole game automatically when you press Play in ANY scene (no setup needed),
    /// runs the game states, saves progress and draws the HUD / menus.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I;
        public const int LevelCount = 100;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("DinoParkour Game");
            DontDestroyOnLoad(go);
            go.AddComponent<GameManager>();
        }

        public GameState State { get; private set; }
        public int Level { get; private set; }
        public Player Player { get; private set; }
        public Dino Dino { get; private set; }
        public LevelData Data { get; private set; }
        public CameraRig Rig { get; private set; }
        public Transform LevelRoot { get; private set; }

        public float LevelTime;
        public int LevelDrops;

        Vector2 respawn;
        int unlocked, totalDrops, page;
        float deathTimer = -1f, stateTime, hurtFlash, bannerT, bannerDur;
        string banner;
        Color bannerColor;
        bool newBest;

        // GUI
        Texture2D white, dropTex, dropEmptyTex, vignetteTex, btnTex, btnHoverTex, btnLockTex, circleTex;
        GUIStyle sField;
        float uiScale = 1f;

        // online
        string loginUser = "", loginPass = "", serverField = "", onlineMsg = "";
        bool onlineBusy, onlineOk;
        string runOnlineMsg = "";
        bool boardGlobal = true;
        int boardLevel = 1;
        string boardMsg = "";
        GlobalRow[] globalRows;
        LevelRes levelBoard;
        GUIStyle sTitle, sBig, sMid, sText, sSmall, sHud, sButton, sButtonSmall;
        bool stylesReady;
        float vw, vh;

        // ------------------------------------------------------------------ setup
        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            Application.targetFrameRate = 60;
            // phones: never dim the screen mid-run, and turn with the device (portrait <-> landscape)
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = true;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
            gameObject.AddComponent<Sfx>();
            gameObject.AddComponent<TouchControls>();
            gameObject.AddComponent<Api>();
            serverField = Api.I.ServerUrl;
            loginUser = Api.I.Username;
            SetupCamera();

            unlocked = Mathf.Clamp(PlayerPrefs.GetInt("dp_unlocked", 1), 1, LevelCount);
            totalDrops = PlayerPrefs.GetInt("dp_drops", 0);

            white = Pix.SolidTex(Color.white);
            dropTex = Pix.DropTexture(false);
            dropEmptyTex = Pix.DropTexture(true);
            vignetteTex = Pix.Vignette();
            btnTex = Pix.SolidTex(new Color(0.85f, 0.18f, 0.18f));
            btnHoverTex = Pix.SolidTex(new Color(1f, 0.35f, 0.25f));
            btnLockTex = Pix.SolidTex(new Color(0.25f, 0.25f, 0.28f));
            circleTex = Pix.CircleTex();

            LoadLevel(unlocked, false);
            State = GameState.Menu;
            Sfx.MusicOn(true);
        }

        void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var cg = new GameObject("Main Camera");
                cg.tag = "MainCamera";
                cam = cg.AddComponent<Camera>();
            }
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            cam.orthographic = true;
            cam.orthographicSize = 7.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.transform.position = new Vector3(0f, 2f, -10f);
            cam.transform.rotation = Quaternion.identity;
            DontDestroyOnLoad(cam.gameObject);
            Rig = cam.GetComponent<CameraRig>();
            if (Rig == null) Rig = cam.gameObject.AddComponent<CameraRig>();
        }

        // ------------------------------------------------------------------ levels
        public void LoadLevel(int n, bool play)
        {
            Time.timeScale = 1f;
            n = Mathf.Clamp(n, 1, LevelCount);
            if (LevelRoot != null) Destroy(LevelRoot.gameObject);
            Level = n;
            LevelRoot = new GameObject("Level " + n).transform;

            Data = LevelBuilder.Build(n, LevelRoot);
            Rig.SetupBackground(Data.Theme, LevelRoot);
            Player = Player.Create(Data.Start, LevelRoot);
            Dino = Dino.Create(LevelRoot, Player, n);
            Dino.ResetBehind(Data.Start);

            respawn = Data.Start;
            LevelTime = 0f;
            LevelDrops = 0;
            deathTimer = -1f;
            newBest = false;
            Rig.Target = Player.transform;
            Rig.Snap();

            Player.ControlsEnabled = play;
            Dino.Active = play;
            stateTime = 0f;
            if (play)
            {
                State = GameState.Playing;
                Banner("RUN!!!", new Color(1f, 0.3f, 0.2f), 1.6f);
                Dino.IntroRoar();
                Rig.Shake(0.5f);
            }
        }

        void SetState(GameState s)
        {
            State = s;
            stateTime = 0f;
            Time.timeScale = s == GameState.Paused ? 0f : 1f;
        }

        public void NextLevel() { LoadLevel(Mathf.Min(Level + 1, LevelCount), true); }

        public void CollectDrop() { LevelDrops++; }

        public void SetCheckpoint(Vector3 p)
        {
            respawn = p;
            Banner("CHECKPOINT!", new Color(0.3f, 1f, 0.4f), 1.2f);
        }

        public void Banner(string text, Color c, float dur)
        {
            if (bannerT > 0.3f && text != "CHECKPOINT!" && text != "RUN!!!") return; // don't spam over important banners
            banner = text;
            bannerColor = c;
            bannerT = bannerDur = dur;
        }

        public void OnPlayerHurt(int dmg)
        {
            hurtFlash = 0.35f;
            Rig.Shake(0.4f);
        }

        public void OnPlayerFell()
        {
            if (Player == null || Player.Dead || State != GameState.Playing) return;
            Rig.Shake(0.5f);
            hurtFlash = 0.4f;
            if (Player.FallDamage(25))
            {
                Player.Respawn(respawn);
                Dino.ResetBehind(respawn);
                Rig.Snap();
                Banner("OUCH!  -25 HP", new Color(1f, 0.25f, 0.25f), 1.2f);
            }
        }

        public void OnPlayerDied()
        {
            if (Api.I != null && Player != null) Api.I.SubmitDeath(Level, Player.LastDamageSource);
            deathTimer = 1.6f;
            Rig.Shake(0.7f);
        }

        public void CompleteLevel()
        {
            if (State != GameState.Playing) return;
            Player.ControlsEnabled = false;
            Dino.Active = false;
            Dino.Frustrated = true;
            totalDrops += LevelDrops;
            if (Level + 1 > unlocked) unlocked = Mathf.Min(Level + 1, LevelCount);
            string key = "dp_best_" + Level;
            float best = PlayerPrefs.GetFloat(key, 0f);
            if (best <= 0f || LevelTime < best) { PlayerPrefs.SetFloat(key, LevelTime); newBest = true; }
            PlayerPrefs.SetInt("dp_unlocked", unlocked);
            PlayerPrefs.SetInt("dp_drops", totalDrops);
            PlayerPrefs.Save();
            SubmitRunOnline();
            Sfx.Play(Sfx.I != null ? Sfx.I.Win : null, 0.8f, 0f);
            Sfx.Play(Sfx.I != null ? Sfx.I.Roar : null, 0.5f, 0f);
            SetState(GameState.LevelComplete);
        }

        void SubmitRunOnline()
        {
            if (Api.I == null || !Api.I.LoggedIn) { runOnlineMsg = "Log in on the ONLINE screen to get ranked on the leaderboard."; return; }
            runOnlineMsg = "Uploading your time...";
            int lvl = Level;
            Api.I.SubmitRun(lvl, LevelTime, LevelDrops, Data.TotalDrops, Player.HP, (res, err) =>
            {
                if (res == null) { runOnlineMsg = "Online: " + err; return; }
                runOnlineMsg = "Online rank #" + res.rank + " on level " + lvl + (res.newBest ? "   - new personal best!" : "");
                if (res.unlocked > unlocked) { unlocked = Mathf.Min(res.unlocked, LevelCount); PlayerPrefs.SetInt("dp_unlocked", unlocked); PlayerPrefs.Save(); }
            });
        }

        void OpenLeaderboard()
        {
            boardLevel = Mathf.Clamp(Level, 1, LevelCount);
            SetState(GameState.Leaderboard);
            RefreshBoard();
        }

        void RefreshBoard()
        {
            boardMsg = "Loading...";
            if (boardGlobal)
                Api.I.GlobalBoard((rows, err) => { globalRows = rows; boardMsg = err ?? (rows.Length == 0 ? "No players yet - be the first!" : ""); });
            else
                Api.I.LevelBoard(boardLevel, (res, err) => { levelBoard = res; boardMsg = err ?? (res.rows.Length == 0 ? "Nobody cleared this level yet." : ""); });
        }

        void DoLogin(bool register)
        {
            if (onlineBusy) return;
            Api.I.SetServer(serverField);
            serverField = Api.I.ServerUrl;
            onlineBusy = true;
            onlineOk = false;
            onlineMsg = register ? "Creating account..." : "Logging in...";
            Api.I.Login(loginUser.Trim(), loginPass, register, (ok, msg, user) =>
            {
                onlineBusy = false;
                onlineOk = ok;
                onlineMsg = msg;
                if (ok)
                {
                    loginPass = "";
                    // keep whichever progress is further: this device or the account
                    if (user.unlocked > unlocked) { unlocked = Mathf.Min(user.unlocked, LevelCount); PlayerPrefs.SetInt("dp_unlocked", unlocked); PlayerPrefs.Save(); }
                }
            });
        }

        // ------------------------------------------------------------------ loop
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            stateTime += dt;
            bannerT -= dt;
            hurtFlash -= dt;

            switch (State)
            {
                case GameState.Playing:
                    if (!Player.Dead) LevelTime += Time.deltaTime;
                    if (GInput.PausePressed()) SetState(GameState.Paused);
                    else if (GInput.RestartPressed()) LoadLevel(Level, true);
                    if (deathTimer > 0f)
                    {
                        deathTimer -= Time.deltaTime;
                        if (deathTimer <= 0f)
                        {
                            Sfx.Play(Sfx.I != null ? Sfx.I.Lose : null, 0.7f, 0f);
                            SetState(GameState.GameOver);
                        }
                    }
                    break;
                case GameState.Paused:
                    if (GInput.PausePressed()) SetState(GameState.Playing);
                    break;
                case GameState.LevelComplete:
                    if (stateTime > 0.8f && GInput.ConfirmPressed()) NextLevel();
                    break;
                case GameState.GameOver:
                    if (stateTime > 0.5f && (GInput.ConfirmPressed() || GInput.RestartPressed())) LoadLevel(Level, true);
                    break;
                case GameState.Menu:
                    if (stateTime > 0.3f && GInput.ConfirmPressed()) LoadLevel(unlocked, true);
                    break;
                case GameState.LevelSelect:
                case GameState.Online:
                case GameState.Leaderboard:
                    if (GInput.PausePressed()) SetState(GameState.Menu);
                    break;
            }
        }

        // ------------------------------------------------------------------ GUI
        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            sTitle = new GUIStyle(GUI.skin.label) { fontSize = 78, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            sBig = new GUIStyle(sTitle) { fontSize = 52 };
            sMid = new GUIStyle(sTitle) { fontSize = 32 };
            sText = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            sSmall = new GUIStyle(sText) { fontSize = 17 };
            sHud = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            sButton = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            sButton.normal.background = btnTex;
            sButton.hover.background = btnHoverTex;
            sButton.active.background = btnHoverTex;
            sButton.normal.textColor = Color.white;
            sButton.hover.textColor = Color.white;
            sButton.active.textColor = Color.yellow;
            sButtonSmall = new GUIStyle(sButton) { fontSize = 20 };
            sField = new GUIStyle(GUI.skin.textField) { fontSize = 26, alignment = TextAnchor.MiddleLeft };
            sField.padding = new RectOffset(12, 12, 6, 6);
        }

        void Shadow(Rect r, string text, GUIStyle st, Color c)
        {
            var old = st.normal.textColor;
            st.normal.textColor = new Color(0f, 0f, 0f, 0.75f * c.a);
            GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), text, st);
            st.normal.textColor = c;
            GUI.Label(r, text, st);
            st.normal.textColor = old;
        }

        void Box(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        bool Button(Rect r, string text, GUIStyle st = null)
        {
            if (GUI.Button(r, text, st ?? sButton))
            {
                Sfx.Play(Sfx.I != null ? Sfx.I.Click : null, 0.8f, 0f);
                return true;
            }
            return false;
        }

        static string FormatTime(float t)
        {
            int m = (int)(t / 60f);
            return string.Format("{0:00}:{1:00.0}", m, t - m * 60f);
        }

        void OnGUI()
        {
            EnsureStyles();
            float scale = TouchControls.UIScale;   // same scale in portrait and landscape
            uiScale = scale;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            vw = Screen.width / scale;
            vh = Screen.height / scale;

            if (State == GameState.Playing || State == GameState.Paused) DrawHud();

            switch (State)
            {
                case GameState.Menu: DrawMenu(); break;
                case GameState.LevelSelect: DrawLevelSelect(); break;
                case GameState.Paused: DrawPause(); break;
                case GameState.LevelComplete: DrawComplete(); break;
                case GameState.GameOver: DrawGameOver(); break;
                case GameState.Online: DrawOnline(); break;
                case GameState.Leaderboard: DrawLeaderboard(); break;
            }
        }

        void DrawHud()
        {
            // red danger vignette: dino close + damage flash
            float danger = Dino != null && Dino.Active ? Mathf.Clamp01((7f - Dino.Gap) / 4.5f) * 0.55f : 0f;
            danger *= 0.75f + 0.25f * Mathf.Sin(Time.time * 10f);
            float a = Mathf.Clamp01(danger + Mathf.Max(0f, hurtFlash) * 2f);
            if (a > 0.01f)
            {
                var old = GUI.color;
                GUI.color = new Color(0.9f, 0f, 0f, a);
                GUI.DrawTexture(new Rect(0, 0, vw, vh), vignetteTex);
                GUI.color = old;
            }

            // health as blood drops
            Box(new Rect(12, 12, 372, 92), new Color(0f, 0f, 0f, 0.45f));
            int hp = Player != null ? Player.HP : 0;
            for (int i = 0; i < 10; i++)
            {
                var r = new Rect(22 + i * 35, 20, 28, 36);
                GUI.DrawTexture(r, dropEmptyTex);
                float f = Mathf.Clamp01((hp - i * 10) / 10f);
                if (f > 0f)
                    GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y + r.height * (1f - f), r.width, r.height * f), dropTex, new Rect(0f, 0f, 1f, f));
            }
            Box(new Rect(22, 66, 260, 14), new Color(0.2f, 0.05f, 0.05f, 0.9f));
            Box(new Rect(22, 66, 260 * hp / (float)Player.MaxHP, 14), new Color(0.9f, 0.1f, 0.15f, 1f));
            Shadow(new Rect(292, 58, 90, 30), "HP " + hp, sHud, Color.white);

            // level name
            Shadow(new Rect(vw / 2 - 300, 10, 600, 40), "LEVEL " + Level, sMid, Color.white);
            Shadow(new Rect(vw / 2 - 300, 46, 600, 30), "World " + Data.Theme.World + " - " + Data.Theme.Name, sSmall, new Color(1f, 0.9f, 0.6f));

            // right panel
            Box(new Rect(vw - 292, 12, 280, 110), new Color(0f, 0f, 0f, 0.45f));
            GUI.DrawTexture(new Rect(vw - 280, 22, 22, 28), dropTex);
            Shadow(new Rect(vw - 250, 20, 230, 32), "x " + LevelDrops + " / " + Data.TotalDrops, sHud, Color.white);
            Shadow(new Rect(vw - 280, 52, 260, 32), "TIME  " + FormatTime(LevelTime), sHud, Color.white);
            if (Dino != null)
            {
                float g = Mathf.Max(0f, Dino.Gap - 1.5f);
                Color dc = g < 3f ? new Color(1f, 0.3f, 0.2f) : (g < 7f ? new Color(1f, 0.8f, 0.2f) : new Color(0.5f, 1f, 0.5f));
                Shadow(new Rect(vw - 280, 84, 260, 32), "DINO  " + g.ToString("0.0") + " m behind", sHud, dc);
            }

            if (TouchControls.Enabled && TouchControls.I != null && State == GameState.Playing) DrawTouchButtons();

            // tutorial hints
            if (TouchControls.Enabled && Level <= 2 && LevelTime < 12f)
                Shadow(new Rect(vw / 2 - 450, vh * 0.62f, 900, 60),
                    "Hold  <  >  to run   |   JUMP (tap again in the air = double jump)   |   DASH\nJump while touching a wall = wall-jump",
                    sSmall, new Color(1f, 1f, 1f, Mathf.Clamp01(12f - LevelTime)));
            else if (Level <= 2 && LevelTime < 12f)
                Shadow(new Rect(vw / 2 - 450, vh - 70, 900, 50),
                    "A/D or Arrows = run   |   SPACE = jump (press again in the air = double jump)   |   SHIFT = dash   |   Jump at walls = wall-jump",
                    sSmall, new Color(1f, 1f, 1f, Mathf.Clamp01(12f - LevelTime)));
            else if (Level == 6 && LevelTime < 10f)
                Shadow(new Rect(vw / 2 - 450, vh - 70, 900, 50), "NEW: wall-jump shafts!  Hold toward a wall to slide, press SPACE to kick off it.", sSmall, Color.white);

            // banner
            if (bannerT > 0f && !string.IsNullOrEmpty(banner))
            {
                float k = 1f - bannerT / bannerDur;
                float pop = k < 0.15f ? Mathf.Lerp(1.6f, 1f, k / 0.15f) : 1f;
                var c = new Color(bannerColor.r, bannerColor.g, bannerColor.b, Mathf.Clamp01(bannerT * 3f));
                var m = GUI.matrix;
                Vector2 pivot = new Vector2(vw / 2f, vh * 0.3f);
                GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), pivot * uiScale);
                Shadow(new Rect(vw / 2 - 400, vh * 0.3f - 50, 800, 100), banner, sBig, c);
                GUI.matrix = m;
            }
        }

        void DrawTouchButtons()
        {
            var t = TouchControls.I;
            TouchBtn(t.BLeft, TouchControls.Left);
            TouchBtn(t.BRight, TouchControls.Right);
            TouchBtn(t.BJump, TouchControls.JumpHeld);
            TouchBtn(t.BDash, false);
            TouchBtn(t.BPause, false);
        }

        void TouchBtn(TouchControls.Btn b, bool down)
        {
            var r = new Rect(b.c.x - b.r, b.c.y - b.r, b.r * 2f, b.r * 2f);
            var old = GUI.color;
            GUI.color = down ? new Color(1f, 0.35f, 0.3f, 0.75f) : new Color(1f, 1f, 1f, 0.22f);
            GUI.DrawTexture(r, circleTex);
            GUI.color = old;
            Shadow(r, b.label, b.label.Length > 2 ? sText : sMid, new Color(1f, 1f, 1f, 0.9f));
        }

        void Dim(float a) { Box(new Rect(0, 0, vw, vh), new Color(0f, 0f, 0f, a)); }

        void DrawMenu()
        {
            Dim(0.45f);
            float cx = vw / 2f;
            float bob = Mathf.Sin(Time.time * 2f) * 6f;
            Shadow(new Rect(cx - 500, 50 + bob, 1000, 100), "DINO PARKOUR", sTitle, new Color(1f, 0.85f, 0.2f));
            Shadow(new Rect(cx - 500, 140, 1000, 40), "Keep running... the red T-Rex BITES.", sText, Color.white);

            float y = 200f;
            if (Button(new Rect(cx - 170, y, 340, 58), unlocked > 1 ? "CONTINUE  -  LEVEL " + unlocked : "PLAY")) LoadLevel(unlocked, true);
            if (Button(new Rect(cx - 170, y + 68, 340, 58), "LEVEL SELECT")) { page = (unlocked - 1) / 10; SetState(GameState.LevelSelect); }
            string online = Api.I != null && Api.I.LoggedIn ? "ONLINE: " + Api.I.Username : "ONLINE (LOG IN)";
            if (Button(new Rect(cx - 170, y + 136, 340, 58), online)) { onlineMsg = ""; SetState(GameState.Online); }
            if (Button(new Rect(cx - 170, y + 204, 340, 58), "LEADERBOARD")) OpenLeaderboard();
            if (Button(new Rect(cx - 170, y + 272, 165, 50), TouchControls.Enabled ? "TOUCH: ON" : "TOUCH: OFF", sButtonSmall))
                TouchControls.SetEnabled(!TouchControls.Enabled);
            if (Button(new Rect(cx + 5, y + 272, 165, 50), "QUIT", sButtonSmall)) Application.Quit();

            Shadow(new Rect(cx - 400, y + 335, 800, 30), "Blood drops: " + totalDrops + "      Levels unlocked: " + unlocked + " / " + LevelCount, sText, new Color(1f, 0.6f, 0.6f));
            Shadow(new Rect(cx - 460, y + 372, 920, 70), TouchControls.Enabled
                ? "Touch: hold < > to run, JUMP (again in air = double jump), DASH. Jump at a wall = wall-jump.\nTurn your phone - the game works upright or sideways."
                : "A / D  or  Arrows: run      SPACE / W: jump  (again in the air = double jump)\nSHIFT / K: dash      Jump against a wall: wall-jump      ESC: pause      R: restart",
                sSmall, new Color(0.9f, 0.9f, 0.9f));
            if (!TouchControls.Enabled)
                Shadow(new Rect(cx - 300, vh - 40, 600, 30), "Press ENTER to play", sSmall, new Color(1f, 1f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.time * 4f)));
        }

        void DrawOnline()
        {
            Dim(0.65f);
            float cx = vw / 2f;
            Shadow(new Rect(cx - 500, 40, 1000, 70), "ONLINE", sBig, new Color(1f, 0.85f, 0.2f));

            if (Api.I.LoggedIn)
            {
                Shadow(new Rect(cx - 450, 130, 900, 50), "Logged in as  " + Api.I.Username, sMid, new Color(0.4f, 1f, 0.45f));
                Shadow(new Rect(cx - 450, 190, 900, 80), "Your finished levels are uploaded to the leaderboard automatically.\nSee them on the website: " + Api.I.ServerUrl, sText, Color.white);
                if (Button(new Rect(cx - 170, 300, 340, 58), "LEADERBOARD")) OpenLeaderboard();
                if (Button(new Rect(cx - 170, 370, 340, 58), "LOG OUT")) { Api.I.Logout(); onlineMsg = "Logged out."; onlineOk = true; }
                if (Button(new Rect(cx - 170, 440, 340, 58), "BACK")) SetState(GameState.Menu);
            }
            else
            {
                float x = cx - 260;
                GUI.Label(new Rect(x, 125, 520, 30), "Username", sSmall);
                loginUser = GUI.TextField(new Rect(x, 155, 520, 50), loginUser, 16, sField);
                GUI.Label(new Rect(x, 212, 520, 30), "Password", sSmall);
                loginPass = GUI.PasswordField(new Rect(x, 242, 520, 50), loginPass, '*', 72, sField);
                GUI.Label(new Rect(x, 299, 520, 30), "Server  (your PC's IP for phones, e.g. http://192.168.1.5:3000)", sSmall);
                serverField = GUI.TextField(new Rect(x, 329, 520, 44), serverField, 120, sField);

                GUI.enabled = !onlineBusy;
                if (Button(new Rect(x, 390, 255, 58), "LOG IN")) DoLogin(false);
                if (Button(new Rect(x + 265, 390, 255, 58), "SIGN UP", sButtonSmall)) DoLogin(true);
                GUI.enabled = true;
                if (Button(new Rect(cx - 170, 460, 340, 52), "BACK", sButtonSmall)) SetState(GameState.Menu);
            }
            if (!string.IsNullOrEmpty(onlineMsg))
                Shadow(new Rect(cx - 450, 525, 900, 40), onlineMsg, sText, onlineOk ? new Color(0.4f, 1f, 0.45f) : new Color(1f, 0.45f, 0.4f));
        }

        void DrawLeaderboard()
        {
            Dim(0.7f);
            float cx = vw / 2f;
            Shadow(new Rect(cx - 500, 24, 1000, 70), "LEADERBOARD", sBig, new Color(1f, 0.85f, 0.2f));
            if (Button(new Rect(cx - 330, 100, 320, 50), "OVERALL", boardGlobal ? sButton : sButtonSmall)) { boardGlobal = true; RefreshBoard(); }
            if (Button(new Rect(cx + 10, 100, 320, 50), "LEVEL " + boardLevel, boardGlobal ? sButtonSmall : sButton)) { boardGlobal = false; RefreshBoard(); }

            float y = 170f;
            if (!boardGlobal)
            {
                if (Button(new Rect(cx - 330, y, 60, 44), "<", sButtonSmall)) { boardLevel = Mathf.Max(1, boardLevel - 1); RefreshBoard(); }
                if (Button(new Rect(cx + 270, y, 60, 44), ">", sButtonSmall)) { boardLevel = Mathf.Min(LevelCount, boardLevel + 1); RefreshBoard(); }
                var th = Theme.ForLevel(boardLevel);
                Shadow(new Rect(cx - 260, y, 520, 44), "World " + th.World + " - " + th.Name, sText, new Color(1f, 0.9f, 0.6f));
                y += 56f;
            }

            Box(new Rect(cx - 340, y, 680, 44 + 10 * 36), new Color(0f, 0f, 0f, 0.4f));
            if (!string.IsNullOrEmpty(boardMsg))
                Shadow(new Rect(cx - 340, y + 40, 680, 60), boardMsg, sText, Color.white);
            else if (boardGlobal && globalRows != null)
            {
                Row(y, "#", "PLAYER", "REACHED", "DROPS", true);
                for (int i = 0; i < globalRows.Length; i++)
                    Row(y + 40 + i * 36, globalRows[i].rank.ToString(), globalRows[i].username, "Lv " + globalRows[i].unlocked, globalRows[i].totalDrops.ToString(), false);
            }
            else if (!boardGlobal && levelBoard != null && levelBoard.rows != null)
            {
                Row(y, "#", "PLAYER", "TIME", "DROPS", true);
                for (int i = 0; i < levelBoard.rows.Length; i++)
                    Row(y + 40 + i * 36, levelBoard.rows[i].rank.ToString(), levelBoard.rows[i].username, FormatTime(levelBoard.rows[i].timeMs / 1000f), levelBoard.rows[i].drops.ToString(), false);
            }
            if (Button(new Rect(cx - 170, y + 44 + 10 * 36 + 16, 340, 52), "BACK", sButtonSmall)) SetState(GameState.Menu);
        }

        void Row(float y, string a, string b, string c, string d, bool head)
        {
            float cx = vw / 2f;
            Color col = head ? new Color(1f, 0.85f, 0.2f) : (Api.I.LoggedIn && b == Api.I.Username ? new Color(0.4f, 1f, 0.45f) : Color.white);
            Shadow(new Rect(cx - 320, y + 4, 60, 34), a, sHud, col);
            Shadow(new Rect(cx - 250, y + 4, 290, 34), b, sHud, col);
            Shadow(new Rect(cx + 50, y + 4, 150, 34), c, sHud, col);
            Shadow(new Rect(cx + 210, y + 4, 110, 34), d, sHud, col);
        }

        void DrawLevelSelect()
        {
            Dim(0.6f);
            float cx = vw / 2f;
            int worlds = LevelCount / 10;
            var th = Theme.ForLevel(page * 10 + 1);
            Shadow(new Rect(cx - 500, 40, 1000, 70), "SELECT LEVEL", sBig, new Color(1f, 0.85f, 0.2f));
            Shadow(new Rect(cx - 500, 110, 1000, 40), "WORLD " + (page + 1) + "  -  " + th.Name, sMid, Color.white);

            if (page > 0 && Button(new Rect(cx - 470, 270, 70, 70), "<")) page--;
            if (page < worlds - 1 && Button(new Rect(cx + 400, 270, 70, 70), ">")) page++;

            for (int i = 0; i < 10; i++)
            {
                int lvl = page * 10 + i + 1;
                var r = new Rect(cx - 340 + (i % 5) * 140, 190 + (i / 5) * 140, 120, 120);
                bool open = lvl <= unlocked;
                if (open)
                {
                    if (Button(r, lvl.ToString())) LoadLevel(lvl, true);
                    float best = PlayerPrefs.GetFloat("dp_best_" + lvl, 0f);
                    if (best > 0f) Shadow(new Rect(r.x, r.yMax - 30, r.width, 26), FormatTime(best), sSmall, Color.yellow);
                }
                else
                {
                    GUI.DrawTexture(r, btnLockTex);
                    Shadow(r, lvl + "\nLOCKED", sSmall, new Color(0.6f, 0.6f, 0.6f));
                }
            }

            if (Button(new Rect(cx - 330, 500, 300, 56), "BACK")) SetState(GameState.Menu);
            if (Button(new Rect(cx + 30, 500, 300, 56), "UNLOCK ALL", sButtonSmall))
            {
                unlocked = LevelCount;
                PlayerPrefs.SetInt("dp_unlocked", unlocked);
                PlayerPrefs.Save();
            }
            Shadow(new Rect(cx - 400, 580, 800, 60), "New obstacles appear as you go: spikes, floating islands, jump pads, moving platforms,\ncrumbling floors, wall-jump shafts, saw blades and lifts.", sSmall, new Color(0.85f, 0.85f, 0.85f));
        }

        void DrawPause()
        {
            Dim(0.55f);
            float cx = vw / 2f;
            Shadow(new Rect(cx - 400, 120, 800, 90), "PAUSED", sTitle, Color.white);
            if (Button(new Rect(cx - 170, 250, 340, 60), "RESUME")) SetState(GameState.Playing);
            if (Button(new Rect(cx - 170, 325, 340, 60), "RESTART LEVEL")) LoadLevel(Level, true);
            if (Button(new Rect(cx - 170, 400, 340, 60), "LEVEL SELECT")) { page = (Level - 1) / 10; LoadLevel(Level, false); SetState(GameState.LevelSelect); }
            if (Button(new Rect(cx - 170, 475, 340, 60), "MAIN MENU")) { LoadLevel(Level, false); SetState(GameState.Menu); }
        }

        void DrawComplete()
        {
            Dim(0.5f);
            float cx = vw / 2f;
            float pop = Mathf.Lerp(1.4f, 1f, Mathf.Clamp01(stateTime * 4f));
            var m = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), new Vector2(cx, 130) * uiScale);
            Shadow(new Rect(cx - 500, 80, 1000, 100), "LEVEL CLEAR!", sTitle, new Color(0.4f, 1f, 0.45f));
            GUI.matrix = m;
            Shadow(new Rect(cx - 400, 185, 800, 40), "You outran the red T-Rex... this time.", sText, Color.white);

            float best = PlayerPrefs.GetFloat("dp_best_" + Level, LevelTime);
            Shadow(new Rect(cx - 400, 240, 800, 44), "Time:  " + FormatTime(LevelTime) + (newBest ? "   NEW BEST!" : "   (best " + FormatTime(best) + ")"), sMid, newBest ? Color.yellow : Color.white);
            Shadow(new Rect(cx - 400, 290, 800, 44), "Blood drops:  " + LevelDrops + " / " + Data.TotalDrops, sMid, new Color(1f, 0.45f, 0.45f));

            Shadow(new Rect(cx - 450, 330, 900, 34), runOnlineMsg, sSmall, new Color(0.7f, 0.9f, 1f));
            if (Level < LevelCount)
            {
                if (Button(new Rect(cx - 170, 370, 340, 64), "NEXT LEVEL  >")) NextLevel();
            }
            else Shadow(new Rect(cx - 400, 370, 800, 64), "YOU BEAT ALL " + LevelCount + " LEVELS!", sMid, Color.yellow);
            if (Button(new Rect(cx - 170, 450, 165, 56), "REPLAY", sButtonSmall)) LoadLevel(Level, true);
            if (Button(new Rect(cx + 5, 450, 165, 56), "MENU", sButtonSmall)) { LoadLevel(Mathf.Min(Level + 1, LevelCount), false); SetState(GameState.Menu); }
            Shadow(new Rect(cx - 300, 530, 600, 30), "ENTER = next level", sSmall, new Color(1f, 1f, 1f, 0.7f));
        }

        void DrawGameOver()
        {
            Box(new Rect(0, 0, vw, vh), new Color(0.35f, 0f, 0f, 0.55f));
            float cx = vw / 2f;
            Shadow(new Rect(cx - 500, 110, 1000, 100), "YOU DIED", sTitle, new Color(1f, 0.2f, 0.2f));
            string cause = Player != null ? Player.LastDamageSource : "parkour";
            string why = cause == "dino" ? "The red T-Rex caught you. Don't stop running!"
                : cause == "spikes" ? "Spikes. Jump earlier!"
                : cause == "saw" ? "Sliced by a saw blade."
                : cause == "fall" ? "Too many falls into the pit."
                : "The parkour got you.";
            Shadow(new Rect(cx - 450, 210, 900, 40), why, sText, Color.white);
            Shadow(new Rect(cx - 400, 260, 800, 40), "Blood drops this run:  " + LevelDrops, sText, new Color(1f, 0.6f, 0.6f));
            if (Button(new Rect(cx - 170, 330, 340, 64), "TRY AGAIN")) LoadLevel(Level, true);
            if (Button(new Rect(cx - 170, 410, 340, 64), "MAIN MENU")) { LoadLevel(Level, false); SetState(GameState.Menu); }
            Shadow(new Rect(cx - 300, 500, 600, 30), "ENTER or R = try again", sSmall, new Color(1f, 1f, 1f, 0.7f));
        }
    }
}
