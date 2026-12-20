using System;
using System.Collections.Generic;
using UnityEngine;

namespace TopCorner.Game
{
    public enum SfxId { Kick, Net, Post, Whistle, Roar, Groan, Ooh, Coin, LevelUp, Click, Save, Bounce, Whoosh, Fire, FullTime }

    /// <summary>
    /// Every sound is synthesized at startup (no audio files): a kick thump, net swish, metallic
    /// clang, referee whistle, crowd roar and groan, coins and a level-up chime, plus a looping
    /// crowd bed whose level follows the action.
    /// </summary>
    public sealed class Sfx : MonoBehaviour
    {
        const int Rate = 44100;
        const int Voices = 10;
        static Sfx _instance;

        readonly Dictionary<SfxId, AudioClip> _clips = new Dictionary<SfxId, AudioClip>();
        readonly List<AudioSource> _voices = new List<AudioSource>();
        AudioSource _bed;
        float _bedTarget = 0.25f;
        int _next;
        System.Random _rng = new System.Random(11);

        public static Sfx Create(Transform parent)
        {
            var go = new GameObject("Sound");
            go.transform.SetParent(parent, false);
            Sfx s = go.AddComponent<Sfx>();
            _instance = s;
            s.Build();
            return s;
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void Build()
        {
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            for (int i = 0; i < Voices; i++)
            {
                AudioSource a = gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0f;
                _voices.Add(a);
            }

            _clips[SfxId.Kick] = Make("kick", 0.22f, Kick);
            _clips[SfxId.Net] = Make("net", 0.5f, Net);
            _clips[SfxId.Post] = Make("post", 1.1f, Post);
            _clips[SfxId.Whistle] = Make("whistle", 0.5f, t => Whistle(t, 0.45f));
            _clips[SfxId.FullTime] = Make("fulltime", 1.6f, FullTime);
            _clips[SfxId.Roar] = Make("roar", 3.2f, Roar);
            _clips[SfxId.Groan] = Make("groan", 1.5f, t => Voices01(t, 1.5f, 210f, 130f, 0.35f));
            _clips[SfxId.Ooh] = Make("ooh", 1.3f, t => Voices01(t, 1.3f, 190f, 260f, 0.3f));
            _clips[SfxId.Coin] = Make("coin", 0.28f, Coin);
            _clips[SfxId.LevelUp] = Make("levelup", 0.7f, LevelUp);
            _clips[SfxId.Click] = Make("click", 0.04f, Click);
            _clips[SfxId.Save] = Make("save", 0.25f, Glove);
            _clips[SfxId.Bounce] = Make("bounce", 0.12f, Bounce);
            _clips[SfxId.Whoosh] = Make("whoosh", 0.45f, Whoosh);
            _clips[SfxId.Fire] = Make("fire", 0.7f, FireUp);

            _bed = gameObject.AddComponent<AudioSource>();
            _bed.clip = MakeBed();
            _bed.loop = true;
            _bed.volume = 0f;
            _bed.spatialBlend = 0f;
            _bed.Play();
        }

        public static void SetMuted(bool muted)
        {
            AudioListener.volume = muted ? 0f : 1f;
        }

        /// <summary>Plays a sound with a little random pitch so repeats never sound identical.</summary>
        public static void Play(SfxId id, float volume = 1f, float pitch = 1f)
        {
            if (_instance == null || !_instance._clips.TryGetValue(id, out AudioClip clip)) return;
            AudioSource a = _instance._voices[_instance._next];
            _instance._next = (_instance._next + 1) % _instance._voices.Count;
            bool tonal = id == SfxId.LevelUp || id == SfxId.Whistle || id == SfxId.FullTime;
            float vary = tonal ? 1f : 1f + ((float)_instance._rng.NextDouble() - 0.5f) * 0.12f;
            a.pitch = Mathf.Clamp(pitch * vary, 0.3f, 3f);
            a.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        /// <summary>Level of the crowd's background noise, 0..1.</summary>
        public static void SetCrowd(float level)
        {
            if (_instance != null) _instance._bedTarget = Mathf.Clamp01(level);
        }

        void Update()
        {
            _bed.volume = Mathf.MoveTowards(_bed.volume, _bedTarget * 0.55f, Time.unscaledDeltaTime * 0.4f);
        }

        // ------------------------------------------------------------------ synthesis

        AudioClip Make(string name, float seconds, Func<float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            _lp1 = _lp2 = _hp1 = 0f;
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = f(i / (float)Rate);
            Finish(data);
            AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>5 ms fades at both ends (no clicks), then normalise to a safe peak.</summary>
        static void Finish(float[] d)
        {
            int fade = Mathf.Min(d.Length / 4, Rate / 200);
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                d[i] *= k;
                d[d.Length - 1 - i] *= k;
            }
            Normalise(d);
        }

        static void Normalise(float[] d)
        {
            float peak = 1e-6f;
            foreach (float v in d) peak = Mathf.Max(peak, Mathf.Abs(v));
            float gain = 0.9f / peak;
            for (int i = 0; i < d.Length; i++) d[i] *= gain;
        }

        // Deterministic white noise and simple filters.
        uint _seed = 1234567u;
        float Noise()
        {
            _seed ^= _seed << 13;
            _seed ^= _seed >> 17;
            _seed ^= _seed << 5;
            return (_seed & 0xFFFFFF) / (float)0xFFFFFF * 2f - 1f;
        }

        float _lp1, _lp2, _hp1;
        float Lowpass(ref float state, float x, float cutoff)
        {
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
            state += a * (x - state);
            return state;
        }

        static float Env(float t, float attack, float decay)
        {
            if (t < attack) return t / attack;
            return Mathf.Exp(-(t - attack) / decay);
        }

        float Kick(float t)
        {
            float freq = Mathf.Lerp(140f, 48f, Mathf.Clamp01(t / 0.09f));
            float body = Mathf.Sin(2f * Mathf.PI * freq * t) * Env(t, 0.002f, 0.06f);
            float click = Lowpass(ref _lp1, Noise(), 3500f) * Env(t, 0.0005f, 0.008f) * 0.8f;
            float leather = Lowpass(ref _lp2, Noise(), 900f) * Env(t, 0.001f, 0.035f) * 0.6f;
            return body + click + leather;
        }

        float Net(float t)
        {
            float n = Lowpass(ref _lp1, Noise(), 2400f) - Lowpass(ref _lp2, Noise(), 300f) * 0.5f;
            float swell = Env(t, 0.02f, 0.14f);
            float thump = Mathf.Sin(2f * Mathf.PI * 70f * t) * Env(t, 0.004f, 0.05f) * 0.6f;
            return n * swell + thump;
        }

        float Post(float t)
        {
            // Inharmonic partials ring like a struck metal tube.
            float[] f = { 523f, 1361f, 2187f, 3406f, 4630f };
            float[] a = { 1f, 0.6f, 0.45f, 0.3f, 0.2f };
            float[] d = { 0.55f, 0.35f, 0.25f, 0.16f, 0.1f };
            float s = 0f;
            for (int i = 0; i < f.Length; i++) s += Mathf.Sin(2f * Mathf.PI * f[i] * t) * a[i] * Mathf.Exp(-t / d[i]);
            float strike = Lowpass(ref _lp1, Noise(), 5000f) * Env(t, 0.0005f, 0.01f) * 1.2f;
            return s * 0.6f + strike;
        }

        static float Whistle(float t, float length)
        {
            float pea = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 32f * t);
            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((length - t) / 0.06f);
            float f = 2950f + 40f * Mathf.Sin(2f * Mathf.PI * 5f * t);
            return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * f * t)) * pea * env;
        }

