"""Derive game-ready one-shots from the MaskRift source recordings.

Usage: python process_maskrift.py <srcDir> <outDir>

The source WAVs (16-bit PCM) are long takes: continuous walking/running loops,
gunshots with multi-second reverb tails, a 5 s reload take, a jump with
leading silence. This script slices/trims them so they work with the game's
existing triggers (distance-based footsteps, 0.5 s fire rate, 1.5 s reload).
"""
import array
import math
import os
import sys
import wave


def load(path):
    w = wave.open(path)
    sr, ch, sw = w.getframerate(), w.getnchannels(), w.getsampwidth()
    assert sw == 2, f"{path}: expected 16-bit PCM"
    data = array.array("h", w.readframes(w.getnframes()))
    chans = [data[c::ch] for c in range(ch)]
    return sr, chans


def save(path, sr, chans):
    n = len(chans[0])
    out = array.array("h", bytes(2 * n * len(chans)))
    for c, x in enumerate(chans):
        out[c::len(chans)] = array.array("h", (max(-32768, min(32767, int(v))) for v in x))
    with wave.open(path, "wb") as w:
        w.setnchannels(len(chans))
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(out.tobytes())
    print(f"  wrote {os.path.basename(path)}  {n / sr:.2f}s")


def cut(sr, chans, t0, t1, fade_in=0.005, fade_out=0.05):
    a, b = int(t0 * sr), int(t1 * sr)
    segs = [list(x[a:b]) for x in chans]
    n = len(segs[0])
    fi, fo = max(1, int(fade_in * sr)), max(1, int(fade_out * sr))
    for x in segs:
        for i in range(min(fi, n)):
            x[i] *= i / fi
        for i in range(min(fo, n)):
            # equal-power-ish tail fade to avoid an audible click
            x[n - 1 - i] *= math.sin(0.5 * math.pi * i / fo)
    return segs


def concat(*parts):
    return [sum((p[c] for p in parts), []) for c in range(len(parts[0]))]


def loopify(sr, chans, t0, t1, xfade):
    """Seamless loop of [t0, t1): the last `xfade` seconds are crossfaded into the start."""
    a, b, n = int(t0 * sr), int(t1 * sr), int(xfade * sr)
    out = []
    for x in chans:
        seg = list(x[a:b])
        body = seg[:len(seg) - n]
        tail = seg[len(seg) - n:]
        for i in range(n):
            g = i / n
            body[i] = seg[i] * math.sqrt(g) + tail[i] * math.sqrt(1 - g)
        out.append(body)
    return out


def envelope(sr, chans, win_s=0.005):
    win = int(sr * win_s)
    mono = chans[0]
    env = []
    for i in range(0, len(mono), win):
        seg = mono[i:i + win]
        env.append(math.sqrt(sum(v * v for v in seg) / max(1, len(seg))))
    return env, win_s


def onsets(env, win_s, min_gap, thresh_db=-26.0):
    peak = max(env)
    hi = peak * 10 ** (thresh_db / 20)
    gap = int(min_gap / win_s)
    found, last = [], -10**9
    for i, v in enumerate(env):
        if v >= hi and i - last >= gap:
            found.append(i * win_s)
            last = i
    return found


def normalize(chans, peak_db):
    peak = max(max(abs(v) for v in x) for x in chans) or 1
    g = 32767 * 10 ** (peak_db / 20) / peak
    return [[v * g for v in x] for x in chans]


def slice_steps(src, out_dir, prefix, min_gap, max_len, count, peak_db):
    sr, chans = load(src)
    env, ws = envelope(sr, chans)
    on = onsets(env, ws, min_gap)
    dur = len(chans[0]) / sr
    # skip the first and last onsets: they can be clipped by the take edges
    on = on[1:-1]
    step = max(1, len(on) // count)
    picked = on[::step][:count]
    for k, t in enumerate(picked, 1):
        nxt = next((o for o in on if o > t), dur)
        t0 = max(0.0, t - 0.015)
        t1 = min(nxt - 0.02, t + max_len, dur)
        seg = normalize(cut(sr, chans, t0, t1, fade_out=0.06), peak_db)
        save(os.path.join(out_dir, f"{prefix}_{k:02d}.wav"), sr, seg)
    print(f"  {prefix}: {len(on)} onsets, kept {len(picked)}")


def main():
    src, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    # later additions were saved next to the folder, so fall back to its parent
    S = lambda n: next(p for p in (os.path.join(src, n + ".wav"),
                                   os.path.join(os.path.dirname(os.path.abspath(src)), n + ".wav"))
                       if os.path.exists(p))
    O = lambda n: os.path.join(out, n + ".wav")

    print("footsteps")
    # min gap ~70% of each take's cadence; peak level sets how loud each gait is
    slice_steps(S("WalkingSound"), out, "SFX_MR_Step_Walk", 0.35, 0.42, 8, -6.0)
    slice_steps(S("Runningsound"), out, "SFX_MR_Step_Run", 0.22, 0.30, 8, -4.0)
    slice_steps(S("CrouchWalkingSound"), out, "SFX_MR_Step_Crouch", 0.55, 0.60, 8, -12.0)
    slice_steps(S("slowWalkingSound"), out, "SFX_MR_Step_Slow", 0.70, 0.60, 6, -9.0)

    print("weapons")
    sr, c = load(S("playerGunShot"))
    save(O("SFX_MR_PlayerShot"), sr, cut(sr, c, 0.0, 1.0, fade_in=0.001, fade_out=0.35))
    sr, c = load(S("EnemyGunshot"))
    save(O("SFX_MR_EnemyShot"), sr, cut(sr, c, 0.0, 1.1, fade_in=0.001, fade_out=0.4))
    sr, c = load(S("GunReload"))
    # mag out, mag in, charging handle -> fits the 1.5 s reload timer
    save(O("SFX_MR_Reload"), sr, concat(
        cut(sr, c, 0.10, 0.95, fade_out=0.03),
        cut(sr, c, 2.08, 2.70, fade_out=0.03),
        cut(sr, c, 4.40, 4.80, fade_out=0.08)))

    print("movement")
    sr, c = load(S("JumpingSound"))
    save(O("SFX_MR_Jump"), sr, cut(sr, c, 0.06, 1.6, fade_out=0.3))
    sr, c = load(S("LandingSound"))
    save(O("SFX_MR_Land"), sr, cut(sr, c, 0.0, 0.9, fade_in=0.001, fade_out=0.25))

    print("impacts")
    sr, c = load(S("GunShotImpactSound"))
    save(O("SFX_MR_SurfaceImpact"), sr, cut(sr, c, 0.0, 1.0, fade_in=0.001, fade_out=0.3))

    print("security camera")
    # 4 s build-up -> 0.75 s charge that fits ChargeTime (0.7 s) before the first shot;
    # the long fade-in keeps the rising "spin-up" feel
    sr, c = load(S("LaserBeamLoading"))
    save(O("SFX_MR_CamCharge"), sr, cut(sr, c, 1.10, 1.85, fade_in=0.45, fade_out=0.06))
    # drop the ~0.15 s lead-in so the blast lands on the same frame as the explosion VFX
    sr, c = load(S("CameraDestroySound"))
    save(O("SFX_MR_CamDestroy"), sr, cut(sr, c, 0.14, 4.0, fade_in=0.002, fade_out=0.4))

    print("objectives")
    # sustained part only (the take fades out after ~2.5 s); looped for the whole extraction
    sr, c = load(S("extractingData"))
    save(O("SFX_MR_ExtractLoop"), sr, loopify(sr, c, 0.05, 2.45, 0.3))


if __name__ == "__main__":
    main()
