// Procedural SFX / music generator for Expcor.
// Usage: dotnet run sfxgen.cs -- <outDir> [only-name]
using System;
using System.IO;
using System.Collections.Generic;

string outDir = args.Length > 0 ? args[0] : "out";
string only = args.Length > 1 ? args[1] : null;
Directory.CreateDirectory(outDir);

var gens = new List<(string name, Func<float[][]> make)>
{
    ("SFX_Player_SilencedShot", () => Mono(Snd.SilencedShot())),
    ("SFX_Enemy_RifleShot",     () => Mono(Snd.RifleShot())),
    ("SFX_Player_Hurt",         () => Mono(Snd.PlayerHurt())),
    ("SFX_Player_Death",        () => Mono(Snd.PlayerDeath())),
    ("SFX_Enemy_Alert",         () => Mono(Snd.EnemyAlert())),
    ("UI_Hover",                () => Mono(Snd.UiHover())),
    ("UI_Click",                () => Mono(Snd.UiClick())),
    ("UI_Back",                 () => Mono(Snd.UiBack())),
    ("SFX_Interact",            () => Mono(Snd.Interact())),
    ("SFX_Pickup",              () => Mono(Snd.Pickup())),
    ("SFX_Door_Open",           () => Mono(Snd.DoorOpen())),
    ("SFX_Hack_Start",          () => Mono(Snd.HackStart())),
    ("SFX_Hack_Loop",           () => Mono(Snd.HackLoop())),
    ("SFX_Hack_Node",           () => Mono(Snd.HackNode())),
    ("SFX_Hack_Success",        () => Mono(Snd.HackSuccess())),
    ("SFX_Hack_Fail",           () => Mono(Snd.HackFail())),
    ("SFX_Box_Hit",             () => Mono(Snd.BoxHit())),
    ("SFX_Box_Destroy",         () => Mono(Snd.BoxDestroy())),
    ("SFX_Wood_Break",          () => Mono(Snd.WoodBreak())),
    ("SFX_Cam_Charge",          () => Mono(Snd.CamCharge())),
    ("SFX_Cam_Laser",           () => Mono(Snd.CamLaser())),
    ("SFX_Cam_Explode",         () => Mono(Snd.CamExplode())),
    ("STING_MissionFailed",     () => Snd.MissionFailed()),
    ("STING_MissionComplete",   () => Snd.MissionComplete()),
    ("MUS_Gameplay_Loop",       () => Snd.GameplayMusic()),
};
for (int v = 1; v <= 5; v++) { int vv = v; gens.Add(($"SFX_Footstep_0{v}", () => Mono(Snd.Footstep(vv)))); }
gens.Add(("SFX_Weapon_DryFire", () => Mono(Snd.DryFire())));
gens.Add(("SFX_Weapon_Reload",  () => Mono(Snd.Reload())));
// guard death cries: fully synthesized vocals (no TTS)
gens.Add(("VO_Guard_Death_01",  () => Mono(Vocal.DeathHitCollapse())));
gens.Add(("VO_Guard_Death_02",  () => Mono(Vocal.DeathChoke())));
gens.Add(("VO_Guard_Death_03",  () => Mono(Vocal.DeathScream())));
// stealth takedown (timed to the 7.567s paired montage, frame-accurate key moments)
gens.Add(("SFX_Takedown_Foley", () => Mono(Takedown.Foley())));
gens.Add(("VO_Guard_Takedown",  () => Mono(Takedown.GuardVoice())));

// Voice lines: raw Windows TTS recordings (from Tools/AudioGen/make_voices.ps1) are processed into guard shouts.
// Usage: dotnet run sfxgen.cs -- <outDir> voices <ttsDir>
if (only == "voices")
{
    string tts = args[2];
    // each variant index gets its own "man": pitch and amount of strain
    double[] pitches = { 0.86, 0.79, 0.93, 0.83 };
    double[] drives = { 2.6, 3.2, 2.2, 2.9 };
    foreach (var sit in new[] { "Spotted", "InRange", "Chase", "Search" })
        for (int i = 1; i <= 4; i++)
        {
            string name = $"VO_Guard_{sit}_{i:D2}";
            var v = Voice.Shout(Dsp.ReadWav(Path.Combine(tts, name + ".wav")), pitches[i - 1], drives[i - 1]);
            Dsp.WriteWav(Path.Combine(outDir, name + ".wav"), new[] { v });
            Console.WriteLine($"{name}: {v.Length / (double)Dsp.SR:0.00}s");
        }
    return;
}

foreach (var g in gens)
{
    if (only != null && g.name != only) continue;
    var ch = g.make();
    string path = Path.Combine(outDir, g.name + ".wav");
    Dsp.WriteWav(path, ch);
    Console.WriteLine($"{g.name}: {ch[0].Length / (double)Dsp.SR:0.00}s, {ch.Length}ch");
}

static float[][] Mono(float[] b) => new[] { b };

static class Dsp
{
    public const int SR = 44100;
    public static Random Rng = new Random(1337);

    public static int N(double sec) => (int)(sec * SR);
    public static float[] Buf(double sec) => new float[N(sec)];
    public static double Rand() => Rng.NextDouble() * 2 - 1;

    public static float[] Noise(double sec) { var b = Buf(sec); for (int i = 0; i < b.Length; i++) b[i] = (float)Rand(); return b; }

    // envelope: linear attack, exponential decay (tau seconds)
    public static void Env(float[] b, double attack, double tau, double start = 0)
    {
        for (int i = 0; i < b.Length; i++)
        {
            double t = i / (double)SR - start;
            double e = t < 0 ? 0 : (t < attack ? t / attack : Math.Exp(-(t - attack) / tau));
            b[i] *= (float)e;
        }
    }

    // oscillator with frequency function f(t)
    public static float[] Osc(double sec, Func<double, double> freq, string wave = "sin", double phase0 = 0)
    {
        var b = Buf(sec); double ph = phase0;
        for (int i = 0; i < b.Length; i++)
        {
            double t = i / (double)SR;
            ph += freq(t) / SR; ph -= Math.Floor(ph);
            b[i] = (float)Wave(wave, ph);
        }
        return b;
    }

    public static double Wave(string w, double ph) => w switch
    {
        "sin" => Math.Sin(2 * Math.PI * ph),
        "saw" => 2 * ph - 1,
        "sqr" => ph < 0.5 ? 1 : -1,
        "tri" => 4 * Math.Abs(ph - 0.5) - 1,
        _ => 0
    };

    // RBJ biquad, type: lp, hp, bp
    public static void Biquad(float[] b, string type, Func<double, double> fc, double q = 0.707)
    {
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (int i = 0; i < b.Length; i++)
        {
            double f = Math.Clamp(fc(i / (double)SR), 20, SR * 0.45);
            double w0 = 2 * Math.PI * f / SR, cs = Math.Cos(w0), sn = Math.Sin(w0), alpha = sn / (2 * q);
            double b0, b1, b2, a0 = 1 + alpha, a1 = -2 * cs, a2 = 1 - alpha;
            switch (type)
            {
                case "lp": b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = (1 - cs) / 2; break;
                case "hp": b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = (1 + cs) / 2; break;
                default: b0 = alpha; b1 = 0; b2 = -alpha; break;
            }
            double x0 = b[i];
            double y0 = (b0 * x0 + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0;
            x2 = x1; x1 = x0; y2 = y1; y1 = y0;
            b[i] = (float)y0;
        }
    }
    public static void Biquad(float[] b, string type, double fc, double q = 0.707) => Biquad(b, type, _ => fc, q);

    public static void Gain(float[] b, double g) { for (int i = 0; i < b.Length; i++) b[i] *= (float)g; }

    public static void Mix(float[] dst, float[] src, double atSec = 0, double g = 1)
    {
        int o = N(atSec);
        for (int i = 0; i < src.Length && o + i < dst.Length; i++) if (o + i >= 0) dst[o + i] += (float)(src[i] * g);
    }

    public static void SoftClip(float[] b, double drive)
    {
        double norm = Math.Tanh(drive);
        for (int i = 0; i < b.Length; i++) b[i] = (float)(Math.Tanh(b[i] * drive) / norm);
    }

    public static void Normalize(float[] b, double peak)
    {
        float m = 1e-9f; foreach (var s in b) m = Math.Max(m, Math.Abs(s));
        Gain(b, peak / m);
    }
    public static void Normalize(float[][] ch, double peak)
    {
        float m = 1e-9f; foreach (var c in ch) foreach (var s in c) m = Math.Max(m, Math.Abs(s));
        foreach (var c in ch) Gain(c, peak / m);
    }

    public static void FadeOut(float[] b, double sec)
    {
        int n = Math.Min(N(sec), b.Length);
        for (int i = 0; i < n; i++) b[b.Length - 1 - i] *= (float)(i / (double)n);
    }
    public static void FadeIn(float[] b, double sec)
    {
        int n = Math.Min(N(sec), b.Length);
        for (int i = 0; i < n; i++) b[i] *= (float)(i / (double)n);
    }

    public static void Bitcrush(float[] b, int levels, int hold)
    {
        float last = 0;
        for (int i = 0; i < b.Length; i++)
        {
            if (i % hold == 0) last = (float)(Math.Round(b[i] * levels) / levels);
            b[i] = last;
        }
    }

    // Schroeder/Freeverb-style mono reverb; returns wet signal (same length)
    public static float[] Reverb(float[] input, double room = 0.84, double damp = 0.3, int seedOffset = 0)
    {
        int[] combs = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
        int[] aps = { 556, 441, 341, 225 };
        var outb = new float[input.Length];
        foreach (var c0 in combs)
        {
            int c = c0 + seedOffset;
            var buf = new float[c]; int idx = 0; float store = 0;
            for (int i = 0; i < input.Length; i++)
            {
                float o = buf[idx];
                store = (float)(o * (1 - damp) + store * damp);
                buf[idx] = (float)(input[i] * 0.015 + store * room);
                idx = (idx + 1) % c;
                outb[i] += o;
            }
        }
        foreach (var a0 in aps)
        {
            int a = a0 + seedOffset / 2;
            var buf = new float[a]; int idx = 0;
            for (int i = 0; i < outb.Length; i++)
            {
                float bo = buf[idx];
                float x = outb[i];
                buf[idx] = x + bo * 0.5f;
                outb[i] = bo - x;
                idx = (idx + 1) % a;
            }
        }
        return outb;
    }

    public static void AddReverb(float[] b, double wet, double room = 0.84, double damp = 0.3, int seed = 0)
    {
        var r = Reverb(b, room, damp, seed);
        for (int i = 0; i < b.Length; i++) b[i] += (float)(r[i] * wet);
    }

    public static double MidiHz(double m) => 440 * Math.Pow(2, (m - 69) / 12.0);

    // reads 16-bit PCM mono/stereo (stereo is down-mixed); assumes 44.1 kHz
    public static float[] ReadWav(string path)
    {
        var b = File.ReadAllBytes(path);
        int ch = BitConverter.ToInt16(b, 22);
        int p = 12;
        while (p + 8 <= b.Length)
        {
            string id = System.Text.Encoding.ASCII.GetString(b, p, 4);
            int size = BitConverter.ToInt32(b, p + 4);
            if (id == "data")
            {
                int frames = size / (2 * ch);
                var o = new float[frames];
                for (int i = 0; i < frames; i++)
                {
                    float s = 0;
                    for (int c = 0; c < ch; c++) s += BitConverter.ToInt16(b, p + 8 + (i * ch + c) * 2) / 32768f;
                    o[i] = s / ch;
                }
                return o;
            }
            p += 8 + size + (size & 1);
        }
        throw new Exception("no data chunk: " + path);
    }

    public static float[] Trim(float[] b, float thresh = 0.01f, double padSec = 0.03)
    {
        int s = 0, e = b.Length - 1;
        while (s < b.Length && Math.Abs(b[s]) < thresh) s++;
        while (e > s && Math.Abs(b[e]) < thresh) e--;
        s = Math.Max(0, s - N(padSec)); e = Math.Min(b.Length - 1, e + N(padSec));
        var o = new float[e - s + 1]; Array.Copy(b, s, o, 0, o.Length); return o;
    }

    // variable-rate resample: rate(t) < 1 lowers pitch (and slows down)
    public static float[] Resample(float[] b, Func<double, double> rate)
    {
        var o = new List<float>(); double pos = 0;
        while (pos < b.Length - 1)
        {
            int i = (int)pos; double f = pos - i;
            o.Add((float)(b[i] * (1 - f) + b[i + 1] * f));
            pos += rate(o.Count / (double)SR);
        }
        return o.ToArray();
    }

    public static void WriteWav(string path, float[][] ch)
    {
        int n = ch[0].Length, c = ch.Length;
        using var fs = new FileStream(path, FileMode.Create);
        using var w = new BinaryWriter(fs);
        int dataBytes = n * c * 2;
        w.Write("RIFF"u8.ToArray()); w.Write(36 + dataBytes); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)c);
        w.Write(SR); w.Write(SR * c * 2); w.Write((short)(c * 2)); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(dataBytes);
        for (int i = 0; i < n; i++)
            for (int k = 0; k < c; k++)
            {
                double s = Math.Clamp(ch[k][i], -1f, 1f);
                w.Write((short)Math.Round(s * 32767));
            }
    }
}

