// Routes that need a logged-in player (called by the Unity game and the website)
const express = require("express");
const prisma = require("../db");
const { requireAuth } = require("../auth");
const { publicUser } = require("./auth");
const v = require("../validate");
const game = require("../game");

const router = express.Router();
router.use(requireAuth);

async function loadUser(req, res) {
  const user = await prisma.user.findUnique({ where: { id: req.userId } });
  if (!user) res.status(401).json({ error: "Account not found" });
  return user;
}

// my profile + personal bests
router.get("/me", async (req, res) => {
  const user = await loadUser(req, res);
  if (!user) return;
  const bests = await prisma.levelBest.findMany({ where: { userId: user.id }, orderBy: { level: "asc" } });
  const deaths = await prisma.death.groupBy({ by: ["cause"], where: { userId: user.id }, _count: { _all: true } });
  res.json({
    user: publicUser(user),
    bests: bests.map((b) => ({ level: b.level, timeMs: b.timeMs, drops: b.drops })),
    deaths: Object.fromEntries(deaths.map((d) => [d.cause, d._count._all])),
  });
});

// the game reports a finished level
router.post("/runs", async (req, res) => {
  const user = await loadUser(req, res);
  if (!user) return;
  const level = v.int(req.body?.level, "level", 1, game.LEVEL_COUNT);
  const timeMs = v.int(req.body?.timeMs, "timeMs", game.MIN_LEVEL_TIME_MS, game.MAX_LEVEL_TIME_MS);
  const totalDrops = v.int(req.body?.totalDrops, "totalDrops", 0, 1000);
  const drops = v.int(req.body?.drops, "drops", 0, totalDrops);
  const hpLeft = v.int(req.body?.hpLeft, "hpLeft", 1, 100);
  const platform = v.text(req.body?.platform, "platform", 24, "unknown");
  if (level > user.unlocked)
    return res.status(403).json({ error: `Level ${level} is locked for this account (unlocked: ${user.unlocked})` });

  const prev = await prisma.levelBest.findUnique({ where: { userId_level: { userId: user.id, level } } });
  const newBest = !prev || timeMs < prev.timeMs;
  const unlocked = Math.min(Math.max(user.unlocked, level + 1), game.LEVEL_COUNT);

  await prisma.$transaction([
    prisma.levelRun.create({ data: { userId: user.id, level, timeMs, drops, totalDrops, hpLeft, platform } }),
    prisma.user.update({
      where: { id: user.id },
      data: { unlocked, totalDrops: { increment: drops }, lastSeenAt: new Date() },
    }),
    ...(newBest
      ? [
          prisma.levelBest.upsert({
            where: { userId_level: { userId: user.id, level } },
            create: { userId: user.id, level, timeMs, drops },
            update: { timeMs, drops },
          }),
        ]
      : []),
  ]);

  const bestMs = newBest ? timeMs : prev.timeMs;
  const faster = await prisma.levelBest.count({ where: { level, timeMs: { lt: bestMs } } });
  res.status(201).json({ unlocked, newBest, bestMs, rank: faster + 1 });
});

// the game reports a death (for fun stats: how many people the dino ate)
router.post("/deaths", async (req, res) => {
  const user = await loadUser(req, res);
  if (!user) return;
  const level = v.int(req.body?.level, "level", 1, game.LEVEL_COUNT);
  let cause = v.text(req.body?.cause, "cause", 16, "parkour");
  if (!game.DEATH_CAUSES.includes(cause)) cause = "parkour";
  await prisma.death.create({ data: { userId: user.id, level, cause } });
  res.status(201).json({ ok: true });
});

module.exports = router;
