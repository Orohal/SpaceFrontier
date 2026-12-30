using Godot;
using System;

namespace SpaceFrontier.Audio;

/// <summary>Procedural sound-effect generator (no external audio assets needed).</summary>
public static class AudioFX
{
    private const int SampleRate = 22050;

    public static AudioStreamWav Laser()
    {
        int samples = (int)(SampleRate * 0.12f);
        var data = new byte[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float freq = 900f - 400f * t / 0.12f;
            float env = 1f - t / 0.12f;
            env = env * env;
            short v = (short)(MathF.Sin(t * freq * MathF.Tau) * env * 0.35f * 32767f);
            BitConverter.GetBytes(v).CopyTo(data, i * 2);
        }
        return MakeWav(data, samples);
    }

    public static AudioStreamWav Plasma()
    {
        int samples = (int)(SampleRate * 0.18f);
        var data = new byte[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float freq = 500f - 250f * t / 0.18f;
            float env = 1f - t / 0.18f;
            env = env * env * env;
            short v = (short)(MathF.Sin(t * freq * MathF.Tau) * env * 0.4f * 32767f);
            BitConverter.GetBytes(v).CopyTo(data, i * 2);
        }
        return MakeWav(data, samples);
    }

    public static AudioStreamWav Rocket()
    {
        int samples = (int)(SampleRate * 0.25f);
        var data = new byte[samples * 2];
        var rng = new Random(42);
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float env = 1f - t / 0.25f;
            env = env * env;
            float noise = (float)(rng.NextDouble() * 2 - 1) * 0.5f;
            float tone = MathF.Sin(t * 180f * MathF.Tau) * 0.3f;
            short v = (short)((noise + tone) * env * 0.4f * 32767f);
            BitConverter.GetBytes(v).CopyTo(data, i * 2);
        }
        return MakeWav(data, samples);
    }

    public static AudioStreamWav Explosion()
    {
        int samples = (int)(SampleRate * 0.6f);
        var data = new byte[samples * 2];
        var rng = new Random(99);
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float env = MathF.Exp(-t * 4f);
            float noise = (float)(rng.NextDouble() * 2 - 1);
            float low = MathF.Sin(t * 60f * MathF.Tau) * 0.4f;
            short v = (short)((noise * 0.7f + low) * env * 0.6f * 32767f);
            BitConverter.GetBytes(v).CopyTo(data, i * 2);
        }
        return MakeWav(data, samples);
    }

    public static AudioStreamWav ShieldHit()
    {
        int samples = (int)(SampleRate * 0.08f);
        var data = new byte[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float env = 1f - t / 0.08f;
            env = env * env;
            short v = (short)(MathF.Sin(t * 1400f * MathF.Tau) * env * 0.3f * 32767f);
            BitConverter.GetBytes(v).CopyTo(data, i * 2);
        }
        return MakeWav(data, samples);
    }

    private static AudioStreamWav MakeWav(byte[] data, int samples)
    {
        var wav = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = data
        };
        return wav;
    }
}