// Simple source-filter vocal synthesizer: Rosenberg glottal pulse with jitter/shimmer,
// aspiration noise, vocal fry, and parallel formant filters.
static class Vocal
{
    public static readonly Dictionary<char, double[]> V = new()
    {
        ['a'] = new double[] { 730, 1090, 2440, 3400 },   // "ah"
        ['o'] = new double[] { 570, 840, 2410, 3300 },    // "aw"
        ['u'] = new double[] { 440, 1020, 2240, 3200 },   // "oo/uh" (lax)
        ['e'] = new double[] { 640, 1190, 2390, 3300 },   // "uh" (strut)
        ['h'] = new double[] { 500, 1500, 2500, 3500 },   // neutral breath
    };

    // keys: (time, vowel) ; formants linearly interpolated
    public static Func<double, double[]> Vowels(params (double t, char v)[] keys) => t =>
    {
        if (t <= keys[0].t) return V[keys[0].v];
        for (int i = 0; i < keys.Length - 1; i++)
            if (t <= keys[i + 1].t)
            {
                double k = (t - keys[i].t) / (keys[i + 1].t - keys[i].t);
                var a = V[keys[i].v]; var b = V[keys[i + 1].v];
                return new[] { a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k, a[2] + (b[2] - a[2]) * k, a[3] + (b[3] - a[3]) * k };
            }
        return V[keys[^1].v];
    };

    // piecewise-linear envelope from (time, value) keys
    public static Func<double, double> Line(params (double t, double v)[] k) => t =>
    {
        if (t <= k[0].t) return k[0].v;
        for (int i = 0; i < k.Length - 1; i++)
            if (t <= k[i + 1].t) return k[i].v + (k[i + 1].v - k[i].v) * (t - k[i].t) / (k[i + 1].t - k[i].t);
        return k[^1].v;
    };

    public static float[] Render(double len, Func<double, double> f0, Func<double, double[]> vowel,
        Func<double, double> amp, Func<double, double> breath, Func<double, double> fry, int seed, double strain = 1.5)
    {
        var r = new Random(seed);
        int n = Dsp.N(len);
        var src = new float[n]; var asp = new float[n];
        double ph = 0, per = 1, perAmp = 1, prevG = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Dsp.SR;
            double fr = Math.Clamp(fry(t), 0, 1);
            if (ph == 0 || ph >= 1)
            {
                ph = ph >= 1 ? ph - 1 : 0;
                double jit = 0.015 + 0.35 * fr;
                double fbase = f0(t) * (1 - fr) + (38 + 25 * r.NextDouble()) * fr;
                per = 1 / Math.Max(20, fbase * (1 + (r.NextDouble() - 0.5) * 2 * jit));
                perAmp = 1 + (r.NextDouble() - 0.5) * (0.12 + 0.6 * fr);
            }
            double x = ph;
            double g = x < 0.4 ? 0.5 * (1 - Math.Cos(Math.PI * x / 0.4)) : x < 0.56 ? Math.Cos(Math.PI * (x - 0.4) / 0.32) : 0;
            double dg = (g - prevG) * 40; prevG = g;
            double a = amp(t), br = Math.Clamp(breath(t), 0, 1);
            src[i] = (float)(dg * a * perAmp * (1 - br * 0.8));
            asp[i] = (float)((r.NextDouble() * 2 - 1) * a * br * (0.35 + 0.65 * g));
            ph += 1.0 / (per * Dsp.SR);
        }
        var exc = new float[n];
        for (int i = 0; i < n; i++) exc[i] = src[i] + asp[i] * 0.6f;
        var o = new float[n];
        double[] gains = { 1.0, 0.55, 0.3, 0.12 }, qs = { 7, 9, 13, 15 };
        for (int k = 0; k < 4; k++)
        {
            var band = (float[])exc.Clone(); int kk = k;
            Dsp.Biquad(band, "bp", t => vowel(t)[kk], qs[k]);
            Dsp.Mix(o, band, 0, gains[k]);
        }
        var chest = (float[])src.Clone(); Dsp.Biquad(chest, "lp", 400); Dsp.Mix(o, chest, 0, 0.25);
        Dsp.Normalize(o, 1.0); Dsp.SoftClip(o, strain);
        return o;
    }

    static float[] Thud(double sec)
    {
        var o = Dsp.Buf(sec);
        var b = Dsp.Osc(sec, t => 75 * Math.Exp(-t * 9) + 38); Dsp.Env(b, 0.003, 0.09); Dsp.Mix(o, b, 0, 1.0);
        var n = Dsp.Noise(sec); Dsp.Biquad(n, "lp", 450); Dsp.Env(n, 0.002, 0.05); Dsp.Mix(o, n, 0, 0.8);
        var gear = Dsp.Noise(0.25); Dsp.Biquad(gear, "bp", 2600, 1.5); Dsp.Env(gear, 0.005, 0.05); Dsp.Mix(o, gear, 0.03, 0.2);
        return o;
    }

    static float[] Finish(float[] voice, double len, double thudAt, double thudGain)
    {
        var o = Dsp.Buf(len);
        Dsp.Mix(o, voice, 0, 1.0);
        Dsp.Mix(o, Thud(0.5), thudAt, thudGain);
        Dsp.Biquad(o, "hp", 70);
        Dsp.AddReverb(o, 0.16, 0.72, 0.45);
        Dsp.FadeOut(o, 0.3); Dsp.Normalize(o, 0.9);
        return o;
    }

    // 1: sharp "AH!" -> falling groan -> vocal fry rattle, body falls
    public static float[] DeathHitCollapse()
    {
        var v = Render(1.7,
            Line((0, 175), (0.06, 235), (0.28, 190), (0.4, 128), (1.0, 92), (1.6, 70)),
            Vowels((0, 'a'), (0.3, 'a'), (0.45, 'e'), (0.9, 'u'), (1.6, 'u')),
            Line((0, 0), (0.025, 1.0), (0.3, 0.85), (0.38, 0.45), (0.9, 0.35), (1.6, 0)),
            Line((0, 0.25), (0.3, 0.2), (0.45, 0.4), (1.2, 0.6), (1.6, 0.8)),
            Line((0, 0), (0.8, 0.05), (1.05, 0.7), (1.6, 1.0)), 101, 1.8);
        return Finish(v, 2.3, 0.95, 0.7);
    }

    // 2: gasp -> strangled "ghk-uhh" bursts -> wheezing exhale
    public static float[] DeathChoke()
    {
        var o = Dsp.Buf(2.0);
        var gasp = Dsp.Noise(0.3); Dsp.Biquad(gasp, "bp", t => 1300 + 6000 * t, 2.0);
        for (int i = 0; i < gasp.Length; i++) { double t = i / (double)Dsp.SR; gasp[i] *= (float)(Math.Sin(Math.PI * Math.Min(1, t / 0.22)) * (t < 0.22 ? 1 : 0)); }
        Dsp.Mix(o, gasp, 0, 0.35);
        // three strangled bursts
        double[] at = { 0.24, 0.47, 0.66 }; double[] len = { 0.16, 0.13, 0.42 };
        for (int k = 0; k < 3; k++)
        {
            double L = len[k]; double fs = 150 - k * 18;
            var b = Render(L, Line((0, fs), (L, fs * 0.8)), Vowels((0, 'e'), (L, k == 2 ? 'u' : 'e')),
                Line((0, 0), (0.012, 1), (L * 0.6, 0.7), (L, 0)), _ => 0.45, Line((0, 0.5), (L, k == 2 ? 0.9 : 0.6)), 200 + k, 3.2);
            Dsp.Mix(o, b, at[k], 0.9 - k * 0.15);
        }
        // wheezing exhale: breath only, "oo"-shaped
        var wz = Render(0.9, _ => 90, Vowels((0, 'u'), (0.9, 'h')), Line((0, 0.5), (0.2, 0.4), (0.9, 0)), _ => 1.0, _ => 0.3, 210, 1.2);
        Dsp.Mix(o, wz, 1.05, 0.55);
        return Finish(o, 2.4, 0.72, 0.75);
    }

    // 3: long "AAAH" scream that wavers, drops and breaks into a croak
    public static float[] DeathScream()
    {
        double vib(double t) => 1 + (0.012 + 0.03 * Math.Min(1, t / 1.6)) * Math.Sin(2 * Math.PI * (5.5 - t) * t);
        var v = Render(2.0,
            t => Line((0, 230), (0.12, 300), (0.5, 285), (1.3, 190), (1.8, 120), (2.0, 100))(t) * vib(t),
            Vowels((0, 'a'), (0.8, 'a'), (1.4, 'o'), (2.0, 'u')),
            Line((0, 0), (0.04, 1.0), (0.6, 0.9), (1.4, 0.5), (2.0, 0)),
            Line((0, 0.15), (1.0, 0.25), (2.0, 0.6)),
            Line((0, 0), (1.4, 0), (1.75, 0.8), (2.0, 1.0)), 303, 2.2);
        return Finish(v, 2.7, 1.35, 0.65);
    }
}

