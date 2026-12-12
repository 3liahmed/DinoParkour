// Shared helpers for every page of the Dino Parkour site
const DP = (() => {
  const TOKEN_KEY = "dp_token";
  const USER_KEY = "dp_user";

  const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const fmtTime = (ms) => {
    const t = ms / 1000, m = Math.floor(t / 60), s = (t - m * 60).toFixed(1).padStart(4, "0");
    return `${String(m).padStart(2, "0")}:${s}`;
  };
  const num = (n) => Number(n || 0).toLocaleString("en-US");

  const session = {
    get token() { return localStorage.getItem(TOKEN_KEY); },
    get user() { try { return JSON.parse(localStorage.getItem(USER_KEY)); } catch { return null; } },
    save(token, user) { localStorage.setItem(TOKEN_KEY, token); localStorage.setItem(USER_KEY, JSON.stringify(user)); },
    clear() { localStorage.removeItem(TOKEN_KEY); localStorage.removeItem(USER_KEY); },
  };

  async function api(path, { method = "GET", body, auth = false } = {}) {
    const headers = { "content-type": "application/json" };
    if (auth && session.token) headers.authorization = "Bearer " + session.token;
    const res = await fetch("/api" + path, { method, headers, body: body ? JSON.stringify(body) : undefined });
    const data = await res.json().catch(() => ({}));
    if (!res.ok) throw Object.assign(new Error(data.error || "Request failed"), { status: res.status });
    return data;
  }

  // ---------------------------------------------------------------- pixel art (same maps as the Unity game)
  const PLAYER = {
    pal: { H: "#3f2614", S: "#ffcc9e", K: "#141419", T: "#2e80f5", P: "#33385c", B: "#eb4033" },
    head: ["....HHHHH...", "...HHHHHHH..", "...HHSSSSS..", "...HSSSSKS..", "...HSSSSSS..", "....SSSSS..."],
    run1: [".....TTT....", "....TTTTTS..", "..STTTTTT...", ".....TTT....", ".....TTT....", ".....PPPP...", "....PP..PP..", "...PP....PP.", "..PP.....BB.", "..BB........"],
    run2: [".....TTT....", "....TTTT....", "....TTTTS...", "....STTT....", ".....TTT....", ".....PPP....", ".....PPP....", "....PP.P....", "....PP.PP...", "...BBB.BB..."],
    jump: ["..S..TTT..S.", "..STTTTTTTS.", "....TTTTT...", ".....TTT....", ".....TTT....", ".....PPP....", "....PP.PP...", "...PP...PP..", "...BB....BB.", "............"],
  };
  const DINO = {
    pal: { G: "#d1241f", D: "#850f12", L: "#ffbd7a", W: "#ffffff", K: "#0d0d0d", M: "#47050a", R: "#4d000f" },
    top: ["............GGGGGGGG..", "...........GGGGGGGGGG.", "...........GGWKGGGGGG.", "...........GGGGGGGGGG.", "...........GGGGGGGGGG."],
    closed: ["...........GGGGGMMMMM.", "...........GGGGGWGWG..", "...........GGGGGGGG..."],
    open: ["...........GGGGGWWWWW.", "...........GGGRRRRR...", "...........GGGGWWWW..."],
    body: ["G.........GGGGGG......", "GG.......GGGDGGG......", "GGG....GGGDGGGGGGG....", "GGGGGDGGGGGLLLGG.G....", ".GGGGGGDGGGLLLLG......", "..GGGGGGGGGLLLG.......", "...GGGGGGGGGGG........"],
    legsA: ["....GGG...GG..........", "....GG.....GG.........", "....GGG....GGG........"],
    legsB: [".....GGGGG............", "....GG..GG............", "...GGG...GGG.........."],
  };
  const playerFrame = (n) => PLAYER.head.concat(n === 0 ? PLAYER.run1 : n === 1 ? PLAYER.run2 : PLAYER.jump);
  const dinoFrame = (n, mouthOpen) => DINO.top.concat(mouthOpen ? DINO.open : DINO.closed, DINO.body, n ? DINO.legsB : DINO.legsA);

  function drawMap(ctx, rows, pal, x, y, px, flip = false) {
    const w = Math.max(...rows.map((r) => r.length));
    rows.forEach((row, j) => {
      for (let i = 0; i < row.length; i++) {
        const c = pal[row[i]];
        if (!c) continue;
        ctx.fillStyle = c;
        const xi = flip ? w - 1 - i : i;
        ctx.fillRect(Math.round(x + xi * px), Math.round(y + j * px), Math.ceil(px), Math.ceil(px));
      }
    });
  }

  function logoDino(canvas) {
    const ctx = canvas.getContext("2d");
    canvas.width = 22 * 2; canvas.height = 18 * 2;
    drawMap(ctx, dinoFrame(0, false), DINO.pal, 0, 0, 2);
  }

  // ---------------------------------------------------------------- nav
  function nav(active) {
    const user = session.user;
    const links = [
      ["/", "Home", "home"],
      ["/leaderboard", "Leaderboard", "board"],
      user ? [`/player?u=${encodeURIComponent(user.username)}`, user.username, "me"] : ["/account", "Login", "account"],
    ];
    const el = document.createElement("nav");
    el.className = "nav";
    el.innerHTML = `<div class="wrap">
      <a class="logo" href="/"><canvas></canvas>DINO PARKOUR</a>
      <button class="nav-toggle" aria-label="Menu">MENU</button>
      <div class="nav-links">${links.map(([h, t, k]) => `<a href="${h}" class="${k === active ? "on" : ""}">${esc(t)}</a>`).join("")}
      ${user ? `<a href="/account">Account</a>` : ""}</div></div>`;
    document.body.prepend(el);
    logoDino(el.querySelector("canvas"));
    el.querySelector(".nav-toggle").onclick = () => el.classList.toggle("open");
  }

  return { esc, fmtTime, num, api, session, nav, drawMap, playerFrame, dinoFrame, PLAYER, DINO };
})();
