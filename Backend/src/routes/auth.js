const express = require("express");
const rateLimit = require("express-rate-limit");
const prisma = require("../db");
const { hashPassword, checkPassword, signToken } = require("../auth");
const v = require("../validate");

const router = express.Router();

// slow down password guessing
router.use(rateLimit({ windowMs: 15 * 60 * 1000, limit: 40, standardHeaders: "draft-8", legacyHeaders: false }));

const publicUser = (u) => ({ id: u.id, username: u.username, unlocked: u.unlocked, totalDrops: u.totalDrops, createdAt: u.createdAt });

router.post("/register", async (req, res) => {
  const username = v.username(req.body?.username);
  const password = v.password(req.body?.password);
  const taken = await prisma.user.findFirst({ where: { username: { equals: username } } });
  if (taken) return res.status(409).json({ error: "That username is taken" });
  const user = await prisma.user.create({ data: { username, passwordHash: await hashPassword(password) } });
  res.status(201).json({ token: signToken(user), user: publicUser(user) });
});

router.post("/login", async (req, res) => {
  const username = String(req.body?.username ?? "").trim();
  const password = String(req.body?.password ?? "");
  const user = await prisma.user.findUnique({ where: { username } });
  if (!user || !(await checkPassword(password, user.passwordHash)))
    return res.status(401).json({ error: "Wrong username or password" });
  await prisma.user.update({ where: { id: user.id }, data: { lastSeenAt: new Date() } });
  res.json({ token: signToken(user), user: publicUser(user) });
});

module.exports = { router, publicUser };