static class Voice
{
    // TTS -> deeper, strained, shouted guard line in a small concrete room
    public static float[] Shout(float[] raw, double pitch, double drive)
    {
        var v = Dsp.Resample(Dsp.Trim(raw), _ => pitch);
        Dsp.Biquad(v, "hp", 140);
        var pres = (float[])v.Clone(); Dsp.Biquad(pres, "bp", 2800, 0.9);
        var body = (float[])v.Clone(); Dsp.Biquad(body, "bp", 300, 0.8);
        Dsp.Normalize(v, 1.0);
        for (int i = 0; i < v.Length; i++) v[i] = v[i] + pres[i] * 1.2f + body[i] * 0.5f;
        Dsp.Normalize(v, 1.0);
        Dsp.SoftClip(v, drive);
        Dsp.Biquad(v, "lp", 7000);
        var o = new float[v.Length + Dsp.N(0.5)]; Dsp.Mix(o, v);
        Dsp.AddReverb(o, 0.18, 0.7, 0.45);
        Dsp.FadeOut(o, 0.25); Dsp.Normalize(o, 0.9);
        return o;
    }

    // formant-synthesized scream ("aah" -> "uh") layered with the processed TTS cry
    public static float[] DeathCry(float[] raw, int variant = 1)
    {
        // variant shapes: (length, base pitch scale, decay speed)
        var shapes = new (double len, double scale, double decay)[] { (1.6, 1.0, 0.9), (1.0, 0.8, 1.8), (1.9, 1.15, 0.6), (1.3, 0.9, 1.3) };
        var (len, scale, decay) = shapes[(variant - 1) % shapes.Length];
        var r = new Random(31 + variant * 7);
        Func<double, double> f0 = t => scale * (t < 0.12 ? 240 + 380 * t : (285 * Math.Exp(-(t - 0.12) * decay) + 20 * Math.Sin(t * 33)) * (1 + 0.03 * Math.Sin(t * 190)));
        var src = Dsp.Buf(len); double ph = 0;
        for (int i = 0; i < src.Length; i++)
        {
            double t = i / (double)Dsp.SR;
            double jit = 1 + (r.NextDouble() - 0.5) * 0.04;
            ph += f0(t) * jit / Dsp.SR; ph -= Math.Floor(ph);
            src[i] = (float)(Math.Pow(1 - ph, 3) * 2 - 0.5 + (r.NextDouble() - 0.5) * 0.35); // glottal-ish pulse + breath
        }
        var scream = Dsp.Buf(len);
        // formants glide from "a" (800/1150/2900) toward "u" (450/800/2830)
        var F = new (double a, double u, double g, double q)[] { (800, 450, 1.0, 6), (1150, 800, 0.6, 8), (2900, 2830, 0.35, 10) };
        foreach (var (a, u, g, q) in F)
        {
            var band = (float[])src.Clone();
            Dsp.Biquad(band, "bp", t => a + (u - a) * Math.Min(1, t / len), q);
            Dsp.Mix(scream, band, 0, g);
        }
        for (int i = 0; i < scream.Length; i++)
        {
            double t = i / (double)Dsp.SR;
            scream[i] *= (float)(Math.Min(1, t / 0.04) * (t < 0.5 ? 1 : Math.Exp(-(t - 0.5) / 0.35)));
        }
        Dsp.Normalize(scream, 1.0); Dsp.SoftClip(scream, 2.2);

        var tts = Dsp.Resample(Dsp.Trim(raw), t => 0.82 - 0.12 * Math.Min(1, t / 1.2));
        Dsp.Biquad(tts, "hp", 120); Dsp.Normalize(tts, 1.0); Dsp.SoftClip(tts, 3.0);

        var o = Dsp.Buf(len + 0.6);
        Dsp.Mix(o, scream, 0, 0.8); Dsp.Mix(o, tts, 0.02, 0.45);
        var thud = Dsp.Osc(0.3, t => 90 * Math.Exp(-t * 10) + 40); Dsp.Env(thud, 0.002, 0.07); Dsp.Mix(o, thud, 0, 0.4);
        Dsp.Biquad(o, "lp", 7500);
        Dsp.AddReverb(o, 0.22, 0.75, 0.4);
        Dsp.FadeOut(o, 0.4); Dsp.Normalize(o, 0.9);
        return o;
    }
}

static class Snd
{
    static float[] MetalClick(double sec, double f1, double f2, double tau)
    {
        var c = Dsp.Noise(sec); Dsp.Biquad(c, "hp", 3000); Dsp.Env(c, 0.0002, 0.0025);
        var r1 = Dsp.Osc(sec, _ => f1); var r2 = Dsp.Osc(sec, _ => f2); Dsp.Mix(r1, r2, 0, 0.6); Dsp.Env(r1, 0.0003, tau);
        Dsp.Mix(c, r1, 0, 0.35);
        return c;
    }

    public static float[] DryFire()
    {
        var o = B(0.25);
        Dsp.Mix(o, MetalClick(0.15, 2900, 4300, 0.012), 0, 1.0);
        var body = Dsp.Osc(0.08, t => 600 * Math.Exp(-t * 40) + 250); Dsp.Env(body, 0.0005, 0.008); Dsp.Mix(o, body, 0, 0.3);
        Dsp.Mix(o, MetalClick(0.08, 3600, 5200, 0.006), 0.045, 0.35);
        Dsp.AddReverb(o, 0.06, 0.5, 0.5);
        Dsp.FadeOut(o, 0.05); Dsp.Normalize(o, 0.7);
        return o;
    }

    public static float[] Reload()
    {
        var o = B(1.5);
        // magazine release + slide out
        Dsp.Mix(o, MetalClick(0.1, 2400, 3700, 0.01), 0.04, 0.8);
        var slideOut = Dsp.Noise(0.22); Dsp.Biquad(slideOut, "bp", t => 2200 - 4000 * t, 1.2);
        for (int i = 0; i < slideOut.Length; i++) { double t = i / (double)Dsp.SR; slideOut[i] *= (float)(Math.Sin(Math.PI * t / 0.22)); }
        Dsp.Mix(o, slideOut, 0.1, 0.35);
        // magazine in: scrape then clunk
        var scrape = Dsp.Noise(0.15); Dsp.Biquad(scrape, "bp", t => 1200 + 6000 * t, 1.5);
        for (int i = 0; i < scrape.Length; i++) { double t = i / (double)Dsp.SR; scrape[i] *= (float)(t / 0.15); }
        Dsp.Mix(o, scrape, 0.62, 0.35);
        var clunk = Dsp.Osc(0.2, t => 160 * Math.Exp(-t * 25) + 80); Dsp.Env(clunk, 0.001, 0.035);
        Dsp.Mix(o, clunk, 0.77, 0.9); Dsp.Mix(o, MetalClick(0.12, 1900, 3100, 0.02), 0.77, 0.9);
        // slide pull back + release
        var pull = Dsp.Noise(0.09); Dsp.Biquad(pull, "bp", t => 1500 + 20000 * t, 1.3); Dsp.Env(pull, 0.01, 0.04);
        Dsp.Mix(o, pull, 1.08, 0.5); Dsp.Mix(o, MetalClick(0.08, 3300, 4800, 0.008), 1.16, 0.6);
        Dsp.Mix(o, MetalClick(0.2, 2600, 4100, 0.03), 1.28, 1.0);
        var snap = Dsp.Osc(0.15, t => 220 * Math.Exp(-t * 30) + 90); Dsp.Env(snap, 0.001, 0.02); Dsp.Mix(o, snap, 1.28, 0.6);
        Dsp.AddReverb(o, 0.08, 0.55, 0.5);
        Dsp.FadeOut(o, 0.08); Dsp.Normalize(o, 0.8);
        return o;
    }

    static float[] B(double s) => Dsp.Buf(s);

    // ---------------- Weapons ----------------
    public static float[] SilencedShot()
    {
        var o = B(0.45);
        // suppressed "pfft" - band-passed air burst
        var air = Dsp.Noise(0.2); Dsp.Biquad(air, "bp", t => 2600 - 6000 * t, 0.9); Dsp.Env(air, 0.0008, 0.022);
        Dsp.Mix(o, air, 0, 1.6);
        var air2 = Dsp.Noise(0.25); Dsp.Biquad(air2, "lp", 1200); Dsp.Env(air2, 0.001, 0.045);
        Dsp.Mix(o, air2, 0, 0.7);
        // low thump
        var th = Dsp.Osc(0.15, t => 140 * Math.Exp(-t * 25) + 50); Dsp.Env(th, 0.001, 0.025);
        Dsp.Mix(o, th, 0, 0.6);
        // slide action clicks (metallic)
        foreach (var (at, g) in new[] { (0.035, 0.35), (0.085, 0.28) })
        {
            var clk = Dsp.Noise(0.05); Dsp.Biquad(clk, "hp", 3500); Dsp.Env(clk, 0.0003, 0.003);
            var ring = Dsp.Osc(0.08, _ => 3300); var ring2 = Dsp.Osc(0.08, _ => 5150);
            Dsp.Mix(ring, ring2, 0, 0.7); Dsp.Env(ring, 0.0005, 0.012);
            Dsp.Mix(o, clk, at, g); Dsp.Mix(o, ring, at, g * 0.35);
        }
        Dsp.AddReverb(o, 0.12, 0.6, 0.5);
        Dsp.FadeOut(o, 0.05); Dsp.Normalize(o, 0.85);
        return o;
    }

    public static float[] RifleShot()
    {
        var o = B(1.3);
        var crack = Dsp.Noise(0.06); Dsp.Biquad(crack, "hp", 1500); Dsp.Env(crack, 0.0002, 0.006);
        Dsp.Mix(o, crack, 0, 1.4);
        var body = Dsp.Noise(0.3); Dsp.Biquad(body, "lp", t => 4000 * Math.Exp(-t * 12) + 500); Dsp.Env(body, 0.0005, 0.05);
        Dsp.Mix(o, body, 0, 1.2);
        var boom = Dsp.Osc(0.5, t => 95 * Math.Exp(-t * 8) + 38); Dsp.Env(boom, 0.001, 0.11);
        Dsp.Mix(o, boom, 0, 1.0);
        var tail = Dsp.Noise(1.2); Dsp.Biquad(tail, "lp", t => 900 * Math.Exp(-t * 2.5) + 150); Dsp.Env(tail, 0.02, 0.32);
        Dsp.Mix(o, tail, 0.015, 0.35);
        Dsp.SoftClip(o, 2.2);
        Dsp.AddReverb(o, 0.25, 0.82, 0.35);
        Dsp.FadeOut(o, 0.25); Dsp.Normalize(o, 0.95);
        return o;
    }

