# Dino Parkour — server & website

2D parkour runner made in Unity 6 + a Node.js / Express / Prisma server with a website.
A red T-Rex chases you through 100 levels — keep moving or it bites.

```
DinoParkour/
├─ Assets/DinoParkour/      Unity game (everything is generated in code, press Play)
│   ├─ Scripts/             game, player, dino, levels, touch controls, online Api
│   └─ Editor/              project setup (allow http, phone auto-rotate)
└─ Backend/                 Express + Prisma server + website (public/)
```

## Run the server + website (Windows, VS Code terminal)

```powershell
cd D:\DinoParkour\Backend
npm install                    # installs packages + generates the Prisma client
npx prisma migrate dev         # creates the SQLite database (prisma/dev.db)
npm run dev                    # http://localhost:3000
```

* Website: http://localhost:3000 — leaderboard: /leaderboard — login/sign up: /account
* Browse the database: `npx prisma studio`
* API tests (no database needed): `npm test`

## Play

Open the project in Unity 6 and press **Play** (any scene). In the main menu open **ONLINE**,
create an account, and every level you finish is uploaded to the leaderboard.

**Phone on the same Wi-Fi:** run `ipconfig` on the PC, take the IPv4 address (e.g. 192.168.1.5),
and in the game's ONLINE screen set the server to `http://192.168.1.5:3000`.
Allow Node.js through the Windows firewall if Windows asks.

## Controls

| PC | Gamepad | Phone |
|---|---|---|
| A/D or arrows: run | stick / d-pad | hold `<` `>` |
| Space / W: jump, again in the air = double jump | A | JUMP |
| Shift / K: dash | X / RT | DASH |
| Jump against a wall = wall-jump | | |
| Esc: pause, R: restart | Start | II |

Phones rotate freely (portrait or landscape) — the camera, menus and buttons re-layout.

## API

| Method | Path | Auth | |
|---|---|---|---|
| POST | /api/auth/register | | `{username, password}` → `{token, user}` |
| POST | /api/auth/login | | `{username, password}` → `{token, user}` |
| GET | /api/me | Bearer | profile, best times, deaths by cause |
| POST | /api/runs | Bearer | `{level, timeMs, drops, totalDrops, hpLeft}` → `{unlocked, newBest, bestMs, rank}` |
| POST | /api/deaths | Bearer | `{level, cause}` (dino / spikes / saw / fall) |
| GET | /api/leaderboard/global | | furthest players |
| GET | /api/leaderboard/level/:n | | fastest times on a level |
| GET | /api/players/:username | | public profile |
| GET | /api/stats | | totals for the home page |
| GET | /api/downloads | | game builds placed in `Backend/public/downloads/` |

## Hosting online

SQLite is for local use. For Render / Railway / Vercel: create a Postgres database, change
`provider = "sqlite"` to `"postgresql"` in `Backend/prisma/schema.prisma`, set `DATABASE_URL`
and `JWT_SECRET`, delete the `prisma/migrations` folder and run `npx prisma migrate dev --name init` once.
Then point the game's server field at your https address.
