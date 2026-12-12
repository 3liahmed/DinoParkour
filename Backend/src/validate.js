// Tiny validation helpers (no extra dependency needed)
class BadRequest extends Error {
  constructor(message) {
    super(message);
    this.status = 400;
  }
}

function int(value, name, min, max) {
  const n = Number(value);
  if (!Number.isInteger(n) || n < min || n > max) throw new BadRequest(`${name} must be a whole number between ${min} and ${max}`);
  return n;
}

const USERNAME_RE = /^[A-Za-z0-9_]{3,16}$/;

function username(value) {
  const s = String(value ?? "").trim();
  if (!USERNAME_RE.test(s)) throw new BadRequest("Username: 3-16 letters, numbers or _");
  return s;
}

function password(value) {
  const s = String(value ?? "");
  if (s.length < 6 || s.length > 72) throw new BadRequest("Password must be 6-72 characters");
  return s;
}

function text(value, name, max, fallback = "") {
  if (value === undefined || value === null || value === "") return fallback;
  const s = String(value).trim().slice(0, max);
  if (!/^[A-Za-z0-9 _.-]*$/.test(s)) throw new BadRequest(`${name} has invalid characters`);
  return s;
}

module.exports = { BadRequest, int, username, password, text };