    public static float[] PlayerHurt()
    {
        var o = B(0.4);
        var thud = Dsp.Noise(0.2); Dsp.Biquad(thud, "lp", 1100); Dsp.Env(thud, 0.001, 0.035);
        Dsp.Mix(o, thud, 0, 1.2);
        var low = Dsp.Osc(0.3, t => 110 * Math.Exp(-t * 10) + 45); Dsp.Env(low, 0.001, 0.06);
        Dsp.Mix(o, low, 0, 1.0);
        var zip = Dsp.Noise(0.1); Dsp.Biquad(zip, "bp", t => 3000 - 15000 * t, 2); Dsp.Env(zip, 0.001, 0.015);
        Dsp.Mix(o, zip, 0, 0.5);
        Dsp.SoftClip(o, 1.5); Dsp.FadeOut(o, 0.08); Dsp.Normalize(o, 0.85);
        return o;
    }

    public static float[] PlayerDeath()
    {
        var o = B(3.6);
        // impact
        var imp = Dsp.Noise(0.4); Dsp.Biquad(imp, "lp", 700); Dsp.Env(imp, 0.001, 0.08);
        Dsp.Mix(o, imp, 0, 1.2);
        var boom = Dsp.Osc(1.2, t => 70 * Math.Exp(-t * 3) + 30); Dsp.Env(boom, 0.002, 0.35);
        Dsp.Mix(o, boom, 0, 1.0);
        // tinnitus ring swelling then fading
        var ring = Dsp.Osc(3.5, t => 3600 + 8 * Math.Sin(t * 5));
        for (int i = 0; i < ring.Length; i++) { double t = i / (double)Dsp.SR; ring[i] *= (float)(Math.Min(1, t / 0.3) * Math.Exp(-t / 1.1)); }
        Dsp.Mix(o, ring, 0.05, 0.12);
        // slowing heartbeat (lub-dub) with muffled low-pass
        double[] beats = { 0.7, 1.55, 2.6 };
        for (int k = 0; k < beats.Length; k++)
        {
            double g = 0.8 - k * 0.22;
            foreach (var (off, gg) in new[] { (0.0, 1.0), (0.16, 0.7) })
            {
                var hb = Dsp.Osc(0.25, t => 62 * Math.Exp(-t * 6) + 35); Dsp.Env(hb, 0.004, 0.05);
                Dsp.Mix(o, hb, beats[k] + off, g * gg);
            }
        }
        // descending dark tone
        var dn = Dsp.Osc(3.0, t => 220 * Math.Pow(0.5, t / 1.5), "saw"); Dsp.Biquad(dn, "lp", 600); Dsp.Env(dn, 0.3, 1.0);
        Dsp.Mix(o, dn, 0.1, 0.25);
        Dsp.AddReverb(o, 0.35, 0.88, 0.4);
        Dsp.FadeOut(o, 0.6); Dsp.Normalize(o, 0.9);
        return o;
    }

    public static float[] EnemyAlert()
    {
        var o = B(1.0);
        // tense rising stab
        foreach (var det in new[] { 0.0, 0.08, -0.08 })
        {
            var s = Dsp.Osc(0.6, t => Dsp.MidiHz(62 + det + Math.Min(t, 0.08) / 0.08 * 12), "saw");
            Dsp.Biquad(s, "lp", t => 3500 * Math.Exp(-t * 4) + 600); Dsp.Env(s, 0.005, 0.18);
            Dsp.Mix(o, s, 0, 0.35);
        }
        var hi = Dsp.Osc(0.4, _ => Dsp.MidiHz(86), "sqr"); Dsp.Biquad(hi, "lp", 4000); Dsp.Env(hi, 0.002, 0.08);
        Dsp.Mix(o, hi, 0, 0.18); Dsp.Mix(o, hi, 0.12, 0.14);
        var hit = Dsp.Osc(0.4, t => 80 * Math.Exp(-t * 6) + 40); Dsp.Env(hit, 0.001, 0.1);
        Dsp.Mix(o, hit, 0, 0.7);
        Dsp.AddReverb(o, 0.3, 0.8, 0.3);
        Dsp.FadeOut(o, 0.2); Dsp.Normalize(o, 0.85);
        return o;
    }

    // Boot on hard floor: heel thud + toe scuff + grit, each variant slightly different
    public static float[] Footstep(int variant)
    {
        var r = new Random(500 + variant * 17);
        Dsp.Rng = new Random(900 + variant);
        double v = r.NextDouble();
        var o = B(0.35);
        // heel
        var heel = Dsp.Noise(0.12); Dsp.Biquad(heel, "lp", 550 + v * 300); Dsp.Env(heel, 0.0015, 0.022);
        Dsp.Mix(o, heel, 0, 1.0);
        double f0 = 85 + v * 30;
        var thud = Dsp.Osc(0.15, t => f0 * Math.Exp(-t * 18) + 45); Dsp.Env(thud, 0.002, 0.03);
        Dsp.Mix(o, thud, 0, 0.8);
        var click = Dsp.Noise(0.03); Dsp.Biquad(click, "bp", 1800 + v * 900, 1.2); Dsp.Env(click, 0.0005, 0.005);
        Dsp.Mix(o, click, 0.001, 0.35);
        // toe roll / scuff
        double toeAt = 0.035 + r.NextDouble() * 0.03;
        var toe = Dsp.Noise(0.1); Dsp.Biquad(toe, "bp", 2200 + r.NextDouble() * 1500, 0.9); Dsp.Env(toe, 0.004, 0.018);
        Dsp.Mix(o, toe, toeAt, 0.3 + r.NextDouble() * 0.15);
        var toeThud = Dsp.Noise(0.06); Dsp.Biquad(toeThud, "lp", 700); Dsp.Env(toeThud, 0.001, 0.012);
        Dsp.Mix(o, toeThud, toeAt, 0.45);
        // grit
        for (int k = 0; k < 4; k++)
        {
            var g = Dsp.Noise(0.01); Dsp.Biquad(g, "hp", 4000); Dsp.Env(g, 0.0002, 0.0015);
            Dsp.Mix(o, g, 0.005 + r.NextDouble() * 0.08, 0.1 + r.NextDouble() * 0.1);
        }
        Dsp.AddReverb(o, 0.08, 0.6, 0.45);
        Dsp.FadeOut(o, 0.1); Dsp.Normalize(o, 0.8);
        return o;
    }

    // ---------------- UI ----------------
    public static float[] UiHover()
    {
        var o = Dsp.Osc(0.09, t => 2000 + 400 * t / 0.09); Dsp.Env(o, 0.002, 0.018);
        var h = Dsp.Osc(0.09, _ => 4000); Dsp.Env(h, 0.001, 0.006); Dsp.Mix(o, h, 0, 0.2);
        Dsp.FadeOut(o, 0.02); Dsp.Normalize(o, 0.45);
        return o;
    }

    public static float[] UiClick()
    {
        var o = B(0.22);
        var a = Dsp.Osc(0.1, _ => 1250, "tri"); Dsp.Env(a, 0.001, 0.025); Dsp.Mix(o, a, 0, 0.8);
        var b = Dsp.Osc(0.15, _ => 1870, "tri"); Dsp.Env(b, 0.001, 0.04); Dsp.Mix(o, b, 0.045, 0.7);
        var tick = Dsp.Noise(0.02); Dsp.Biquad(tick, "hp", 5000); Dsp.Env(tick, 0.0002, 0.002); Dsp.Mix(o, tick, 0, 0.6);
        Dsp.AddReverb(o, 0.08, 0.5, 0.5);
        Dsp.FadeOut(o, 0.04); Dsp.Normalize(o, 0.6);
        return o;
    }

    public static float[] UiBack()
    {
        var o = B(0.22);
        var a = Dsp.Osc(0.1, _ => 1250, "tri"); Dsp.Env(a, 0.001, 0.025); Dsp.Mix(o, a, 0, 0.8);
        var b = Dsp.Osc(0.15, _ => 830, "tri"); Dsp.Env(b, 0.001, 0.04); Dsp.Mix(o, b, 0.045, 0.8);
        Dsp.AddReverb(o, 0.08, 0.5, 0.5);
        Dsp.FadeOut(o, 0.04); Dsp.Normalize(o, 0.6);
        return o;
    }

    // ---------------- Interaction ----------------
    public static float[] Interact()
    {
        var o = B(0.35);
        var c1 = Dsp.Noise(0.03); Dsp.Biquad(c1, "bp", 2500, 1.5); Dsp.Env(c1, 0.0003, 0.004); Dsp.Mix(o, c1, 0, 0.8);
        var thunk = Dsp.Osc(0.2, t => 480 * Math.Exp(-t * 20) + 180); Dsp.Env(thunk, 0.001, 0.03); Dsp.Mix(o, thunk, 0.05, 0.9);
        var c2 = Dsp.Noise(0.04); Dsp.Biquad(c2, "bp", 1500, 1.2); Dsp.Env(c2, 0.0005, 0.008); Dsp.Mix(o, c2, 0.05, 0.8);
        var beep = Dsp.Osc(0.12, _ => 1760); Dsp.Env(beep, 0.003, 0.03); Dsp.Mix(o, beep, 0.09, 0.25);
        Dsp.AddReverb(o, 0.12, 0.6, 0.4);
        Dsp.FadeOut(o, 0.05); Dsp.Normalize(o, 0.75);
        return o;
    }

    public static float[] Pickup()
    {
        var o = B(0.7);
        int[] notes = { 76, 79, 83, 88 };
        for (int k = 0; k < notes.Length; k++)
        {
            var n = Dsp.Osc(0.4, _ => Dsp.MidiHz(notes[k]), "tri");
            var s = Dsp.Osc(0.4, _ => Dsp.MidiHz(notes[k] + 12)); Dsp.Mix(n, s, 0, 0.3);
            Dsp.Env(n, 0.002, 0.08 + k * 0.03);
            Dsp.Mix(o, n, k * 0.055, 0.5);
        }
        Dsp.AddReverb(o, 0.3, 0.75, 0.3);
        Dsp.FadeOut(o, 0.15); Dsp.Normalize(o, 0.7);
        return o;
    }

