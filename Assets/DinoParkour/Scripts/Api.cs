#pragma warning disable 0649 // fields are filled by JsonUtility
using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace DinoParkour
{
    // ---------------------------------------------------------------- JSON shapes (match the Express API)
    [Serializable] class AuthReq { public string username; public string password; }
    [Serializable] public class UserDto { public int id; public string username; public int unlocked; public int totalDrops; }
    [Serializable] class AuthRes { public string token; public UserDto user; }
    [Serializable] class RunReq { public int level; public int timeMs; public int drops; public int totalDrops; public int hpLeft; public string platform; }
    [Serializable] public class RunRes { public int unlocked; public bool newBest; public int bestMs; public int rank; }
    [Serializable] class DeathReq { public int level; public string cause; }
    [Serializable] public class GlobalRow { public int rank; public string username; public int levelsCleared; public int unlocked; public int totalDrops; public int deaths; }
    [Serializable] class GlobalRes { public GlobalRow[] rows; }
    [Serializable] public class LevelRow { public int rank; public string username; public int timeMs; public int drops; }
    [Serializable] public class LevelRes { public int level; public int world; public string name; public LevelRow[] rows; }
    [Serializable] class ErrRes { public string error; }

    /// <summary>
    /// Talks to the Dino Parkour Node.js server (Backend folder): login, cloud progress, leaderboards.
    /// Server address is editable in-game (ONLINE screen) and saved in PlayerPrefs.
    /// </summary>
    public class Api : MonoBehaviour
    {
        public static Api I;
        public const string DefaultServer = "http://localhost:3000";

        public string ServerUrl { get; private set; }
        public string Token { get; private set; }
        public string Username { get; private set; }
        public bool LoggedIn { get { return !string.IsNullOrEmpty(Token); } }

        void Awake()
        {
            I = this;
            ServerUrl = PlayerPrefs.GetString("dp_server", DefaultServer);
            Token = PlayerPrefs.GetString("dp_token", "");
            Username = PlayerPrefs.GetString("dp_user", "");
        }

        public void SetServer(string url)
        {
            url = (url ?? "").Trim().TrimEnd('/');
            if (url.Length == 0) url = DefaultServer;
            if (!url.StartsWith("http://") && !url.StartsWith("https://")) url = "http://" + url;
            ServerUrl = url;
            PlayerPrefs.SetString("dp_server", url);
            PlayerPrefs.Save();
        }

        public void Logout()
        {
            Token = "";
            Username = "";
            PlayerPrefs.DeleteKey("dp_token");
            PlayerPrefs.DeleteKey("dp_user");
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------ public calls
        public void Login(string user, string pass, bool register, Action<bool, string, UserDto> done)
        {
            var body = JsonUtility.ToJson(new AuthReq { username = user, password = pass });
            StartCoroutine(Send("POST", register ? "/api/auth/register" : "/api/auth/login", body, false, (code, text) =>
            {
                if (code == 200 || code == 201)
                {
                    var r = JsonUtility.FromJson<AuthRes>(text);
                    Token = r.token;
                    Username = r.user.username;
                    PlayerPrefs.SetString("dp_token", Token);
                    PlayerPrefs.SetString("dp_user", Username);
                    PlayerPrefs.Save();
                    done(true, register ? "Account created!" : "Logged in!", r.user);
                }
                else done(false, ErrorText(code, text), null);
            }));
        }

        public void SubmitRun(int level, float seconds, int drops, int totalDrops, int hpLeft, Action<RunRes, string> done)
        {
            if (!LoggedIn) { done(null, "Not logged in"); return; }
            var body = JsonUtility.ToJson(new RunReq
            {
                level = level,
                timeMs = Mathf.RoundToInt(seconds * 1000f),
                drops = drops,
                totalDrops = totalDrops,
                hpLeft = Mathf.Max(1, hpLeft),
                platform = Application.platform.ToString(),
            });
            StartCoroutine(Send("POST", "/api/runs", body, true, (code, text) =>
            {
                if (code == 201) done(JsonUtility.FromJson<RunRes>(text), null);
                else done(null, ErrorText(code, text));
            }));
        }

        public void SubmitDeath(int level, string cause)
        {
            if (!LoggedIn) return;
            var body = JsonUtility.ToJson(new DeathReq { level = level, cause = cause });
            StartCoroutine(Send("POST", "/api/deaths", body, true, (code, text) => { }));
        }

        public void GlobalBoard(Action<GlobalRow[], string> done)
        {
            StartCoroutine(Send("GET", "/api/leaderboard/global?limit=10", null, false, (code, text) =>
            {
                if (code == 200) done(JsonUtility.FromJson<GlobalRes>(text).rows, null);
                else done(null, ErrorText(code, text));
            }));
        }

        public void LevelBoard(int level, Action<LevelRes, string> done)
        {
            StartCoroutine(Send("GET", "/api/leaderboard/level/" + level + "?limit=10", null, false, (code, text) =>
            {
                if (code == 200) done(JsonUtility.FromJson<LevelRes>(text), null);
                else done(null, ErrorText(code, text));
            }));
        }

        // ------------------------------------------------------------ plumbing
        string ErrorText(long code, string text)
        {
            if (code == 0) return "Can't reach the server (" + ServerUrl + ")";
            if (code == 401 && LoggedIn && Token.Length > 0 && text != null && text.Contains("expired")) Logout();
            try
            {
                var e = JsonUtility.FromJson<ErrRes>(text);
                if (e != null && !string.IsNullOrEmpty(e.error)) return e.error;
            }
            catch (Exception) { }
            return "Server error (" + code + ")";
        }

        IEnumerator Send(string method, string path, string json, bool auth, Action<long, string> done)
        {
            using (var req = new UnityWebRequest(ServerUrl + path, method))
            {
                if (json != null)
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    req.SetRequestHeader("Content-Type", "application/json");
                }
                req.downloadHandler = new DownloadHandlerBuffer();
                if (auth && LoggedIn) req.SetRequestHeader("Authorization", "Bearer " + Token);
                req.timeout = 10;
                yield return req.SendWebRequest();

                bool noConnection = req.result == UnityWebRequest.Result.ConnectionError;
                done(noConnection ? 0 : req.responseCode, req.downloadHandler != null ? req.downloadHandler.text : "");
            }
        }
    }
}
