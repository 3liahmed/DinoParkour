// In-memory stand-in for the Prisma client, covering only the queries this app uses.
// Lets the API tests run with no database and no Prisma engine download.
function createFakePrisma() {
  const db = { users: [], runs: [], bests: [], deaths: [] };
  let ids = { user: 1, run: 1, death: 1 };
  const now = () => new Date();
  const copy = (o) => (o ? { ...o } : null);
  const byUser = (arr, userId) => arr.filter((x) => x.userId === userId);
  const matches = (row, where = {}) =>
    Object.entries(where).every(([k, cond]) => {
      if (cond && typeof cond === "object" && !(cond instanceof Date)) {
        if ("equals" in cond) return row[k] === cond.equals;
        if ("lt" in cond) return row[k] < cond.lt;
      }
      return row[k] === cond;
    });
  const sortBy = (rows, orderBy) => {
    const list = Array.isArray(orderBy) ? orderBy : orderBy ? [orderBy] : [];
    return rows.sort((a, b) => {
      for (const o of list) {
        const [k, dir] = Object.entries(o)[0];
        if (a[k] < b[k]) return dir === "asc" ? -1 : 1;
        if (a[k] > b[k]) return dir === "asc" ? 1 : -1;
      }
      return 0;
    });
  };
  const groupByCause = (rows) => {
    const m = {};
    rows.forEach((r) => (m[r.cause] = (m[r.cause] || 0) + 1));
    return Object.entries(m).map(([cause, n]) => ({ cause, _count: { _all: n } }));
  };

  const prisma = {
    _db: db,
    user: {
      async findFirst({ where }) { return copy(db.users.find((u) => matches(u, where))); },
      async findUnique({ where, include }) {
        const u = db.users.find((x) => matches(x, where));
        if (!u) return null;
        const r = copy(u);
        if (include?.bests) r.bests = sortBy(byUser(db.bests, u.id).map(copy), include.bests.orderBy);
        return r;
      },
      async create({ data }) {
        const u = { id: ids.user++, unlocked: 1, totalDrops: 0, createdAt: now(), lastSeenAt: now(), ...data };
        db.users.push(u);
        return copy(u);
      },
      async update({ where, data }) {
        const u = db.users.find((x) => matches(x, where));
        for (const [k, val] of Object.entries(data)) u[k] = val && typeof val === "object" && "increment" in val ? u[k] + val.increment : val;
        return copy(u);
      },
      async count() { return db.users.length; },
      async findMany({ orderBy, take }) {
        return sortBy(db.users.map(copy), orderBy).slice(0, take).map((u) => ({
          ...u,
          _count: { bests: byUser(db.bests, u.id).length, deaths: byUser(db.deaths, u.id).length },
        }));
      },
    },
    levelRun: {
      async create({ data }) { const r = { id: ids.run++, createdAt: now(), ...data }; db.runs.push(r); return copy(r); },
      async count({ where } = {}) { return db.runs.filter((r) => matches(r, where)).length; },
    },
    levelBest: {
      async findUnique({ where }) {
        const { userId, level } = where.userId_level;
        return copy(db.bests.find((b) => b.userId === userId && b.level === level));
      },
      async upsert({ where, create, update }) {
        const { userId, level } = where.userId_level;
        let b = db.bests.find((x) => x.userId === userId && x.level === level);
        if (b) Object.assign(b, update, { updatedAt: now() });
        else db.bests.push((b = { ...create, updatedAt: now() }));
        return copy(b);
      },
      async count({ where }) { return db.bests.filter((b) => matches(b, where)).length; },
      async findMany({ where, orderBy, take, include }) {
        let rows = sortBy(db.bests.filter((b) => matches(b, where)).map(copy), orderBy).slice(0, take ?? 1e9);
        if (include?.user) rows = rows.map((b) => ({ ...b, user: { username: db.users.find((u) => u.id === b.userId).username } }));
        return rows;
      },
    },
    death: {
      async create({ data }) { const d = { id: ids.death++, createdAt: now(), ...data }; db.deaths.push(d); return copy(d); },
      async count() { return db.deaths.length; },
      async groupBy({ where }) { return groupByCause(db.deaths.filter((d) => matches(d, where))); },
    },
    async $transaction(ops) { return Promise.all(ops); },
  };
  return prisma;
}

module.exports = { createFakePrisma };