    public static float[] DoorOpen()
    {
        var o = B(1.6);
        // unlock clunk
        var cl = Dsp.Osc(0.2, t => 150 * Math.Exp(-t * 15) + 70); Dsp.Env(cl, 0.001, 0.04); Dsp.Mix(o, cl, 0, 1.0);
        var ck = Dsp.Noise(0.05); Dsp.Biquad(ck, "bp", 1800, 1.5); Dsp.Env(ck, 0.0003, 0.006); Dsp.Mix(o, ck, 0, 0.8);
        // pneumatic hiss
        var hiss = Dsp.Noise(1.2); Dsp.Biquad(hiss, "bp", t => 2500 + 2500 * t, 0.8);
        for (int i = 0; i < hiss.Length; i++) { double t = i / (double)Dsp.SR; hiss[i] *= (float)(Math.Min(1, t / 0.05) * Math.Exp(-t / 0.5)); }
        Dsp.Mix(o, hiss, 0.08, 0.5);
        // motor hum
        var m = Dsp.Osc(1.1, t => 85 + 30 * t, "saw"); Dsp.Biquad(m, "lp", 500);
        for (int i = 0; i < m.Length; i++) { double t = i / (double)Dsp.SR; m[i] *= (float)(Math.Min(1, t / 0.1) * Math.Min(1, (1.1 - t) / 0.15)); }
        Dsp.Mix(o, m, 0.1, 0.35);
        // end stop
        var es = Dsp.Osc(0.2, t => 120 * Math.Exp(-t * 12) + 60); Dsp.Env(es, 0.001, 0.05); Dsp.Mix(o, es, 1.2, 0.7);
        Dsp.AddReverb(o, 0.2, 0.7, 0.4);
        Dsp.FadeOut(o, 0.1); Dsp.Normalize(o, 0.8);
        return o;
    }

    // ---------------- Hacking ----------------
    public static float[] HackStart()
    {
        var o = B(0.8);
        var sw = Dsp.Osc(0.5, t => 180 * Math.Pow(12, t / 0.5), "sqr"); Dsp.Biquad(sw, "lp", 5000);
        for (int i = 0; i < sw.Length; i++) { double t = i / (double)Dsp.SR; sw[i] *= (float)(Math.Min(1, t / 0.02) * (1 - t / 0.5)); }
        Dsp.Bitcrush(sw, 6, 3);
        Dsp.Mix(o, sw, 0, 0.5);
        var bl = Dsp.Osc(0.25, _ => 2093, "sqr"); Dsp.Biquad(bl, "lp", 6000); Dsp.Env(bl, 0.002, 0.05);
        Dsp.Mix(o, bl, 0.48, 0.35);
        Dsp.AddReverb(o, 0.15, 0.6, 0.4);
        Dsp.FadeOut(o, 0.1); Dsp.Normalize(o, 0.7);
        return o;
    }

    public static float[] HackLoop()
    {
        double len = 4.0;
        var o = B(len);
        var r = new Random(7);
        // hum (integer cycles in 4s -> seamless)
        var hum = Dsp.Osc(len, _ => 60, "saw"); Dsp.Biquad(hum, "lp", 300); Dsp.Mix(o, hum, 0, 0.12);
        var hum2 = Dsp.Osc(len, _ => 120); Dsp.Mix(o, hum2, 0, 0.05);
        // data chatter blips
        for (double t = 0.02; t < len - 0.08; t += 0.045 + r.NextDouble() * 0.06)
        {
            double f = 700 + Math.Round(r.NextDouble() * 10) * 230;
            double d = 0.015 + r.NextDouble() * 0.03;
            var bl = Dsp.Osc(d, _ => f, "sqr"); Dsp.Biquad(bl, "lp", 5000); Dsp.Env(bl, 0.001, d / 2);
            Dsp.Mix(o, bl, t, 0.12 + r.NextDouble() * 0.12);
        }
        // remove the filter transient at the start of the hum
        Dsp.Normalize(o, 0.55);
        return o;
    }

    public static float[] HackNode()
    {
        var o = B(0.15);
        var a = Dsp.Osc(0.06, _ => 1568, "sqr"); Dsp.Biquad(a, "lp", 6000); Dsp.Env(a, 0.001, 0.015); Dsp.Mix(o, a, 0, 0.5);
        var b = Dsp.Osc(0.08, _ => 2349, "sqr"); Dsp.Biquad(b, "lp", 6000); Dsp.Env(b, 0.001, 0.02); Dsp.Mix(o, b, 0.035, 0.45);
        Dsp.FadeOut(o, 0.02); Dsp.Normalize(o, 0.55);
        return o;
    }

    public static float[] HackSuccess()
    {
        var o = B(1.2);
        int[] notes = { 72, 76, 79, 84 };
        for (int k = 0; k < notes.Length; k++)
        {
            var n = Dsp.Osc(0.6, _ => Dsp.MidiHz(notes[k]), "sqr"); Dsp.Biquad(n, "lp", 4500);
            Dsp.Env(n, 0.002, k == 3 ? 0.25 : 0.06);
            Dsp.Mix(o, n, k * 0.075, 0.35);
        }
        var sh = Dsp.Noise(0.6); Dsp.Biquad(sh, "hp", 7000); Dsp.Env(sh, 0.05, 0.15); Dsp.Mix(o, sh, 0.22, 0.08);
        Dsp.AddReverb(o, 0.25, 0.75, 0.3);
        Dsp.FadeOut(o, 0.2); Dsp.Normalize(o, 0.75);
        return o;
    }

    public static float[] HackFail()
    {
        var o = B(0.9);
        for (int k = 0; k < 2; k++)
        {
            var a = Dsp.Osc(0.28, _ => 110, "saw"); var b = Dsp.Osc(0.28, _ => 117, "sqr");
            Dsp.Mix(a, b, 0, 0.8); Dsp.Biquad(a, "lp", 2200);
            for (int i = 0; i < a.Length; i++) { double t = i / (double)Dsp.SR; a[i] *= (float)(Math.Min(1, t / 0.005) * Math.Min(1, (0.28 - t) / 0.02)); }
            Dsp.Mix(o, a, k * 0.33, 0.5);
        }
        Dsp.SoftClip(o, 2.0);
        Dsp.Bitcrush(o, 12, 2);
        Dsp.FadeOut(o, 0.1); Dsp.Normalize(o, 0.7);
        return o;
    }

    // ---------------- Destructible box ----------------
    static float[] WoodModes(double sec, double tau, double baseF)
    {
        var o = B(sec);
        double[] ratios = { 1, 1.86, 3.1, 4.4 };
        foreach (var r in ratios)
        {
            var m = Dsp.Osc(sec, _ => baseF * r * (1 + Dsp.Rand() * 0.0)); Dsp.Env(m, 0.0005, tau / r);
            Dsp.Mix(o, m, 0, 0.5 / r);
        }
        return o;
    }

    public static float[] BoxHit()
    {
        var o = B(0.35);
        var n = Dsp.Noise(0.1); Dsp.Biquad(n, "bp", 700, 1.0); Dsp.Env(n, 0.0005, 0.012); Dsp.Mix(o, n, 0, 1.2);
        Dsp.Mix(o, WoodModes(0.3, 0.05, 210), 0, 1.0);
        var th = Dsp.Osc(0.15, t => 110 * Math.Exp(-t * 15) + 60); Dsp.Env(th, 0.001, 0.03); Dsp.Mix(o, th, 0, 0.6);
        Dsp.AddReverb(o, 0.1, 0.6, 0.4);
        Dsp.FadeOut(o, 0.05); Dsp.Normalize(o, 0.8);
        return o;
    }

    public static float[] BoxDestroy()
    {
        var o = B(1.6);
        var r = new Random(99);
        // main crash
        var imp = Dsp.Noise(0.4); Dsp.Biquad(imp, "lp", t => 5000 * Math.Exp(-t * 10) + 400); Dsp.Env(imp, 0.0005, 0.07);
        Dsp.Mix(o, imp, 0, 1.3);
        var th = Dsp.Osc(0.4, t => 95 * Math.Exp(-t * 8) + 40); Dsp.Env(th, 0.001, 0.09); Dsp.Mix(o, th, 0, 1.0);
        Dsp.Mix(o, WoodModes(0.5, 0.08, 180), 0, 1.0);
        Dsp.Mix(o, WoodModes(0.5, 0.06, 260), 0.02, 0.7);
        // splinter crackle
        var spl = Dsp.Noise(0.25); Dsp.Biquad(spl, "bp", 3000, 0.8);
        for (int i = 0; i < spl.Length; i++) if (r.NextDouble() > 0.04) spl[i] *= 0.15f;
        Dsp.Env(spl, 0.001, 0.06); Dsp.Mix(o, spl, 0.005, 0.8);
        // falling debris
        for (int k = 0; k < 28; k++)
        {
            double t = 0.08 + Math.Pow(r.NextDouble(), 1.6) * 1.1;
            double f = 300 + r.NextDouble() * 1500;
            var d = WoodModes(0.15, 0.015 + r.NextDouble() * 0.02, f);
            var c = Dsp.Noise(0.03); Dsp.Biquad(c, "bp", f * 2, 1.2); Dsp.Env(c, 0.0003, 0.004);
            Dsp.Mix(d, c, 0, 0.8);
            double g = (0.25 + r.NextDouble() * 0.35) * Math.Exp(-(t - 0.08) * 1.5);
            Dsp.Mix(o, d, t, g);
        }
        Dsp.SoftClip(o, 1.4);
        Dsp.AddReverb(o, 0.18, 0.7, 0.35);
        Dsp.FadeOut(o, 0.2); Dsp.Normalize(o, 0.9);
        return o;
    }

    // sharp wood snap: broadband click + bright ringing fibre modes + body knock
    static float[] WoodSnap(Random r, double gain, double bright)
    {
        var s = B(0.4);
        var c = Dsp.Noise(0.05); Dsp.Biquad(c, "hp", 1200); Dsp.Env(c, 0.0001, 0.0035); Dsp.Mix(s, c, 0, 1.6 * bright);
        var c2 = Dsp.Noise(0.08); Dsp.Biquad(c2, "bp", 2600 + r.NextDouble() * 1500, 1.4); Dsp.Env(c2, 0.0002, 0.012); Dsp.Mix(s, c2, 0, 1.0);
        Dsp.Mix(s, WoodModes(0.35, 0.03, 520 + r.NextDouble() * 200), 0, 0.9);
        Dsp.Mix(s, WoodModes(0.35, 0.02, 1150 + r.NextDouble() * 400), 0, 0.6 * bright);
        var k = Dsp.Osc(0.2, t => 140 * Math.Exp(-t * 20) + 70); Dsp.Env(k, 0.0005, 0.04); Dsp.Mix(s, k, 0, 0.8);
        for (int i = 0; i < s.Length; i++) s[i] *= (float)gain;
        return s;
    }