        static float FullTime(float t)
        {
            if (t < 0.25f) return Whistle(t, 0.25f);
            if (t > 0.38f && t < 0.63f) return Whistle(t - 0.38f, 0.25f);
            if (t > 0.76f && t < 1.56f) return Whistle(t - 0.76f, 0.8f);
            return 0f;
        }

        float Roar(float t)
        {
            float n = Lowpass(ref _lp1, Noise(), 1400f) - Lowpass(ref _lp2, Noise(), 180f);
            float swell = Mathf.Clamp01(t / 0.25f) * Mathf.Exp(-Mathf.Max(0f, t - 0.6f) / 1.1f);
            float chant = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 3.1f * t) * Mathf.Sin(2f * Mathf.PI * 0.7f * t);
            // Many voices shouting together: a cluster of detuned vowels under the noise.
            float voices = 0f;
            for (int i = 0; i < 6; i++)
            {
                float f = 220f + i * 37f + 15f * Mathf.Sin(2f * Mathf.PI * (0.5f + i * 0.13f) * t);
                voices += Mathf.Sin(2f * Mathf.PI * f * t + i) * 0.06f;
            }
            return (n * 1.4f + voices) * swell * chant;
        }

        /// <summary>A crowd vowel sliding from one pitch to another ("ooh", "ohh").</summary>
        float Voices01(float t, float length, float from, float to, float noise)
        {
            float k = Mathf.Clamp01(t / length);
            float env = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((length - t) / 0.4f);
            float s = 0f;
            for (int i = 0; i < 7; i++)
            {
                float f = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k)) * (1f + (i - 3) * 0.018f);
                float vib = 1f + 0.012f * Mathf.Sin(2f * Mathf.PI * (5f + i * 0.4f) * t + i);
                float ph = 2f * Mathf.PI * f * vib * t + i * 1.7f;
                s += (Mathf.Sin(ph) + 0.5f * Mathf.Sin(2f * ph) + 0.25f * Mathf.Sin(3f * ph)) / 7f;
            }
            float breath = (Lowpass(ref _lp1, Noise(), 900f) - Lowpass(ref _lp2, Noise(), 150f)) * noise;
            return Lowpass(ref _hp1, s, 1100f) * env + breath * env;
        }

        static float Coin(float t)
        {
            float f = t < 0.07f ? 988f : 1319f;
            float local = t < 0.07f ? t : t - 0.07f;
            float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.35f + Mathf.Sin(2f * Mathf.PI * f * t) * 0.65f;
            return sq * Mathf.Exp(-local / (t < 0.07f ? 0.05f : 0.12f));
        }

        static float LevelUp(float t)
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            int i = Mathf.Min(3, (int)(t / 0.09f));
            float local = t - i * 0.09f;
            float f = notes[i];
            float tri = Mathf.PingPong(t * f * 4f, 2f) - 1f;
            float decay = i == 3 ? 0.3f : 0.08f;
            return (tri * 0.7f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.2f) * Env(local, 0.004f, decay);
        }

        float Click(float t)
        {
            return (Mathf.Sin(2f * Mathf.PI * 1800f * t) * 0.6f + Noise() * 0.4f) * Env(t, 0.0005f, 0.006f);
        }

        float Glove(float t)
        {
            float slap = Lowpass(ref _lp1, Noise(), 2800f) * Env(t, 0.001f, 0.025f);
            float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 60f, t / 0.25f) * t) * Env(t, 0.003f, 0.07f);
            return slap * 0.9f + thud;
        }

        float Bounce(float t)
        {
            return Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 70f, t / 0.12f) * t) * Env(t, 0.002f, 0.03f)
                   + Lowpass(ref _lp1, Noise(), 1200f) * Env(t, 0.001f, 0.01f) * 0.4f;
        }

        float Whoosh(float t)
        {
            float cutoff = Mathf.Lerp(600f, 3200f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.45f)));
            float n = Lowpass(ref _lp1, Noise(), cutoff) - Lowpass(ref _lp2, Noise(), 200f);
            return n * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.45f));
        }

        float FireUp(float t)
        {
            float cutoff = Mathf.Lerp(300f, 2500f, Mathf.Clamp01(t / 0.3f));
            float roar = Lowpass(ref _lp1, Noise(), cutoff) * Env(t, 0.12f, 0.25f);
            float rise = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(200f, 600f, Mathf.Clamp01(t / 0.4f)) * t) * Env(t, 0.05f, 0.2f) * 0.3f;
            return roar + rise;
        }

        AudioClip MakeBed()
        {
            const float seconds = 6f;
            int n = (int)(seconds * Rate);
            var d = new float[n];
            float slow;
            _lp1 = _lp2 = _hp1 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float murmur = Lowpass(ref _lp1, Noise(), 700f) - Lowpass(ref _lp2, Noise(), 120f);
                slow = Lowpass(ref _hp1, Noise(), 1.5f);
                float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / seconds * 2f) + slow * 2f;
                d[i] = murmur * swell;
            }
            // Crossfade the ends so the loop has no seam.
            int x = Rate / 2;
            for (int i = 0; i < x; i++)
            {
                float k = i / (float)x;
                d[i] = d[i] * k + d[n - x + i] * (1f - k);
            }
            var loop = new float[n - x];
            Array.Copy(d, loop, n - x);
            Normalise(loop);
            for (int i = 0; i < loop.Length; i++) loop[i] *= 0.6f;
            AudioClip clip = AudioClip.Create("crowd", loop.Length, 1, Rate, false);
            clip.SetData(loop, 0);
            return clip;
        }
    }
}
