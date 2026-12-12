// Public read-only endpoints used by the website and the in-game leaderboard
const express = require("express");
const fs = require("fs");
const path = require("path");
const prisma = require("../db");
const v = require("../validate");
const game = require("../game");

const router = express.Router();

// fastest times on one level
router.get("/leaderboard/level/:level", async (req, res) => {
  const level = v.int(req.params.level, "level", 1, game.LEVEL_COUNT);
  const limit = v.int(req.query.limit ?? 20, "limit", 1, 100);
  const bests = await prisma.levelBest.findMany({
    where: { level },
    orderBy: [{ timeMs: "asc" }, { updatedAt: "asc" }],
    take: limit,
    include: { user: { select: { username: true } } },
  });
  res.json({
    level,
    ...game.worldOf(level),
    rows: bests.map((b, i) => ({ rank: i + 1, username: b.user.username, timeMs: b.timeMs, drops: b.drops })),
  });
});

// furthest players overall
router.get("/leaderboard/global", async (req, res) => {
  const limit = v.int(req.query.limit ?? 20, "limit", 1, 100);
  const users = await prisma.user.findMany({
    orderBy: [{ unlocked: "desc" }, { totalDrops: "desc" }, { createdAt: "asc" }],
    take: limit,
    select: { username: true, unlocked: true, totalDrops: true, _count: { select: { bests: true, deaths: true } } },
  });
  res.json({
    rows: users.map((u, i) => ({
      rank: i + 1,
      username: u.username,
      levelsCleared: u._count.bests,
      unlocked: u.unlocked,
      totalDrops: u.totalDrops,
      deaths: u._count.deaths,
    })),
  });
});

// public profile
router.get("/players/:username", async (req, res) => {
  const user = await prisma.user.findUnique({
    where: { username: String(req.params.username) },
    include: { bests: { orderBy: { level: "asc" } } },
  });
  if (!user) return res.status(404).json({ error: "Player not found" });
  const deaths = await prisma.death.groupBy({ by: ["cause"], where: { userId: user.id }, _count: { _all: true } });
  const runs = await prisma.levelRun.count({ where: { userId: user.id } });
  res.json({
    username: user.username,
    joined: user.createdAt,
    unlocked: user.unlocked,
    totalDrops: user.totalDrops,
    runs,
    bests: user.bests.map((b) => ({ level: b.level, timeMs: b.timeMs, drops: b.drops })),
    deaths: Object.fromEntries(deaths.map((d) => [d.cause, d._count._all])),
  });
});

// numbers for the home page
router.get("/stats", async (req, res) => {
  const [players, runs, deaths, byCause] = await Promise.all([
    prisma.user.count(),
    prisma.levelRun.count(),
    prisma.death.count(),
    prisma.death.groupBy({ by: ["cause"], _count: { _all: true } }),
  ]);
  res.json({ players, runs, deaths, deathsByCause: Object.fromEntries(byCause.map((d) => [d.cause, d._count._all])) });
});

// game builds you drop into public/downloads (zip / apk / exe)
router.get("/downloads", (req, res) => {
  const dir = path.join(__dirname, "..", "..", "public", "downloads");
  let files = [];
  try {
    files = fs
      .readdirSync(dir)
      .filter((f) => /\.(zip|apk|exe|aab)$/i.test(f))
      .map((f) => ({ name: f, url: `/downloads/${encodeURIComponent(f)}`, bytes: fs.statSync(path.join(dir, f)).size }));
  } catch {}
  res.json({ files });
});

router.get("/health", (req, res) => res.json({ ok: true, time: new Date().toISOString() }));

module.exports = router;