    public static float[] WoodBreak()
    {
        var o = B(2.0);
        var r = new Random(4242);
        // fibre stress: sparse tiny ticks accelerating into the break
        for (int k = 0; k < 14; k++)
        {
            double t = 0.12 * (1 - Math.Pow(1 - k / 14.0, 1.8));
            var tk = Dsp.Noise(0.01); Dsp.Biquad(tk, "bp", 2500 + r.NextDouble() * 2500, 2.0); Dsp.Env(tk, 0.0001, 0.0015);
            Dsp.Mix(o, tk, t, 0.15 + 0.35 * k / 14.0);
        }
        var groan = Dsp.Osc(0.14, t => 180 + 60 * t / 0.14, "saw"); Dsp.Biquad(groan, "bp", 700, 3.0);
        for (int i = 0; i < groan.Length; i++) { double t = i / (double)Dsp.SR; groan[i] *= (float)(t / 0.14); }
        Dsp.Mix(o, groan, 0.0, 0.12);
        // main crack
        double t0 = 0.13;
        Dsp.Mix(o, WoodSnap(r, 1.3, 1.2), t0, 1.0);
        var body = Dsp.Noise(0.5); Dsp.Biquad(body, "lp", t => 3500 * Math.Exp(-t * 12) + 300); Dsp.Env(body, 0.0005, 0.06); Dsp.Mix(o, body, t0, 0.7);
        var thump = Dsp.Osc(0.4, t => 90 * Math.Exp(-t * 9) + 45); Dsp.Env(thump, 0.001, 0.08); Dsp.Mix(o, thump, t0, 0.8);
        // splintering: dense fibrous micro-cracks right after the snap
        for (int k = 0; k < 70; k++)
        {
            double t = t0 + 0.005 + Math.Pow(r.NextDouble(), 2.2) * 0.42;
            var sp = Dsp.Noise(0.02); Dsp.Biquad(sp, "bp", 1800 + r.NextDouble() * 5000, 1.6); Dsp.Env(sp, 0.0001, 0.002 + r.NextDouble() * 0.004);
            Dsp.Mix(o, sp, t, (0.2 + r.NextDouble() * 0.5) * Math.Exp(-(t - t0) * 5));
        }
        // second, smaller snap
        Dsp.Mix(o, WoodSnap(r, 0.7, 1.0), t0 + 0.21, 1.0);
        // wooden chunks hitting the floor
        for (int k = 0; k < 22; k++)
        {
            double t = t0 + 0.25 + Math.Pow(r.NextDouble(), 1.5) * 1.1;
            double f = 250 + r.NextDouble() * 1100;
            var d = WoodModes(0.15, 0.012 + r.NextDouble() * 0.02, f);
            var c = Dsp.Noise(0.03); Dsp.Biquad(c, "bp", f * 2.2, 1.2); Dsp.Env(c, 0.0003, 0.004); Dsp.Mix(d, c, 0, 0.7);
            Dsp.Mix(o, d, t, (0.2 + r.NextDouble() * 0.3) * Math.Exp(-(t - t0 - 0.25) * 1.8));
        }
        // dusty settle hiss
        var dust = Dsp.Noise(1.2); Dsp.Biquad(dust, "bp", 4500, 0.6);
        for (int i = 0; i < dust.Length; i++) { double t = i / (double)Dsp.SR; dust[i] *= (float)(Math.Min(1, t / 0.15) * Math.Exp(-t * 2.5)); }
        Dsp.Mix(o, dust, t0 + 0.05, 0.06);
        Dsp.SoftClip(o, 1.3);
        Dsp.AddReverb(o, 0.15, 0.6, 0.3);
        Dsp.FadeOut(o, 0.25); Dsp.Normalize(o, 0.92);
        return o;
    }

    // ---------------- Security camera ----------------
    public static float[] CamCharge()
    {
        var o = B(0.7);
        var w = Dsp.Osc(0.6, t => 700 + 2600 * Math.Pow(t / 0.6, 1.6), "saw"); Dsp.Biquad(w, "bp", t => 1200 + 3500 * t / 0.6, 2.0);
        for (int i = 0; i < w.Length; i++) { double t = i / (double)Dsp.SR; w[i] *= (float)(Math.Pow(t / 0.6, 1.2) * (0.75 + 0.25 * Math.Sin(t * 2 * Math.PI * 38))); }
        Dsp.Mix(o, w, 0, 0.5);
        var hum = Dsp.Osc(0.6, t => 110, "saw"); Dsp.Biquad(hum, "lp", 500);
        for (int i = 0; i < hum.Length; i++) { double t = i / (double)Dsp.SR; hum[i] *= (float)(t / 0.6); }
        Dsp.Mix(o, hum, 0, 0.25);
        Dsp.FadeOut(o, 0.1); Dsp.Normalize(o, 0.6);
        return o;
    }

    public static float[] CamLaser()
    {
        var o = B(0.6);
        var z = Dsp.Osc(0.35, t => 2400 * Math.Exp(-t * 9) + 180, "saw"); Dsp.Biquad(z, "lp", t => 6000 * Math.Exp(-t * 6) + 600); Dsp.Env(z, 0.001, 0.12);
        Dsp.Mix(o, z, 0, 0.8);
        var z2 = Dsp.Osc(0.3, t => 1800 * Math.Exp(-t * 12) + 260, "square"); Dsp.Biquad(z2, "bp", 1500, 1.2); Dsp.Env(z2, 0.001, 0.08);
        Dsp.Mix(o, z2, 0.004, 0.35);
        var n = Dsp.Noise(0.2); Dsp.Biquad(n, "hp", 2500); Dsp.Env(n, 0.0005, 0.03); Dsp.Mix(o, n, 0, 0.6);
        var sub = Dsp.Osc(0.25, t => 75 * Math.Exp(-t * 6) + 45); Dsp.Env(sub, 0.002, 0.07); Dsp.Mix(o, sub, 0, 0.7);
        Dsp.SoftClip(o, 1.6); Dsp.AddReverb(o, 0.12, 0.6, 0.4);
        Dsp.FadeOut(o, 0.1); Dsp.Normalize(o, 0.85);
        return o;
    }

    public static float[] CamExplode()
    {
        var o = B(2.6);
        var r = new Random(777);
        var boom = Dsp.Noise(1.6); Dsp.Biquad(boom, "lp", t => 3500 * Math.Exp(-t * 4) + 180); Dsp.Env(boom, 0.001, 0.35); Dsp.Mix(o, boom, 0, 1.4);
        var sub = Dsp.Osc(1.2, t => 62 * Math.Exp(-t * 2.5) + 32); Dsp.Env(sub, 0.002, 0.35); Dsp.Mix(o, sub, 0, 1.3);
        var crack = Dsp.Noise(0.06); Dsp.Biquad(crack, "hp", 1500); Dsp.Env(crack, 0.0002, 0.01); Dsp.Mix(o, crack, 0, 1.2);
        // electrical crackle
        for (int k = 0; k < 40; k++)
        {
            double t = 0.02 + Math.Pow(r.NextDouble(), 1.4) * 0.9;
            var c = Dsp.Noise(0.015); Dsp.Biquad(c, "bp", 3000 + r.NextDouble() * 5000, 2); Dsp.Env(c, 0.0001, 0.002);
            Dsp.Mix(o, c, t, (0.25 + r.NextDouble() * 0.4) * Math.Exp(-t * 2.5));
        }
        // metal debris clinks
        for (int k = 0; k < 16; k++)
        {
            double t = 0.3 + Math.Pow(r.NextDouble(), 1.3) * 1.6;
            Dsp.Mix(o, MetalClick(0.2, 1800 + r.NextDouble() * 2500, 2600 + r.NextDouble() * 3000, 0.03 + r.NextDouble() * 0.05), t, (0.15 + r.NextDouble() * 0.2) * Math.Exp(-(t - 0.3) * 1.2));
        }
        Dsp.SoftClip(o, 1.5); Dsp.AddReverb(o, 0.22, 0.75, 0.35);
        Dsp.FadeOut(o, 0.4); Dsp.Normalize(o, 0.95);
        return o;
    }

    // ---------------- Stingers ----------------
    static float[] Pad(double sec, double[] midis, double cutoff, double attack, double release, double detune, double phaseSeed)
    {
        var o = B(sec);
        foreach (var m in midis)
            foreach (var d in new[] { -detune, 0, detune })
            {
                var s = Dsp.Osc(sec, _ => Dsp.MidiHz(m + d), "saw", (phaseSeed + m * 0.137 + d) % 1);
                Dsp.Mix(o, s, 0, 0.2);
            }
        Dsp.Biquad(o, "lp", cutoff, 0.8);
        for (int i = 0; i < o.Length; i++)
        {
            double t = i / (double)Dsp.SR;
            o[i] *= (float)(Math.Min(1, t / attack) * Math.Min(1, Math.Max(0, (sec - t) / release)));
        }
        return o;
    }

    public static float[][] MissionFailed()
    {
        double len = 5.0;
        var L = B(len); var R = B(len);
        var hit = Dsp.Osc(1.5, t => 60 * Math.Exp(-t * 2) + 30); Dsp.Env(hit, 0.002, 0.4);
        var hitN = Dsp.Noise(0.6); Dsp.Biquad(hitN, "lp", 500); Dsp.Env(hitN, 0.002, 0.12); Dsp.Mix(hit, hitN, 0, 0.8);
        // descending minor phrase: A3 - F3 - D3 over a sustained Dm, ending on dissonant cluster
        var seq = new (double at, double dur, double[] notes)[]
        {
            (0.0, 1.2, new double[]{ 57, 60, 64 }),
            (0.9, 1.2, new double[]{ 53, 57, 60 }),
            (1.8, 3.0, new double[]{ 50, 53, 57, 56 }),
        };
        int i0 = 0;
        foreach (var (at, dur, notes) in seq)
        {
            var pl = Pad(dur, notes, 1400 - i0 * 300, 0.05, dur * 0.6, 0.09, 0.1);
            var pr = Pad(dur, notes, 1400 - i0 * 300, 0.05, dur * 0.6, 0.11, 0.6);
            Dsp.Mix(L, pl, at, 0.5); Dsp.Mix(R, pr, at, 0.5);
            i0++;
        }
        var bass = Dsp.Osc(4.5, t => Dsp.MidiHz(t < 0.9 ? 33 : t < 1.8 ? 29 : 26), "tri"); Dsp.Env(bass, 0.01, 1.6);
        Dsp.Mix(L, bass, 0, 0.6); Dsp.Mix(R, bass, 0, 0.6);
        Dsp.Mix(L, hit, 0, 0.9); Dsp.Mix(R, hit, 0, 0.9);
        Dsp.Mix(L, hit, 1.8, 0.6); Dsp.Mix(R, hit, 1.8, 0.6);
        Dsp.AddReverb(L, 0.5, 0.88, 0.35, 0); Dsp.AddReverb(R, 0.5, 0.88, 0.35, 23);
        Dsp.FadeOut(L, 1.0); Dsp.FadeOut(R, 1.0);
        var ch = new[] { L, R }; Dsp.Normalize(ch, 0.9);
        return ch;
    }

