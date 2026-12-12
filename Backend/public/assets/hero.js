// Animated pixel scene for the home page: a runner, the red T-Rex, spikes and blood drops
(function () {
  const cv = document.getElementById("stage");
  if (!cv) return;
  const ctx = cv.getContext("2d");
  const W = 320, H = 200; // low-res canvas, scaled up crisp by CSS
  cv.width = W; cv.height = H;
  ctx.imageSmoothingEnabled = false;
  const reduced = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  const ground = 160;
  let t = 0, scroll = 0;
  let py = 0, pvy = 0;           // player jump
  let dinoX = 40, bite = 0, chomp = 0;
  const spikes = [380, 560, 760];
  const drops = [];
  const blood = [];
  for (let i = 0; i < 8; i++) drops.push({ x: 300 + i * 90, y: 110 + (i % 3) * 12 });
  const hills = (x, h, a, col) => {
    ctx.fillStyle = col;
    for (let i = 0; i < W; i++) {
      const v = Math.sin((i + x) / 38) * a + Math.sin((i + x) / 17) * (a / 3);
      ctx.fillRect(i, h - v, 1, H);
    }
  };

  function frame() {
    t++;
    const speed = 2.2;
    scroll += speed;

    // player auto-jumps spikes
    const playerX = 150;
    const near = spikes.some((s) => { const sx = s - scroll; return sx > playerX + 6 && sx < playerX + 34; });
    if (near && py === 0) pvy = 4.6;
    pvy -= 0.28; py += pvy;
    if (py <= 0) { py = 0; pvy = 0; }
    spikes.forEach((s, i) => { if (s - scroll < -20) spikes[i] = s + 600 + Math.random() * 200; });
    drops.forEach((d) => {
      const dx = d.x - scroll;
      if (Math.abs(dx - (playerX + 6)) < 8 && Math.abs(d.y - (ground - 18 - py)) < 14) d.x += 720;
      if (dx < -10) d.x += 720;
    });

    // dino creeps up, bites every few seconds, then gets knocked back
    if (bite > 0) { bite--; dinoX -= 0.9; }
    else { dinoX += 0.35; if (dinoX > playerX - 62) { bite = 70; chomp = 26;
      for (let i = 0; i < 26; i++) blood.push({ x: playerX + 4, y: ground - 14 - py, vx: (Math.random() - 0.2) * 3, vy: -Math.random() * 3.5, life: 80 }); } }
    if (chomp > 0) chomp--;

    // sky
    const g = ctx.createLinearGradient(0, 0, 0, H);
    g.addColorStop(0, "#0b0d2b"); g.addColorStop(1, "#3a2b6b");
    ctx.fillStyle = g; ctx.fillRect(0, 0, W, H);
    ctx.fillStyle = "#f3f0d8"; ctx.beginPath(); ctx.arc(262, 36, 14, 0, 7); ctx.fill();
    ctx.fillStyle = "#0b0d2b"; ctx.beginPath(); ctx.arc(268, 32, 12, 0, 7); ctx.fill();
    for (let i = 0; i < 40; i++) { ctx.fillStyle = `rgba(255,255,230,${0.3 + (i * 37 % 7) / 10})`; ctx.fillRect((i * 83 - scroll * 0.05) % W < 0 ? (i * 83 - scroll * 0.05) % W + W : (i * 83 - scroll * 0.05) % W, (i * 47) % 90, 1, 1); }
    hills(scroll * 0.2, 128, 14, "#211f4a");
    hills(scroll * 0.45 + 300, 148, 10, "#17163a");

    // ground
    ctx.fillStyle = "#3f3a5c"; ctx.fillRect(0, ground, W, H - ground);
    ctx.fillStyle = "#4ec3a5"; ctx.fillRect(0, ground, W, 4);
    ctx.fillStyle = "#2c7d6d"; for (let i = -(scroll % 8); i < W; i += 8) ctx.fillRect(i, ground + 4, 4, 2);
    ctx.fillStyle = "#332f4d"; for (let i = -(scroll % 16); i < W; i += 16) ctx.fillRect(i, ground + 12, 1, H);

    // spikes
    spikes.forEach((s) => { const sx = Math.round(s - scroll);
      for (let k = 0; k < 3; k++) for (let r = 0; r < 8; r++) { ctx.fillStyle = r < 2 ? "#d8262e" : (r % 2 ? "#c8cad6" : "#9ea2b4"); ctx.fillRect(sx + k * 8 + 4 - Math.ceil(r / 2), ground - 8 + r, Math.ceil(r / 2) * 2 + 1, 1); } });
    // blood drop pickups
    drops.forEach((d) => { const dx = Math.round(d.x - scroll), dy = Math.round(d.y + Math.sin((t + d.x) / 10) * 2);
      ctx.fillStyle = "#dc0f1f"; ctx.fillRect(dx + 2, dy, 2, 2); ctx.fillRect(dx + 1, dy + 2, 4, 2); ctx.fillRect(dx, dy + 4, 6, 3); ctx.fillStyle = "#ffa0a0"; ctx.fillRect(dx + 1, dy + 4, 1, 2); });

    // characters
    const runF = Math.floor(t / 6) % 2;
    DP.drawMap(ctx, DP.dinoFrame(Math.floor(t / 7) % 2, chomp > 0), DP.DINO.pal, Math.round(dinoX), ground - 36, 2);
    const hurt = bite > 40 && Math.floor(t / 3) % 2 === 0;
    if (!hurt) DP.drawMap(ctx, DP.playerFrame(py > 0 ? 2 : runF), DP.PLAYER.pal, playerX, ground - 22 - Math.round(py), 1.4);

    // blood particles
    for (let i = blood.length - 1; i >= 0; i--) {
      const b = blood[i]; b.vy += 0.18; b.x += b.vx - (b.y >= ground ? speed : 0); b.y = Math.min(ground, b.y + b.vy); b.life--;
      ctx.fillStyle = b.y >= ground ? "#7a0a12" : "#c8101d"; ctx.fillRect(Math.round(b.x), Math.round(b.y), b.y >= ground ? 2 : 1, 1);
      if (b.life <= 0 || b.x < -4) blood.splice(i, 1);
    }
    if (chomp > 0) { ctx.fillStyle = "#ffd23f"; ctx.font = "8px 'Press Start 2P', monospace"; ctx.fillText("CHOMP!", Math.round(dinoX) + 6, ground - 44); }

    if (!reduced) requestAnimationFrame(frame);
  }
  frame();
})();
