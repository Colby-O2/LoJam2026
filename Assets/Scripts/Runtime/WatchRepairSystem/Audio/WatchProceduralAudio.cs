using System;
using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public sealed class WatchProceduralAudio : IDisposable
    {
        private const int SampleRate = 44100;
        private const float TwoPi = 2.0f * Mathf.PI;

        private readonly List<AudioClip> _ownedClips = new List<AudioClip>();

        public AudioClip Tick { get; private set; }
        public AudioClip Tock { get; private set; }
        public AudioClip Screw { get; private set; }
        public AudioClip Remove { get; private set; }
        public AudioClip Install { get; private set; }
        public AudioClip Blocked { get; private set; }
        public AudioClip Debris { get; private set; }
        public AudioClip WhirLoop { get; private set; }
        public AudioClip UnwindStop { get; private set; }
        public AudioClip WindClick { get; private set; }
        public AudioClip AlarmBell { get; private set; }

        public bool IsBuilt => _ownedClips.Count > 0;

        public void Rebuild(WatchAudioProfileSO profile)
        {
            Dispose();

            float tickFreq = profile != null ? profile.TickBaseFreq : 3400.0f;
            float tockFreq = profile != null ? profile.TockBaseFreq : 2950.0f;
            float decay = profile != null ? profile.TickDecayRate : 110.0f;

            Tick = CreateEscapementClip("Proc_Tick", tickFreq, decay, seed: 101);
            Tock = CreateEscapementClip("Proc_Tock", tockFreq, decay * 1.05f, seed: 202);
            Screw = CreateClickTrainClip("Proc_Screw", 0.22f, clicks: 5, interval: 0.036f, clickWindow: 0.025f, baseFreq: 2600.0f, freqStep: 140.0f, harmRatio: 1.93f, envDecay: 240.0f, noiseDecay: 550.0f, ringAmp: 0.45f, harmAmp: 0.25f, noiseAmp: 0.35f, gain: 0.7f, seed: 303);
            Remove = CreateBrassClinkClip("Proc_Remove", 1550.0f, 0.09f, seed: 404);
            Install = CreateBrassClinkClip("Proc_Install", 2150.0f, 0.075f, seed: 505);
            Blocked = CreateBlockedClip("Proc_Blocked", seed: 606);
            Debris = CreateBrassClinkClip("Proc_Debris", 4200.0f, 0.055f, seed: 707);
            WhirLoop = CreateUnwindWhirClip("Proc_UnwindWhir", seed: 808);
            UnwindStop = CreateUnwindStopClip("Proc_UnwindStop", seed: 909);
            WindClick = CreateClickTrainClip("Proc_WindClick", 0.055f, clicks: 2, interval: 0.016f, clickWindow: 0.022f, baseFreq: 3200.0f, freqStep: 280.0f, harmRatio: 1.77f, envDecay: 280.0f, noiseDecay: 700.0f, ringAmp: 0.50f, harmAmp: 0.30f, noiseAmp: 0.45f, gain: 0.8f, seed: 1010);
            AlarmBell = CreateAlarmBellClip("Proc_AlarmBell", seed: 1111);
        }

        public void Dispose()
        {
            for (int i = 0; i < _ownedClips.Count; i++)
            {
                if (_ownedClips[i] != null)
                {
                    UnityEngine.Object.Destroy(_ownedClips[i]);
                }
            }
            _ownedClips.Clear();

            Tick = Tock = Screw = Remove = Install = Blocked = null;
            Debris = WhirLoop = UnwindStop = WindClick = AlarmBell = null;
        }

        private AudioClip RegisterClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            _ownedClips.Add(clip);
            return clip;
        }

        private static float NextNoise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);

        private AudioClip CreateEscapementClip(string clipName, float baseFreq, float decay, int seed)
        {
            int count = (int)(SampleRate * 0.045f);
            float[] data = new float[count];
            System.Random rng = new System.Random(seed);

            float f2 = baseFreq * 1.68f;
            float f3 = baseFreq * 2.41f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float noise = NextNoise(rng) * Mathf.Exp(-t * 950.0f) * 0.55f;
                float ring =
                    Mathf.Sin(TwoPi * baseFreq * t) * 0.45f +
                    Mathf.Sin(TwoPi * f2 * t) * 0.30f +
                    Mathf.Sin(TwoPi * f3 * t) * 0.20f;

                data[i] = Mathf.Clamp((noise + ring * Mathf.Exp(-t * decay)) * 0.85f, -1.0f, 1.0f);
            }

            return RegisterClip(clipName, data);
        }

        private AudioClip CreateClickTrainClip(
            string clipName, float duration, int clicks, float interval, float clickWindow,
            float baseFreq, float freqStep, float harmRatio, float envDecay, float noiseDecay,
            float ringAmp, float harmAmp, float noiseAmp, float gain, int seed)
        {
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(seed);

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float sample = 0.0f;

                for (int c = 0; c < clicks; c++)
                {
                    float dt = t - c * interval;
                    if (dt < 0.0f || dt > clickWindow) continue;

                    float env = Mathf.Exp(-dt * envDecay);
                    float f = baseFreq + c * freqStep;
                    float ring = Mathf.Sin(TwoPi * f * dt) * ringAmp
                               + Mathf.Sin(TwoPi * (f * harmRatio) * dt) * harmAmp;
                    float transient = NextNoise(rng) * Mathf.Exp(-dt * noiseDecay) * noiseAmp;
                    sample += (ring + transient) * env;
                }

                data[i] = Mathf.Clamp(sample * gain, -1.0f, 1.0f);
            }

            return RegisterClip(clipName, data);
        }

        private AudioClip CreateBrassClinkClip(string clipName, float baseFreq, float duration, int seed)
        {
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(seed);

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float attack = Mathf.Min(1.0f, t * 800.0f);
                float env = attack * Mathf.Exp(-t * (4.5f / duration));

                float tone =
                    Mathf.Sin(TwoPi * baseFreq * t) * 0.50f +
                    Mathf.Sin(TwoPi * (baseFreq * 1.52f) * t) * 0.28f +
                    Mathf.Sin(TwoPi * (baseFreq * 2.27f) * t) * 0.16f;

                float transient = NextNoise(rng) * Mathf.Exp(-t * 600.0f) * 0.35f;
                data[i] = Mathf.Clamp((tone * env + transient) * 0.75f, -1.0f, 1.0f);
            }

            return RegisterClip(clipName, data);
        }

        private AudioClip CreateBlockedClip(string clipName, int seed)
        {
            int count = (int)(SampleRate * 0.08f);
            float[] data = new float[count];
            System.Random rng = new System.Random(seed);

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 65.0f);
                float thud = Mathf.Sin(TwoPi * (210.0f - t * 600.0f) * t) * 0.65f;
                float tap = NextNoise(rng) * Mathf.Exp(-t * 450.0f) * 0.25f;
                data[i] = Mathf.Clamp((thud + tap) * env * 0.8f, -1.0f, 1.0f);
            }

            return RegisterClip(clipName, data);
        }

        private AudioClip CreateUnwindWhirClip(string clipName, int seed)
        {
            const float duration = 0.5f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(seed);

            float[] noiseBuf = new float[count];
            float lp = 0.0f;
            for (int i = 0; i < count; i++)
            {
                float white = NextNoise(rng);
                lp += (white - lp) * 0.25f;
                noiseBuf[i] = white - lp;
            }

            const int fadeLen = 512;
            for (int i = 0; i < fadeLen; i++)
            {
                noiseBuf[i] = Mathf.Lerp(noiseBuf[count - fadeLen + i], noiseBuf[i], (float)i / fadeLen);
            }

            for (int i = 0; i < count; i++)
            {
                float twoPiP = TwoPi * ((float)i / count);

                float toothBuzz =
                    Mathf.Sin(twoPiP * 70.0f) * 0.26f +
                    Mathf.Sin(twoPiP * 140.0f) * 0.22f +
                    Mathf.Sin(twoPiP * 210.0f) * 0.16f +
                    Mathf.Sin(twoPiP * 350.0f) * 0.12f +
                    Mathf.Sin(twoPiP * 560.0f) * 0.08f;

                float flutter = 0.80f + 0.20f * Mathf.Sin(twoPiP * 14.0f);
                float ring = Mathf.Sin(twoPiP * 1120.0f) * 0.08f + Mathf.Sin(twoPiP * 1680.0f) * 0.06f;

                data[i] = Mathf.Clamp((toothBuzz * flutter + ring + noiseBuf[i] * 0.22f) * 0.65f, -1.0f, 1.0f);
            }

            return RegisterClip(clipName, data);
        }

        private AudioClip CreateUnwindStopClip(string clipName, int seed)
        {
            int count = (int)(SampleRate * 0.12f);
            float[] data = new float[count];
            System.Random rng = new System.Random(seed);

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float thud = Mathf.Sin(TwoPi * (165.0f - t * 300.0f) * t) * 0.55f * Mathf.Exp(-t * 48.0f);
                float springSnap = (Mathf.Sin(TwoPi * 1320.0f * t) * 0.22f
                                  + Mathf.Sin(TwoPi * 2410.0f * t) * 0.14f) * Mathf.Exp(-t * 32.0f);
                float transient = NextNoise(rng) * Mathf.Exp(-t * 350.0f) * 0.40f;

                data[i] = Mathf.Clamp((thud + springSnap + transient) * 0.85f, -1.0f, 1.0f);
            }

            return RegisterClip(clipName, data);
        }

        private AudioClip CreateAlarmBellClip(string clipName, int seed)
        {
            const float duration = 0.4f;
            const int strikes = 8;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            System.Random rng = new System.Random(seed);
            float strikeInterval = duration / strikes;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                int strikeIdx = (int)(t / strikeInterval);
                float dt = t - strikeIdx * strikeInterval;

                float fBase = (strikeIdx % 2 == 0) ? 2480.0f : 2620.0f;
                float env = Mathf.Exp(-dt * 42.0f);

                float bell =
                    Mathf.Sin(TwoPi * fBase * dt) * 0.42f +
                    Mathf.Sin(TwoPi * (fBase * 1.49f) * dt) * 0.28f +
                    Mathf.Sin(TwoPi * (fBase * 2.13f) * dt) * 0.18f;

                float clapper = NextNoise(rng) * Mathf.Exp(-dt * 480.0f) * 0.35f;
                data[i] = Mathf.Clamp((bell * env + clapper) * 0.8f, -1.0f, 1.0f);
            }

            return RegisterClip(clipName, data);
        }
    }
}