    public static float[][] MissionComplete()
    {
        double len = 5.0;
        var L = B(len); var R = B(len);
        // brass-ish arpeggio C4 E4 G4 C5 -> sustained C major with added 9th
        int[] arp = { 60, 64, 67, 72 };
        for (int k = 0; k < arp.Length; k++)
        {
            double at = k * 0.14;
            foreach (var (buf, det) in new[] { (L, -0.06), (R, 0.06) })
            {
                var n = Dsp.Osc(0.6, _ => Dsp.MidiHz(arp[k] + det), "saw");
                Dsp.Biquad(n, "lp", t => 800 + 3000 * Math.Exp(-t * 6), 1.0); Dsp.Env(n, 0.01, 0.15);
                Dsp.Mix(buf, n, at, 0.45);
            }
        }
        double chordAt = 0.56;
        var chordNotes = new double[] { 48, 60, 64, 67, 72, 74 };
        var pl = Pad(4.0, chordNotes, 2600, 0.02, 2.4, 0.08, 0.2);
        var pr = Pad(4.0, chordNotes, 2600, 0.02, 2.4, 0.1, 0.7);
        Dsp.Mix(L, pl, chordAt, 0.45); Dsp.Mix(R, pr, chordAt, 0.45);
        // timpani-ish hit
        var hit = Dsp.Osc(1.0, t => 98 * Math.Exp(-t * 1.5) + 50); Dsp.Env(hit, 0.002, 0.3);
        Dsp.Mix(L, hit, chordAt, 0.8); Dsp.Mix(R, hit, chordAt, 0.8);
        // bell sparkles
        var r = new Random(5);
        int[] bells = { 84, 88, 91, 96, 91, 88, 96, 100 };
        for (int k = 0; k < bells.Length; k++)
        {
            var b = Dsp.Osc(1.0, _ => Dsp.MidiHz(bells[k])); var b2 = Dsp.Osc(1.0, _ => Dsp.MidiHz(bells[k]) * 2.76);
            Dsp.Mix(b, b2, 0, 0.3); Dsp.Env(b, 0.001, 0.25);
            double at = chordAt + 0.1 + k * 0.11;
            double pan = r.NextDouble();
            Dsp.Mix(L, b, at, 0.15 * (1 - pan) + 0.05); Dsp.Mix(R, b, at, 0.15 * pan + 0.05);
        }
        Dsp.AddReverb(L, 0.45, 0.86, 0.3, 0); Dsp.AddReverb(R, 0.45, 0.86, 0.3, 23);
        Dsp.FadeOut(L, 1.2); Dsp.FadeOut(R, 1.2);
        var ch = new[] { L, R }; Dsp.Normalize(ch, 0.9);
        return ch;
    }

    // ---------------- Music ----------------
    public static float[][] GameplayMusic()
    {
        const double bpm = 96;
        double beat = 60 / bpm, bar = beat * 4;
        int bars = 16;
        double len = bars * bar, tailLen = 4.0;
        var L = B(len + tailLen); var R = B(len + tailLen);
        var r = new Random(2024);

        // chord roots (midi) per 4-bar section: Am, F, Dm, E
        var sections = new[]
        {
            (root: 45, chord: new double[]{ 57, 60, 64 }),
            (root: 41, chord: new double[]{ 53, 57, 60 }),
            (root: 38, chord: new double[]{ 50, 53, 57 }),
            (root: 40, chord: new double[]{ 52, 56, 59 }),
        };

        for (int s = 0; s < 4; s++)
        {
            double at = s * 4 * bar;
            var (root, chord) = sections[s];
            // pad (sustained 4 bars, slow swell)
            var pl = Pad(4 * bar + 1.2, chord, 750, 1.2, 1.4, 0.08, 0.13 * s);
            var pr = Pad(4 * bar + 1.2, chord, 750, 1.2, 1.4, 0.11, 0.13 * s + 0.5);
            Dsp.Mix(L, pl, at, 0.22); Dsp.Mix(R, pr, at, 0.22);

            // pulsing 8th-note bass
            for (int e = 0; e < 32; e++)
            {
                double t0 = at + e * beat / 2;
                int note = root - 12 + ((e % 8 == 7) ? 7 : 0);
                var b = Dsp.Osc(beat / 2, _ => Dsp.MidiHz(note), "saw");
                Dsp.Biquad(b, "lp", t => 220 + 500 * Math.Exp(-t * 25), 1.2); Dsp.Env(b, 0.004, 0.09);
                double acc = (e % 2 == 0) ? 0.5 : 0.32;
                Dsp.Mix(L, b, t0, acc); Dsp.Mix(R, b, t0, acc);
            }

            // sparse arpeggio pluck on second half of the loop
            if (s >= 1)
            {
                double[] pent = { chord[0] + 12, chord[1] + 12, chord[2] + 12, chord[1] + 24, chord[2] + 12 };
                for (int e = 0; e < 16; e++)
                {
                    if (r.NextDouble() < (s == 1 ? 0.35 : 0.55)) continue;
                    double t0 = at + e * beat + (r.NextDouble() < 0.3 ? beat / 2 : 0);
                    double n = pent[r.Next(pent.Length)];
                    var p = Dsp.Osc(0.6, _ => Dsp.MidiHz(n), "tri"); Dsp.Env(p, 0.002, 0.12);
                    double pan = 0.25 + r.NextDouble() * 0.5;
                    Dsp.Mix(L, p, t0, 0.09 * (1 - pan)); Dsp.Mix(R, p, t0, 0.09 * pan);
                    // echo (dotted 8th)
                    Dsp.Mix(L, p, t0 + beat * 0.75, 0.04 * pan); Dsp.Mix(R, p, t0 + beat * 0.75, 0.04 * (1 - pan));
                }
            }
        }

        // drums
        for (int b = 0; b < bars; b++)
        {
            double t0 = b * bar;
            // kick on 1 and the "and" of 2 + 3
            foreach (var kb in new[] { 0.0, 1.5, 2.0 })
            {
                if (b < 2 && kb != 0.0) continue; // intro: lighter
                var k = Dsp.Osc(0.4, t => 110 * Math.Exp(-t * 30) + 45); Dsp.Env(k, 0.001, 0.12);
                Dsp.Mix(L, k, t0 + kb * beat, 0.55); Dsp.Mix(R, k, t0 + kb * beat, 0.55);
            }
            // rim on 2 & 4
            if (b >= 2)
                foreach (var rb in new[] { 1.0, 3.0 })
                {
                    var rim = Dsp.Noise(0.08); Dsp.Biquad(rim, "bp", 1900, 3); Dsp.Env(rim, 0.0005, 0.012);
                    var tone = Dsp.Osc(0.08, _ => 820); Dsp.Env(tone, 0.0005, 0.01); Dsp.Mix(rim, tone, 0, 0.5);
                    Dsp.Mix(L, rim, t0 + rb * beat, 0.22); Dsp.Mix(R, rim, t0 + rb * beat, 0.18);
                }
            // 16th hats
            for (int h = 0; h < 16; h++)
            {
                var hat = Dsp.Noise(0.05); Dsp.Biquad(hat, "hp", 7500); Dsp.Env(hat, 0.0005, h % 4 == 2 ? 0.03 : 0.012);
                double g = (h % 4 == 2 ? 0.12 : 0.05) * (b < 2 ? 0.5 : 1);
                Dsp.Mix(L, hat, t0 + h * beat / 4, g * 0.8); Dsp.Mix(R, hat, t0 + h * beat / 4, g);
            }
        }

        // low drone through whole loop (A1)
        double droneHz = Math.Round(Dsp.MidiHz(33) * len) / len; // whole cycles -> no seam
        var drone = Dsp.Osc(len, _ => droneHz); Dsp.Mix(L, drone, 0, 0.12); Dsp.Mix(R, drone, 0, 0.12);

        Dsp.AddReverb(L, 0.25, 0.85, 0.4, 0); Dsp.AddReverb(R, 0.25, 0.85, 0.4, 23);

        // fold tail back to the start for a seamless loop
        var outL = B(len); var outR = B(len);
        for (int i = 0; i < outL.Length; i++) { outL[i] = L[i]; outR[i] = R[i]; }
        for (int i = outL.Length; i < L.Length; i++) { outL[i - outL.Length] += L[i]; outR[i - outR.Length] += R[i]; }
        var ch = new[] { outL, outR }; Dsp.Normalize(ch, 0.8);
        return ch;
    }
}


// Stealth takedown audio. Timings come from bone analysis of MainPlayer_/Guard_StealthTakedown (30 fps):
// steps 0.75/1.05, hand reaches neck 1.07, grip 1.47, yank 1.57, guard dragged/foot drops 1.9-2.4,
// struggle kicks 2.8-3.1 & 3.4-4.0, release 4.35, knee 5.15, neck snap 5.38, fall: hips 5.95, head 6.10, legs 6.50.
static class Takedown
{
    const double Len = 7.6;

    static float[] Shaped(float[] b, double len, double attack)
    {
        for (int i = 0; i < b.Length; i++)
        {
            double t = i / (double)Dsp.SR;
            double a = Math.Min(1, t / attack) * Math.Max(0, 1 - Math.Max(0, t - attack) / Math.Max(1e-4, len - attack));
            b[i] *= (float)(a * a);
        }
        return b;
    }

    // fabric: filtered noise with a ragged amplitude so it reads as cloth, not wind
    static float[] Cloth(double sec, double fc, int seed, double attack = 0.05)
    {
        var r = new Random(seed);
        var n = Dsp.Noise(sec); Dsp.Biquad(n, "bp", t => fc * (0.8 + 0.4 * Math.Sin(t * 23 + seed)), 0.8);
        double g = 0.5;
        for (int i = 0; i < n.Length; i++) { if (i % 220 == 0) g = 0.35 + r.NextDouble() * 0.65; n[i] *= (float)g; }
        return Shaped(n, sec, attack);
    }

    static float[] Whoosh(double sec, double f0, double f1)
    {
        var n = Dsp.Noise(sec); Dsp.Biquad(n, "bp", t => f0 + (f1 - f0) * (t / sec), 1.1);
        for (int i = 0; i < n.Length; i++) { double t = i / (double)Dsp.SR; n[i] *= (float)Math.Pow(Math.Sin(Math.PI * t / sec), 2); }
        return n;
    }

    // dull body impact: sub thump + low noise + a bit of cloth slap
    static float[] BodyHit(double weight, int seed)
    {
        var o = Dsp.Buf(0.6);
        var th = Dsp.Osc(0.5, t => (70 + 40 * (1 - weight)) * Math.Exp(-t * 14) + 34); Dsp.Env(th, 0.002, 0.07 + 0.08 * weight); Dsp.Mix(o, th, 0, 1.0);
        var lo = Dsp.Noise(0.3); Dsp.Biquad(lo, "lp", 380 + 300 * (1 - weight)); Dsp.Env(lo, 0.001, 0.04 + 0.04 * weight); Dsp.Mix(o, lo, 0, 0.9);
        var slap = Cloth(0.12, 1500, seed, 0.004); Dsp.Mix(o, slap, 0, 0.35);
        return o;
    }

