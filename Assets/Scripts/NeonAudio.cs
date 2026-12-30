using System;
using UnityEngine;

/// <summary>
/// Процедурный синтезатор звуков: все клипы собираются кодом при старте,
/// поэтому игре не нужны внешние аудиоассеты.
/// </summary>
public static class NeonAudio
{
    public const int Rate = 44100;

    static AudioClip Make(string name, float seconds, Func<float, float> fn)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(seconds * Rate));
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            data[i] = Mathf.Clamp(fn(t), -1f, 1f);
        }
        AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float Saw(float phase)
    {
        float x = phase / (2f * Mathf.PI);
        x -= Mathf.Floor(x);
        return x * 2f - 1f;
    }

    static float Tri(float phase)
    {
        float x = phase / (2f * Mathf.PI);
        x -= Mathf.Floor(x);
        return 1f - 4f * Mathf.Abs(x - 0.5f);
    }

    public static AudioClip Shoot()
    {
        float dur = 0.09f;
        return Make("snd_shoot", dur, t =>
        {
            float k = t / dur;
            float f0 = 1150f, f1 = 460f;
            float ph = 2f * Mathf.PI * (f0 * t + (f1 - f0) * t * t / (2f * dur));
            float env = Mathf.Clamp01(t * 300f) * Mathf.Exp(-t * 42f);
            return (Mathf.Sin(ph) * 0.7f + Saw(ph) * 0.25f) * env * 0.2f;
        });
    }

    public static AudioClip Hit()
    {
        float dur = 0.07f;
        var rnd = new System.Random(11);
        return Make("snd_hit", dur, t =>
        {
            float env = Mathf.Exp(-t * 55f);
            float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
            return (noise * 0.5f + Mathf.Sin(2f * Mathf.PI * 820f * t) * 0.5f) * env * 0.17f;
        });
    }

    public static AudioClip Explode()
    {
        float dur = 0.42f;
        var rnd = new System.Random(23);
        float lp = 0f;
        return Make("snd_explode", dur, t =>
        {
            float n = (float)(rnd.NextDouble() * 2.0 - 1.0);
            lp += (n - lp) * 0.14f;
            float env = Mathf.Exp(-t * 7.5f);
            float thump = Mathf.Sin(2f * Mathf.PI * (95f - 70f * t) * t) * Mathf.Exp(-t * 16f);
            return (lp * 1.3f * env + thump * 0.4f) * 0.55f;
        });
    }

    public static AudioClip Hurt()
    {
        float dur = 0.34f;
        return Make("snd_hurt", dur, t =>
        {
            float k = t / dur;
            float f0 = 230f, f1 = 62f;
            float ph = 2f * Mathf.PI * (f0 * t + (f1 - f0) * t * t / (2f * dur));
            float env = Mathf.Clamp01(t * 200f) * Mathf.Exp(-t * 6f);
            return (Saw(ph) * 0.6f + Mathf.Sin(ph) * 0.5f) * env * 0.22f;
        });
    }

    public static AudioClip Dash()
    {
        float dur = 0.22f;
        var rnd = new System.Random(37);
        float lp = 0f;
        return Make("snd_dash", dur, t =>
        {
            float n = (float)(rnd.NextDouble() * 2.0 - 1.0);
            lp += (n - lp) * Mathf.Lerp(0.06f, 0.5f, t / dur);
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / dur));
            float sweep = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 880f, t / dur) * t);
            return (lp * env * 0.5f + sweep * env * 0.08f) * 0.45f;
        });
    }

    public static AudioClip Pickup()
    {
        float dur = 0.34f;
        float[] notes = { 783.99f, 987.77f, 1318.51f };
        float step = dur / 3f;
        return Make("snd_pickup", dur, t =>
        {
            int idx = Mathf.Min(2, (int)(t / step));
            float lt = t - idx * step;
            float env = Mathf.Exp(-lt * 16f);
            float ph = 2f * Mathf.PI * notes[idx] * lt;
            return (Mathf.Sin(ph) * 0.6f + Tri(ph) * 0.4f) * env * 0.16f;
        });
    }

    public static AudioClip Wave()
    {
        float dur = 0.55f;
        return Make("snd_wave", dur, t =>
        {
            float f = t < 0.22f ? 392f : 587.33f;
            float lt = t < 0.22f ? t : t - 0.22f;
            float env = Mathf.Clamp01(lt * 120f) * Mathf.Exp(-lt * 8f);
            float ph = 2f * Mathf.PI * f * lt;
            return (Tri(ph) * 0.7f + Mathf.Sin(ph * 2f) * 0.2f) * env * 0.13f;
        });
    }

    public static AudioClip Click()
    {
        float dur = 0.05f;
        return Make("snd_click", dur, t => Mathf.Sin(2f * Mathf.PI * 1000f * t) * Mathf.Clamp01(t * 400f) * Mathf.Exp(-t * 70f) * 0.14f);
    }

    public static AudioClip GameOver()
    {
        float dur = 1.1f;
        return Make("snd_gameover", dur, t =>
        {
            float k = t / dur;
            float f0 = 330f, f1 = 55f;
            float ph = 2f * Mathf.PI * (f0 * t + (f1 - f0) * t * t / (2f * dur));
            float env = Mathf.Clamp01(t * 30f) * Mathf.Pow(1f - k, 0.8f);
            return (Saw(ph) * 0.35f + Mathf.Sin(ph) * 0.6f) * env * 0.24f;
        });
    }

    public static AudioClip CreateMusic()
    {
        float beat = 0.4f;
        int beats = 16;
        float dur = beat * beats;
        int n = Mathf.RoundToInt(dur * Rate);
        float[] data = new float[n];
        float[] bass = { 110f, 110f, 130.81f, 110f, 98f, 98f, 146.83f, 123.47f, 110f, 110f, 130.81f, 110f, 164.81f, 146.83f, 130.81f, 123.47f };
        float[] arp = { 440f, 523.25f, 659.25f, 523.25f };
        var rnd = new System.Random(5);
        float half = beat * 0.5f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            int bi = (int)(t / beat) % beats;
            float lt = t - (int)(t / beat) * beat;
            float bf = bass[bi];
            float env = Mathf.Clamp01(lt * 250f) * Mathf.Exp(-lt * 4.2f);
            float ph = 2f * Mathf.PI * bf * lt;
            float bassS = (Mathf.Sin(ph) * 0.7f + Tri(ph) * 0.3f) * env * 0.24f;

            int hi = (int)(t / half);
            float ht = t - hi * half;
            float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
            float hat = noise * Mathf.Exp(-ht * 120f) * (ht < 0.08f ? 1f : 0f) * 0.035f;

            float kick = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 42f, Mathf.Clamp01(lt / 0.14f)) * lt) * Mathf.Exp(-lt * 18f) * 0.18f;

            float af = arp[(int)(t / beat) % 4];
            float aenv = Mathf.Clamp01(lt * 60f) * Mathf.Exp(-lt * 7f);
            float lead = Tri(2f * Mathf.PI * af * lt) * aenv * 0.035f;

            data[i] = Mathf.Clamp(bassS + hat + kick + lead, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("music_neon", n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
