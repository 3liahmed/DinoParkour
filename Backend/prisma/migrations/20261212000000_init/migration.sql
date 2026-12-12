-- CreateTable
CREATE TABLE "User" (
    "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    "username" TEXT NOT NULL,
    "passwordHash" TEXT NOT NULL,
    "unlocked" INTEGER NOT NULL DEFAULT 1,
    "totalDrops" INTEGER NOT NULL DEFAULT 0,
    "createdAt" DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "lastSeenAt" DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- CreateTable
CREATE TABLE "LevelRun" (
    "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    "userId" INTEGER NOT NULL,
    "level" INTEGER NOT NULL,
    "timeMs" INTEGER NOT NULL,
    "drops" INTEGER NOT NULL,
    "totalDrops" INTEGER NOT NULL,
    "hpLeft" INTEGER NOT NULL,
    "platform" TEXT NOT NULL DEFAULT 'unknown',
    "createdAt" DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "LevelRun_userId_fkey" FOREIGN KEY ("userId") REFERENCES "User" ("id") ON DELETE CASCADE ON UPDATE CASCADE
);

-- CreateTable
CREATE TABLE "LevelBest" (
    "userId" INTEGER NOT NULL,
    "level" INTEGER NOT NULL,
    "timeMs" INTEGER NOT NULL,
    "drops" INTEGER NOT NULL,
    "updatedAt" DATETIME NOT NULL,

    PRIMARY KEY ("userId", "level"),
    CONSTRAINT "LevelBest_userId_fkey" FOREIGN KEY ("userId") REFERENCES "User" ("id") ON DELETE CASCADE ON UPDATE CASCADE
);

-- CreateTable
CREATE TABLE "Death" (
    "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    "userId" INTEGER NOT NULL,
    "level" INTEGER NOT NULL,
    "cause" TEXT NOT NULL,
    "createdAt" DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT "Death_userId_fkey" FOREIGN KEY ("userId") REFERENCES "User" ("id") ON DELETE CASCADE ON UPDATE CASCADE
);

-- CreateIndex
CREATE UNIQUE INDEX "User_username_key" ON "User"("username");

-- CreateIndex
CREATE INDEX "LevelRun_userId_idx" ON "LevelRun"("userId");

-- CreateIndex
CREATE INDEX "LevelRun_level_idx" ON "LevelRun"("level");

-- CreateIndex
CREATE INDEX "LevelBest_level_timeMs_idx" ON "LevelBest"("level", "timeMs");

-- CreateIndex
CREATE INDEX "Death_userId_idx" ON "Death"("userId");

-- CreateIndex
CREATE INDEX "Death_cause_idx" ON "Death"("cause");