    // gear on the guard (rifle sling, buckles): short metallic rattles
    static float[] Rattle(double sec, int hits, int seed)
    {
        var r = new Random(seed); var o = Dsp.Buf(sec + 0.2);
        for (int k = 0; k < hits; k++)
        {
            double at = sec * Math.Pow(r.NextDouble(), 1.6);
            var c = Dsp.Noise(0.06); Dsp.Biquad(c, "bp", 2200 + r.NextDouble() * 2600, 6); Dsp.Env(c, 0.0003, 0.008 + r.NextDouble() * 0.01);
            var ring = Dsp.Osc(0.08, _ => 1800 + r.NextDouble() * 1500); Dsp.Env(ring, 0.0003, 0.012); Dsp.Mix(c, ring, 0, 0.3);
            Dsp.Mix(o, c, at, (0.25 + r.NextDouble() * 0.5) * (1 - 0.5 * at / sec));
        }
        return o;
    }

    // boot scuff on concrete
    static float[] Scuff(double sec, int seed)
    {
        var n = Dsp.Noise(sec); Dsp.Biquad(n, "bp", t => 1400 + 1600 * t / sec, 1.3);
        var r = new Random(seed);
        for (int i = 0; i < n.Length; i++) { double t = i / (double)Dsp.SR; n[i] *= (float)(Math.Sin(Math.PI * t / sec) * (0.6 + 0.4 * r.NextDouble())); }
        var heel = Dsp.Noise(0.05); Dsp.Biquad(heel, "lp", 600); Dsp.Env(heel, 0.001, 0.012); Dsp.Mix(n, heel, 0, 0.8);
        return n;
    }

    // vertebra crack: two/three sharp dry snaps with a hollow knock
    static float[] Crack()
    {
        var o = Dsp.Buf(0.4);
        double[] at = { 0, 0.018, 0.041 }; double[] g = { 1.0, 0.7, 0.45 };
        for (int k = 0; k < 3; k++)
        {
            var c = Dsp.Noise(0.05); Dsp.Biquad(c, "bp", 3200 - k * 600, 2.5); Dsp.Env(c, 0.0001, 0.0035);
            var hp = Dsp.Noise(0.02); Dsp.Biquad(hp, "hp", 5000); Dsp.Env(hp, 0.0001, 0.0012); Dsp.Mix(c, hp, 0, 0.6);
            Dsp.Mix(o, c, at[k], g[k]);
        }
        var knock = Dsp.Osc(0.12, t => 260 * Math.Exp(-t * 30) + 140); Dsp.Env(knock, 0.0005, 0.018); Dsp.Mix(o, knock, 0.004, 0.55);
        return o;
    }

    static float[] Step(double gain, int v)
    {
        var s = Snd.Footstep(v); Dsp.Biquad(s, "lp", 2500); Dsp.Gain(s, gain); return s; // soft-soled sneak
    }

    public static float[] Foley()
    {
        Dsp.Rng = new Random(4242);
        var o = Dsp.Buf(Len);
        // sneak in
        Dsp.Mix(o, Step(0.35, 2), 0.74, 1); Dsp.Mix(o, Step(0.3, 4), 1.04, 1);
        Dsp.Mix(o, Cloth(0.5, 1800, 1, 0.2), 0.6, 0.12);
        // arm swing + grab (gloved hand on collar, gear jolts)
        Dsp.Mix(o, Whoosh(0.32, 700, 2600), 1.12, 0.35);
        Dsp.Mix(o, BodyHit(0.25, 2), 1.46, 0.55);
        Dsp.Mix(o, Cloth(0.35, 2200, 3, 0.01), 1.46, 0.6);
        Dsp.Mix(o, Rattle(0.35, 6, 4), 1.5, 0.5);
        // yank back: big cloth movement, guard dragged, boot drops/scrapes
        Dsp.Mix(o, Cloth(0.9, 1300, 5, 0.08), 1.55, 0.55);
        Dsp.Mix(o, Whoosh(0.45, 400, 1400), 1.6, 0.25);
        Dsp.Mix(o, Scuff(0.35, 6), 1.95, 0.45);
        Dsp.Mix(o, BodyHit(0.4, 7), 2.36, 0.4);
        Dsp.Mix(o, Scuff(0.25, 8), 2.38, 0.5);
        Dsp.Mix(o, Rattle(0.5, 7, 9), 2.25, 0.4);
        // choke-hold struggle: continuous tight cloth strain + kicking boots + gear
        Dsp.Mix(o, Cloth(1.8, 1600, 10, 0.3), 2.45, 0.28);
        foreach (var (at, len, sd) in new[] { (2.8, 0.22, 11), (3.05, 0.18, 12), (3.45, 0.25, 13), (3.75, 0.2, 14), (3.98, 0.22, 15) })
            Dsp.Mix(o, Scuff(len, sd), at, 0.42);
        Dsp.Mix(o, Rattle(1.4, 9, 16), 2.75, 0.3);
        Dsp.Mix(o, Cloth(0.3, 2000, 17, 0.02), 2.78, 0.35); Dsp.Mix(o, Cloth(0.3, 2000, 18, 0.02), 3.66, 0.35);
        // release + reposition, knee strike
        Dsp.Mix(o, Whoosh(0.3, 900, 2200), 4.3, 0.3);
        Dsp.Mix(o, Cloth(0.5, 1500, 19, 0.06), 4.35, 0.35);
        Dsp.Mix(o, Whoosh(0.22, 500, 1600), 4.92, 0.3);
        Dsp.Mix(o, BodyHit(0.7, 20), 5.14, 0.85);
        // neck snap
        Dsp.Mix(o, Crack(), 5.37, 0.9);
        var sub = Dsp.Osc(1.6, t => 46 - 8 * t); Dsp.Env(sub, 0.004, 0.5); Dsp.Mix(o, sub, 5.37, 0.45);  // felt, not heard
        // fall: legs flung, hips hit, head knocks, rifle/gear clatter, legs drop
        Dsp.Mix(o, Whoosh(0.5, 300, 900), 5.5, 0.25);
        Dsp.Mix(o, BodyHit(1.0, 21), 5.94, 1.0);
        Dsp.Mix(o, Rattle(0.6, 10, 22), 5.96, 0.75);
        Dsp.Mix(o, BodyHit(0.5, 23), 6.1, 0.55);
        Dsp.Mix(o, BodyHit(0.3, 24), 6.48, 0.4); Dsp.Mix(o, BodyHit(0.25, 25), 6.56, 0.3);
        Dsp.Mix(o, Cloth(0.6, 1200, 26, 0.02), 6.0, 0.3);
        Dsp.Mix(o, Step(0.3, 1), 5.95, 0.6); // player plants foot
        // dark tension bed under the struggle (dissonant low cluster, swells into the snap, cut dead after)
        var bed = Dsp.Buf(4.0);
        foreach (var m in new[] { 33.0, 34.0, 40.0 })
        { var d = Dsp.Osc(4.0, _ => Dsp.MidiHz(m), "tri"); Dsp.Mix(bed, d, 0, 0.33); }
        Dsp.Biquad(bed, "lp", t => 180 + 500 * t / 4.0);
        for (int i = 0; i < bed.Length; i++) { double t = i / (double)Dsp.SR; bed[i] *= (float)(Math.Pow(t / 4.0, 2) * (t > 3.92 ? (4.0 - t) / 0.08 : 1)); }
        Dsp.Mix(o, bed, 1.38, 0.22);
        Dsp.Biquad(o, "hp", 30);
        Dsp.AddReverb(o, 0.1, 0.65, 0.45);
        Dsp.FadeOut(o, 0.5); Dsp.Normalize(o, 0.9);
        return o;
    }

    // guard: startled gasp at the grab, strangled gurgles through the choke, last croak cut by the snap, breath leaves body
    public static float[] GuardVoice()
    {
        var L = Vocal.Line; var V = Vocal.Vowels;
        var o = Dsp.Buf(Len);
        // sharp intake at the grab
        var gasp = Dsp.Noise(0.28); Dsp.Biquad(gasp, "bp", t => 1200 + 5000 * t, 2.2);
        for (int i = 0; i < gasp.Length; i++) { double t = i / (double)Dsp.SR; gasp[i] *= (float)(Math.Sin(Math.PI * t / 0.28)); }
        Dsp.Mix(o, gasp, 1.5, 0.45);
        // startled "hgh!" as he is yanked
        Dsp.Mix(o, Vocal.Render(0.22, L((0, 165), (0.22, 140)), V((0, 'e'), (0.22, 'u')), L((0, 0), (0.015, 1), (0.12, 0.7), (0.22, 0)), _ => 0.4, _ => 0.35, 701, 2.8), 1.62, 0.8);
        // strangled bursts during the hold (pitch strains up, more fry as air runs out)
        var bursts = new (double at, double len, double f)[] { (2.05, 0.18, 150), (2.42, 0.14, 160), (2.82, 0.24, 172), (3.12, 0.16, 168), (3.5, 0.3, 180), (3.85, 0.2, 165), (4.08, 0.35, 150) };
        int k = 0;
        foreach (var (at, len, f) in bursts)
        {
            double fry = 0.4 + 0.08 * k;
            Dsp.Mix(o, Vocal.Render(len, L((0, f), (len, f * 0.85)), V((0, 'e'), (len, k % 2 == 0 ? 'u' : 'e')),
                L((0, 0), (0.012, 1), (len * 0.6, 0.65), (len, 0)), _ => 0.5, L((0, fry), (len, Math.Min(1, fry + 0.3))), 710 + k, 3.4), at, 0.75 - 0.03 * k);
            k++;
        }
        // ragged breath while loosened (4.35-5.1)
        Dsp.Mix(o, Vocal.Render(0.55, _ => 95, V((0, 'h'), (0.55, 'u')), L((0, 0), (0.1, 0.5), (0.55, 0)), _ => 1.0, _ => 0.3, 720, 1.2), 4.42, 0.5);
        // "uhff" on the knee
        Dsp.Mix(o, Vocal.Render(0.2, L((0, 140), (0.2, 100)), V((0, 'u'), (0.2, 'h')), L((0, 0), (0.01, 1), (0.2, 0)), _ => 0.6, _ => 0.3, 721, 2.5), 5.15, 0.85);
        // croak cut off by the snap
        var croak = Vocal.Render(0.24, L((0, 120), (0.24, 90)), V((0, 'a'), (0.24, 'e')), L((0, 0), (0.02, 0.9), (0.24, 1)), _ => 0.3, _ => 0.8, 722, 3.0);
        int cut = Dsp.N(5.38);
        int st = Dsp.N(5.24);
        for (int i = 0; i < croak.Length && st + i < cut; i++) o[st + i] += croak[i] * 0.8f;
        // last air pushed out on impact, then nothing
        Dsp.Mix(o, Vocal.Render(0.6, _ => 70, V((0, 'u'), (0.6, 'h')), L((0, 0.35), (0.6, 0)), _ => 0.9, _ => 0.9, 723, 1.0), 5.97, 0.45);
        Dsp.Biquad(o, "hp", 80);
        Dsp.AddReverb(o, 0.12, 0.7, 0.45);
        Dsp.FadeOut(o, 0.4); Dsp.Normalize(o, 0.85);
        return o;
    }
}
