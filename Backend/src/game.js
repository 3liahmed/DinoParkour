// Game rules shared by the API (keep in sync with the Unity project)
module.exports = {
  LEVEL_COUNT: 100,
  WORLD_NAMES: ["Green Jungle", "Scorching Desert", "Frozen Peaks", "Volcano Rush", "Midnight Ruins"],
  MIN_LEVEL_TIME_MS: 4000, // anything faster is impossible -> rejected
  MAX_LEVEL_TIME_MS: 60 * 60 * 1000,
  DEATH_CAUSES: ["dino", "spikes", "saw", "fall", "parkour"],
  worldOf(level) {
    const w = Math.floor((level - 1) / 10);
    return { world: w + 1, name: this.WORLD_NAMES[w % 5] + (w >= 5 ? " II" : "") };
  },
};
