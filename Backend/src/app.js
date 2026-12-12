const path = require("path");
const express = require("express");
const cors = require("cors");
const { router: authRouter } = require("./routes/auth");
const playerRouter = require("./routes/player");
const publicRouter = require("./routes/public");

function createApp() {
  const app = express();
  if (process.env.TRUST_PROXY) app.set("trust proxy", 1); // when hosted behind a proxy (Render, Railway...)
  app.disable("x-powered-by");
  app.use(cors()); // the Unity game (and WebGL builds) call the API from other origins
  app.use(express.json({ limit: "32kb" }));

  app.use("/api/auth", authRouter);
  app.use("/api", publicRouter);
  app.use("/api", playerRouter);
  app.use("/api", (req, res) => res.status(404).json({ error: "Not found" }));

  app.use(express.static(path.join(__dirname, "..", "public"), { extensions: ["html"] }));
  app.use((req, res) => res.status(404).sendFile(path.join(__dirname, "..", "public", "404.html")));

  // errors (Express 5 forwards rejected promises here automatically)
  app.use((err, req, res, next) => {
    const status = err.status || err.statusCode || 500;
    if (status >= 500) console.error(err);
    res.status(status).json({ error: status >= 500 ? "Server error" : err.message });
  });
  return app;
}

module.exports = { createApp };
