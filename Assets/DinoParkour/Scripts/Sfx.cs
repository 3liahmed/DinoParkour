using UnityEngine;

namespace DinoParkour
{
    /// <summary>All sound effects and the music loop are synthesised in code (chiptune style).</summary>
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        const int SR = 44100;

        public AudioClip Jump, AirJump, WallJump, Dash, Hurt, Pickup, Roar, Chomp, Checkpoint, Win, Land, Spring, Crumble, Die, Click, Lose;

        AudioSource[] voices;
        int nextVoice;
        AudioSource music;

        void Awake()
        {
            I = this;
            voices = new AudioSource[8];
            for (int i = 0; i < voices.Length; i++)
            {
                voices[i] = gameObject.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
            }
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.volume = 0.22f;

            Jump = Tone("jump", 0.16f, 330, 720, 1, 0f, 0.30f);
            AirJump = Tone("airjump", 0.18f, 520, 1100, 1, 0f, 0.26f);
            WallJump = Tone("walljump", 0.15f, 420, 860, 3, 0.1f, 0.35f);
            Dash = Tone("dash", 0.22f, 900, 200, 0, 0.75f, 0.35f);
            Hurt = Tone("hurt", 0.30f, 300, 90, 1, 0.45f, 0.45f);
            Pickup = Seq("pickup", new[] { 84, 91 }, 0.06f, 1, 0.22f);
            Roar = Tone("roar", 1.3f, 140, 60, 2, 0.55f, 0.65f, 0.12f);
            Chomp = Tone("chomp", 0.14f, 180, 60, 1, 0.6f, 0.55f);
            Checkpoint = Seq("checkpoint", new[] { 72, 76, 79, 84 }, 0.08f, 3, 0.35f);
            Win = Seq("win", new[] { 72, 76, 79, 84, 79, 84, 88 }, 0.11f, 1, 0.28f);
            Land = Tone("land", 0.08f, 160, 60, 0, 0.6f, 0.30f);
            Spring = Tone("spring", 0.35f, 200, 1200, 3, 0f, 0.40f, 0.06f);
            Crumble = Tone("crumble", 0.35f, 120, 50, 2, 0.8f, 0.35f);
            Die = Seq("die", new[] { 67, 63, 60, 55, 48 }, 0.13f, 1, 0.35f);
            Click = Tone("click", 0.05f, 900, 700, 1, 0f, 0.15f);
            Lose = Seq("lose", new[] { 60, 59, 58, 57 }, 0.22f, 2, 0.30f);

            music.clip = MakeMusic();
        }

        public static void Play(AudioClip c, float vol = 1f, float pitchVar = 0.06f)
        {
            if (I == null || c == null) return;
            var v = I.voices[I.nextVoice];
            I.nextVoice = (I.nextVoice + 1) % I.voices.Length;
            v.pitch = 1f + Random.Range(-pitchVar, pitchVar);
            v.PlayOneShot(c, vol);
        }

        public static void MusicOn(bool on)
        {
            if (I == null || I.music == null) return;
            if (on && !I.music.isPlaying) I.music.Play();
            if (!on && I.music.isPlaying) I.music.Stop();
        }

        static float Midi(int m) { return 440f * Mathf.Pow(2f, (m - 69) / 12f); }

        static float Wave(int wave, float p)
        {
            switch (wave)
            {
                case 0: return Mathf.Sin(p * Mathf.PI * 2f);
                case 1: return p < 0.5f ? 0.8f : -0.8f;
                case 2: return 2f * p - 1f;
                default: return 1f - 4f * Mathf.Abs(p - 0.5f);
            }
        }

        static uint seed = 22222;
        static float Noise()
        {
            seed = seed * 1664525u + 1013904223u;
            return ((seed >> 9) / 8388608f) * 2f - 1f;
        }

        /// <summary>wave: 0 sine, 1 square, 2 saw, 3 triangle.</summary>
        static AudioClip Tone(string name, float dur, float f0, float f1, int wave, float noise, float vol, float vibrato = 0f)
        {
            int n = (int)(dur * SR);
            var d = new float[n];
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                float t = i / (float)SR;
                float f = Mathf.Lerp(f0, f1, k) * (1f + vibrato * Mathf.Sin(t * Mathf.PI * 2f * 28f));
                ph += f / SR;
                float p = (float)(ph - System.Math.Floor(ph));
                float s = Wave(wave, p) * (1f - noise) + Noise() * noise;
                float env = Mathf.Min(1f, i / (SR * 0.004f)) * Mathf.Pow(1f - k, 1.6f);
                d[i] = Mathf.Clamp(s * env * vol, -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(d, 0);
            return clip;
        }

        static AudioClip Seq(string name, int[] notes, float noteDur, int wave, float vol)
        {
            int per = (int)(noteDur * SR);
            int n = per * notes.Length + SR / 10;
            var d = new float[n];
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                int idx = Mathf.Min(i / per, notes.Length - 1);
                float local = (i - idx * per) / (float)per;
                if (i >= per * notes.Length) local = 1f + (i - per * notes.Length) / (float)(SR / 10);
                ph += Midi(notes[idx]) / SR;
                float p = (float)(ph - System.Math.Floor(ph));
                float env = Mathf.Clamp01(1.25f - local * 0.6f);
                if (i >= per * notes.Length) env = Mathf.Clamp01(1f - (local - 1f)) * 0.65f;
                d[i] = Wave(wave, p) * env * vol;
            }
            var clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(d, 0);
            return clip;
        }

        /// <summary>A short driving chase loop: bass + arpeggio + hi-hats.</summary>
        static AudioClip MakeMusic()
        {
            const float bpm = 150f;
            float step = 60f / bpm / 2f;               // eighth notes
            int[] bass = { 45, 45, 57, 45, 45, 57, 45, 55, 43, 43, 55, 43, 43, 55, 43, 53,
                           41, 41, 53, 41, 41, 53, 41, 52, 40, 40, 52, 40, 44, 44, 47, 52 };
            int[] lead = { 69, 72, 76, 72, 69, 72, 76, 79, 67, 71, 74, 71, 67, 71, 74, 77,
                           65, 69, 72, 69, 65, 69, 72, 76, 64, 68, 71, 68, 76, 74, 71, 68 };
            int steps = bass.Length * 2;              // play the pattern twice, lead only second time
            int per = (int)(step * SR);
            int n = per * steps;
            var d = new float[n];
            double pb = 0, pl = 0;
            for (int i = 0; i < n; i++)
            {
                int s = i / per;
                float local = (i - s * per) / (float)per;
                int b = bass[s % bass.Length];
                pb += Midi(b) / SR;
                float bp = (float)(pb - System.Math.Floor(pb));
                float v = Wave(1, bp) * 0.30f * Mathf.Clamp01(1.1f - local * 0.7f);
                if (s >= bass.Length)
                {
                    int l = lead[s % lead.Length];
                    pl += Midi(l) / SR;
                    float lp = (float)(pl - System.Math.Floor(pl));
                    v += Wave(3, lp) * 0.22f * Mathf.Clamp01(1f - local * 0.8f);
                }
                if (local < 0.18f) v += Noise() * 0.10f * (1f - local / 0.18f) * (s % 2 == 1 ? 1.4f : 0.6f);
                if (s % 4 == 0 && local < 0.3f) v += Mathf.Sin(local * 60f) * 0.35f * (1f - local / 0.3f); // kick
                d[i] = Mathf.Clamp(v, -1f, 1f);
            }
            var clip = AudioClip.Create("music", n, 1, SR, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
