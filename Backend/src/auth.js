const bcrypt = require("bcryptjs");
const jwt = require("jsonwebtoken");

const SECRET = process.env.JWT_SECRET || "dev-only-secret-change-me";
if (!process.env.JWT_SECRET) console.warn("[auth] JWT_SECRET is not set - using an insecure dev secret");

const TOKEN_TTL = "30d";

const hashPassword = (pw) => bcrypt.hash(pw, 10);
const checkPassword = (pw, hash) => bcrypt.compare(pw, hash);
const signToken = (user) => jwt.sign({ sub: user.id, name: user.username }, SECRET, { expiresIn: TOKEN_TTL });

// Express middleware: requires "Authorization: Bearer <token>"
function requireAuth(req, res, next) {
  const header = req.get("authorization") || "";
  const token = header.startsWith("Bearer ") ? header.slice(7) : null;
  if (!token) return res.status(401).json({ error: "Login required" });
  try {
    const payload = jwt.verify(token, SECRET);
    req.userId = Number(payload.sub);
    next();
  } catch {
    res.status(401).json({ error: "Session expired, please log in again" });
  }
}

module.exports = { hashPassword, checkPassword, signToken, requireAuth };
