using System;
using UnityEngine;
using Random = System.Random;

namespace HarborBay
{
    /// <summary>
    /// All sound effects are synthesized at startup, so the slice ships with zero audio assets.
    /// Swap these for recorded/produced clips later without touching gameplay code.
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 22050;
        public static AudioClip Gunshot, Punch, Explosion, Engine, Siren, Honk, Crash, Pickup, Alert, Thunder, Success, Fail;

        public static void Init()
        {
            if (Gunshot) return;
            var rng = new Random(7);
            float Noise() => (float)rng.NextDouble() * 2f - 1f;

            Gunshot = Make("Gunshot", 0.35f, t => (Noise() * Mathf.Exp(-t * 28f) * 0.9f + Mathf.Sin(t * 2 * Mathf.PI * 90f) * Mathf.Exp(-t * 18f)));
            Punch = Make("Punch", 0.15f, t => Mathf.Sin(t * 2 * Mathf.PI * (120f - t * 400f)) * Mathf.Exp(-t * 30f) + Noise() * 0.3f * Mathf.Exp(-t * 60f));
            float lp = 0f;
            Explosion = Make("Explosion", 1.6f, t =>
            {
                lp += (Noise() - lp) * 0.08f;
                return (lp * 3f + Mathf.Sin(t * 2 * Mathf.PI * 45f) * 0.6f) * Mathf.Exp(-t * 2.5f);
            });
            // Engine: 1 second loop, whole number of cycles so it loops cleanly
            Engine = Make("Engine", 1f, t =>
            {
                float saw = 2f * Mathf.Repeat(t * 55f, 1f) - 1f;
                float sq = Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * 110f));
                return (saw * 0.5f + sq * 0.15f + Mathf.Sin(t * 2 * Mathf.PI * 27.5f) * 0.4f) * 0.6f;
            });
            double phase = 0;
            Siren = Make("Siren", 2f, t =>
            {
                float f = 800f + 350f * Mathf.Sin(t * Mathf.PI);
                phase += 2 * Math.PI * f / Rate;
                return (float)Math.Sin(phase) * 0.5f;
            });
            Honk = Make("Honk", 0.45f, t => (Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * 392f)) + Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * 494f))) * 0.25f * Env(t, 0.45f, 0.02f, 0.05f));
            Crash = Make("Crash", 0.5f, t => Noise() * Mathf.Exp(-t * 10f) * 0.9f);
            Pickup = Make("Pickup", 0.35f, t => Mathf.Sin(t * 2 * Mathf.PI * (t < 0.12f ? 880f : 1320f)) * Env(t, 0.35f, 0.005f, 0.15f) * 0.6f);
            Alert = Make("Alert", 0.5f, t => Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * (t < 0.25f ? 660f : 520f))) * 0.2f * Env(t, 0.5f, 0.01f, 0.05f));
            lp = 0f;
            Thunder = Make("Thunder", 3f, t =>
            {
                lp += (Noise() - lp) * 0.03f;
                return lp * 5f * Mathf.Exp(-t * 1.2f) * (0.6f + 0.4f * Mathf.Sin(t * 13f));
            });
            Success = Make("Success", 1.2f, t =>
            {
                int step = Mathf.Min(3, (int)(t / 0.15f));
                float[] notes = { 523f, 659f, 784f, 1047f };
                return Mathf.Sin(t * 2 * Mathf.PI * notes[step]) * 0.5f * Env(t, 1.2f, 0.01f, 0.6f);
            });
            Fail = Make("Fail", 1f, t => Mathf.Sin(t * 2 * Mathf.PI * (330f - t * 140f)) * 0.5f * Env(t, 1f, 0.01f, 0.5f));
        }

        static float Env(float t, float len, float attack, float release)
        {
            if (t < attack) return t / attack;
            if (t > len - release) return Mathf.Clamp01((len - t) / release);
            return 1f;
        }

        static AudioClip Make(string name, float seconds, Func<float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------- Music ----------

        public class Station
        {
            public string Name, Genre;
            public float Bpm;
            public int Root;                 // MIDI note of the key
            public int[][] Chords;           // semitone offsets from root, one chord per bar
            public bool Drums, FourOnFloor, Arp, Crackle;
            public float ArpLevel = 0.12f, PadLevel = 0.14f, BassLevel = 0.3f;
            public AudioClip Clip;
        }

        public static readonly Station[] Stations =
        {
            new Station
            {
                Name = "Neon Tide 98.1", Genre = "Synthwave", Bpm = 100, Root = 57, Drums = true, Arp = true,
                Chords = new[] { new[] { 0, 3, 7 }, new[] { -4, 0, 3 }, new[] { 3, 7, 10 }, new[] { -2, 2, 5 } }
            },
            new Station
            {
                Name = "Harbor Heat 104.7", Genre = "Beach House", Bpm = 122, Root = 60, Drums = true, FourOnFloor = true,
                ArpLevel = 0.08f, PadLevel = 0.18f,
                Chords = new[] { new[] { 0, 3, 7, 10 }, new[] { 5, 8, 12 }, new[] { -2, 2, 5, 9 }, new[] { 3, 7, 10, 14 } }
            },
            new Station
            {
                Name = "Marsh Static 88.3", Genre = "Lo-fi", Bpm = 78, Root = 53, Drums = true, Crackle = true,
                PadLevel = 0.2f, BassLevel = 0.25f,
                Chords = new[] { new[] { 0, 4, 7, 11 }, new[] { 2, 5, 9, 12 }, new[] { -3, 0, 4, 7 }, new[] { -5, -1, 2, 5 } }
            },
            new Station
            {
                Name = "Low Sun FM 91.5", Genre = "Ambient", Bpm = 60, Root = 50, Arp = true, ArpLevel = 0.08f,
                PadLevel = 0.25f, BassLevel = 0.18f,
                Chords = new[] { new[] { 0, 7, 14 }, new[] { 5, 9, 12 }, new[] { 3, 10, 15 }, new[] { -2, 5, 9 } }
            },
        };

        static float Freq(float midi) => 440f * Mathf.Pow(2f, (midi - 69f) / 12f);

        /// <summary>Synthesizes an 8-bar loop for a station (original procedural music).</summary>
        public static AudioClip MakeStationClip(Station s)
        {
            if (s.Clip) return s.Clip;
            var rng = new Random(s.Name.GetHashCode());
            int bars = 8;
            float beatLen = 60f / s.Bpm;
            float total = bars * 4 * beatLen;
            int n = Mathf.CeilToInt(total * Rate);
            var data = new float[n];
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float beat = t / beatLen;
                int bar = (int)(beat / 4f) % bars;
                int[] chord = s.Chords[bar % s.Chords.Length];
                float inBeat = beat - Mathf.Floor(beat);
                float v = 0f;

                // Pad: sustained chord tones
                foreach (int c in chord)
                {
                    float f = Freq(s.Root + c);
                    v += (Mathf.Sin(t * 2 * Mathf.PI * f) + 0.5f * Mathf.Sin(t * 2 * Mathf.PI * f * 1.003f)) * s.PadLevel * 0.5f;
                }

                // Bass: eighth notes on the root, saw wave
                float eighth = beat * 2f;
                float inEighth = eighth - Mathf.Floor(eighth);
                float bf = Freq(s.Root + chord[0] - 12);
                float saw = 2f * Mathf.Repeat(t * bf, 1f) - 1f;
                v += saw * s.BassLevel * Mathf.Exp(-inEighth * 3f) * 0.6f;

                // Arpeggio: sixteenths cycling the chord an octave up
                if (s.Arp)
                {
                    int six = (int)(beat * 4f);
                    float inSix = beat * 4f - six;
                    float af = Freq(s.Root + 12 + chord[six % chord.Length]);
                    v += Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * af)) * s.ArpLevel * Mathf.Exp(-inSix * 5f);
                }

                // Drums
                if (s.Drums)
                {
                    int beatIdx = (int)beat % 4;
                    bool kick = s.FourOnFloor || beatIdx == 0 || beatIdx == 2;
                    if (kick)
                    {
                        float kf = 50f + 90f * Mathf.Exp(-inBeat * beatLen * 30f);
                        v += Mathf.Sin(inBeat * beatLen * 2 * Mathf.PI * kf) * Mathf.Exp(-inBeat * beatLen * 9f) * 0.7f;
                    }
                    if (beatIdx == 1 || beatIdx == 3)
                        v += ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-inBeat * beatLen * 18f) * 0.3f;
                    float hatPhase = Mathf.Repeat(beat * 2f, 1f);
                    if (beat * 2f % 2f >= 1f)
                        v += ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-hatPhase * beatLen * 60f) * 0.12f;
                }

                if (s.Crackle && rng.NextDouble() < 0.0008) v += ((float)rng.NextDouble() - 0.5f) * 0.6f;

                lp += (v - lp) * 0.35f;  // gentle low-pass for warmth
                data[i] = (float)Math.Tanh(lp * 0.9f);
            }

            s.Clip = AudioClip.Create(s.Name, n, 1, Rate, false);
            s.Clip.SetData(data, 0);
            return s.Clip;
        }
    }
}
