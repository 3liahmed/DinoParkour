// Run with:  npm test
const { test, before, after } = require("node:test");
const assert = require("node:assert/strict");
const path = require("path");
const { createFakePrisma } = require("./fakePrisma");

process.env.JWT_SECRET = "test-secret";
const fake = createFakePrisma();
require.cache[path.join(__dirname, "..", "src", "db.js")] = { exports: fake, loaded: true, id: "db" };
const { createApp } = require("../src/app");

let server, base;
before(async () => {
  server = createApp().listen(0);
  await new Promise((r) => server.once("listening", r));
  base = `http://127.0.0.1:${server.address().port}`;
});
after(() => server.close());

async function call(method, url, body, token) {
  const res = await fetch(base + url, {
    method,
    headers: { "content-type": "application/json", ...(token ? { authorization: "Bearer " + token } : {}) },
    body: body ? JSON.stringify(body) : undefined,
  });
  const text = await res.text();
  let json = null;
  try { json = JSON.parse(text); } catch {}
  return { status: res.status, json, text };
}

let tokenA, tokenB;

test("health + home page", async () => {
  assert.equal((await call("GET", "/api/health")).json.ok, true);
  const home = await call("GET", "/");
  assert.equal(home.status, 200);
  assert.match(home.text, /DINO PARKOUR/i);
});

test("register validates and rejects duplicates", async () => {
  assert.equal((await call("POST", "/api/auth/register", { username: "a", password: "123456" })).status, 400);
  assert.equal((await call("POST", "/api/auth/register", { username: "rex_runner", password: "123" })).status, 400);
  const ok = await call("POST", "/api/auth/register", { username: "rex_runner", password: "secret1" });
  assert.equal(ok.status, 201);
  assert.ok(ok.json.token);
  assert.equal(ok.json.user.unlocked, 1);
  assert.equal(ok.json.user.passwordHash, undefined, "never leak the hash");
  tokenA = ok.json.token;
  assert.equal((await call("POST", "/api/auth/register", { username: "rex_runner", password: "secret1" })).status, 409);
  tokenB = (await call("POST", "/api/auth/register", { username: "speedy", password: "secret2" })).json.token;
});

test("login", async () => {
  assert.equal((await call("POST", "/api/auth/login", { username: "rex_runner", password: "nope!!" })).status, 401);
  const ok = await call("POST", "/api/auth/login", { username: "rex_runner", password: "secret1" });
  assert.equal(ok.status, 200);
  assert.ok(ok.json.token);
});

test("auth required for player routes", async () => {
  assert.equal((await call("GET", "/api/me")).status, 401);
  assert.equal((await call("GET", "/api/me", null, "garbage")).status, 401);
});

test("runs: unlock progression, bests, ranks, anti-cheat", async () => {
  // can't skip ahead
  assert.equal((await call("POST", "/api/runs", { level: 2, timeMs: 30000, drops: 1, totalDrops: 5, hpLeft: 50 }, tokenA)).status, 403);
  // impossible time
  assert.equal((await call("POST", "/api/runs", { level: 1, timeMs: 500, drops: 1, totalDrops: 5, hpLeft: 50 }, tokenA)).status, 400);
  // more drops than exist
  assert.equal((await call("POST", "/api/runs", { level: 1, timeMs: 30000, drops: 9, totalDrops: 5, hpLeft: 50 }, tokenA)).status, 400);

  let r = await call("POST", "/api/runs", { level: 1, timeMs: 30000, drops: 3, totalDrops: 5, hpLeft: 50, platform: "WindowsPlayer" }, tokenA);
  assert.equal(r.status, 201);
  assert.deepEqual(r.json, { unlocked: 2, newBest: true, bestMs: 30000, rank: 1 });

  r = await call("POST", "/api/runs", { level: 1, timeMs: 35000, drops: 5, totalDrops: 5, hpLeft: 80 }, tokenA);
  assert.equal(r.json.newBest, false);
  assert.equal(r.json.bestMs, 30000);

  r = await call("POST", "/api/runs", { level: 1, timeMs: 21000, drops: 2, totalDrops: 5, hpLeft: 10 }, tokenB);
  assert.equal(r.json.rank, 1);
  r = await call("POST", "/api/runs", { level: 1, timeMs: 25000, drops: 2, totalDrops: 5, hpLeft: 10 }, tokenA);
  assert.equal(r.json.newBest, true);
  assert.equal(r.json.rank, 2);

  const me = await call("GET", "/api/me", null, tokenA);
  assert.equal(me.json.user.unlocked, 2);
  assert.equal(me.json.user.totalDrops, 10);
  assert.deepEqual(me.json.bests, [{ level: 1, timeMs: 25000, drops: 2 }]);
});

test("deaths are counted by cause", async () => {
  await call("POST", "/api/deaths", { level: 1, cause: "dino" }, tokenA);
  await call("POST", "/api/deaths", { level: 1, cause: "dino" }, tokenB);
  await call("POST", "/api/deaths", { level: 1, cause: "<script>" }, tokenA).then((r) => assert.equal(r.status, 400));
  await call("POST", "/api/deaths", { level: 1, cause: "lava" }, tokenA); // unknown -> parkour
  const stats = await call("GET", "/api/stats");
  assert.equal(stats.json.players, 2);
  assert.equal(stats.json.deaths, 3);
  assert.equal(stats.json.deathsByCause.dino, 2);
  assert.equal(stats.json.deathsByCause.parkour, 1);
});

test("leaderboards + public profile", async () => {
  const lvl = await call("GET", "/api/leaderboard/level/1");
  assert.equal(lvl.json.name, "Green Jungle");
  assert.deepEqual(lvl.json.rows.map((r) => r.username), ["speedy", "rex_runner"]);
  assert.equal((await call("GET", "/api/leaderboard/level/0")).status, 400);

  const global = await call("GET", "/api/leaderboard/global");
  assert.equal(global.json.rows[0].username, "rex_runner");
  assert.equal(global.json.rows[0].levelsCleared, 1);

  const p = await call("GET", "/api/players/speedy");
  assert.equal(p.json.unlocked, 2);
  assert.equal(p.json.deaths.dino, 1);
  assert.equal((await call("GET", "/api/players/nobody")).status, 404);
});

test("unknown routes", async () => {
  assert.equal((await call("GET", "/nope")).status, 404);
  assert.equal((await call("GET", "/api/downloads")).json.files.length, 0);
});
