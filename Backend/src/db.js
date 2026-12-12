const { PrismaClient } = require("@prisma/client");

// one shared client for the whole app
const prisma = globalThis.__dinoPrisma || new PrismaClient();
if (process.env.NODE_ENV !== "production") globalThis.__dinoPrisma = prisma;

module.exports = prisma;
