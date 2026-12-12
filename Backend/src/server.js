require("dotenv").config({ quiet: true });
const { createApp } = require("./app");

const port = Number(process.env.PORT) || 3000;
createApp().listen(port, () => {
  console.log(`Dino Parkour server running:  http://localhost:${port}`);
  console.log(`API health check:             http://localhost:${port}/api/health`);
});
