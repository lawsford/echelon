"""Deterministic Procedural Audio Generator for Echelon POC (uses Python stdlib + numpy).

Synthesizes atmospheric modern-warfare strategy music, tactical ambience, UI clicks,
zoom pulses, 120mm tank cannon fire, and artillery explosions into 16-bit PCM WAV files.
"""

import argparse
import math
import os
import wave
import numpy as np

SR = 44100


def write_wav(path: str, samples: np.ndarray, sample_rate: int = SR):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    peak = float(np.max(np.abs(samples)))
    if peak > 0.96:
        samples = samples * (0.94 / peak)
    pcm = np.clip(samples * 32767.0, -32768, 32767).astype(np.int16)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sample_rate)
        wf.writeframes(pcm.tobytes())


def lowpass_smooth(x: np.ndarray, window: int) -> np.ndarray:
    if window <= 1:
        return x
    kernel = np.ones(window, dtype=np.float64) / window
    return np.convolve(x, kernel, mode="same")


def gen_menu_theme() -> np.ndarray:
    """24-second seamless tactical war-room ambient music loop (Dm9 -> BbMaj7 -> Gm7 -> A7sus4)."""
    dur = 24.0
    n = int(SR * dur)
    t = np.linspace(0.0, dur, n, endpoint=False)
    out = np.zeros(n, dtype=np.float64)

    # 4 bars x 6 seconds = 24 seconds (loop-exact integer cycles at 100 BPM-ish pulse)
    chords = [
        (73.42, [146.83, 174.61, 220.00, 261.63, 329.63]),  # Dm9
        (58.27, [116.54, 174.61, 220.00, 293.66]),          # BbMaj7
        (98.00, [196.00, 233.08, 293.66, 349.23]),          # Gm7
        (55.00, [110.00, 164.81, 220.00, 293.66]),          # A7sus4
    ]

    bar_len = dur / len(chords)
    for idx, (bass_f, notes) in enumerate(chords):
        t0 = idx * bar_len
        t1 = (idx + 1) * bar_len
        mask = (t >= t0) & (t < t1)
        lt = t[mask] - t0

        # Smooth cross-fade envelope per bar so chords glide seamlessly
        env = np.minimum(lt / 0.85, 1.0) * np.minimum((bar_len - lt) / 0.85, 1.0)

        # Warm sub-bass drone
        bass = 0.28 * np.sin(2.0 * np.pi * bass_f * lt) + 0.10 * np.sin(2.0 * np.pi * bass_f * 2.0 * lt)

        # Detuned atmospheric tactical synth pad
        pad = np.zeros_like(lt)
        for nf in notes:
            pad += 0.065 * np.sin(2.0 * np.pi * nf * lt)
            pad += 0.045 * np.sin(2.0 * np.pi * (nf * 1.0035) * lt + 0.7)
            pad += 0.025 * np.sin(2.0 * np.pi * (nf * 0.9965) * lt + 1.9)

        # Subtle C4ISR rhythmic sonar/arpeggio pulse every 0.75s
        pulse_phase = np.mod(lt, 0.75)
        pulse_env = np.exp(-pulse_phase * 9.5) * (0.55 + 0.45 * np.sin(2.0 * np.pi * lt / bar_len))
        arp_note = notes[idx % len(notes)] * 2.0
        pulse = 0.075 * pulse_env * np.sin(2.0 * np.pi * arp_note * lt)

        out[mask] += env * (bass + pad) + pulse

    # Subtle rhythmic low-end tactical heartbeat (every 1.5s)
    beat_phase = np.mod(t, 1.5)
    kick_freq = 44.0 + 48.0 * np.exp(-beat_phase * 28.0)
    kick = 0.16 * np.exp(-beat_phase * 8.5) * np.sin(2.0 * np.pi * kick_freq * beat_phase)
    out += kick

    # Ensure exact zero-click seamless loop at boundaries
    fade = int(SR * 0.08)
    out[:fade] *= np.linspace(0.0, 1.0, fade)
    out[-fade:] *= np.linspace(1.0, 0.0, fade)
    return out * 0.75


def gen_battle_ambience() -> np.ndarray:
    """16-second seamless modern battlefield wind/rumble + distant muffled artillery ambience."""
    dur = 16.0
    n = int(SR * dur)
    rng = np.random.default_rng(20261228)
    t = np.linspace(0.0, dur, n, endpoint=False)

    # Filtered atmospheric valley wind bed
    noise = rng.standard_normal(n)
    wind = lowpass_smooth(lowpass_smooth(noise, 45), 45) * 0.32
    wind *= 0.8 + 0.2 * np.sin(2.0 * np.pi * t / dur)

    # Low distant mechanized/command hum
    hum = 0.06 * np.sin(2.0 * np.pi * 48.0 * t) + 0.04 * np.sin(2.0 * np.pi * 72.0 * t)

    # 3 distant muffled artillery thumps baked softly into the horizon
    rumble = np.zeros(n, dtype=np.float64)
    for hit_t in (2.4, 7.9, 12.6):
        dt = t - hit_t
        m = (dt >= 0.0) & (dt < 2.2)
        env = np.exp(-dt[m] * 2.4) * (1.0 - np.exp(-dt[m] * 35.0))
        thump = lowpass_smooth(rng.standard_normal(np.sum(m)), 30) * 0.9 + 0.5 * np.sin(2.0 * np.pi * 42.0 * dt[m])
        rumble[m] += env * thump * 0.22

    out = wind + hum + rumble
    fade = int(SR * 0.15)
    out[:fade] *= np.linspace(0.0, 1.0, fade)
    out[-fade:] *= np.linspace(1.0, 0.0, fade)
    return out * 0.65


def gen_ui_click() -> np.ndarray:
    dur = 0.09
    n = int(SR * dur)
    t = np.linspace(0.0, dur, n, endpoint=False)
    tone = np.sin(2.0 * np.pi * 920.0 * t) * np.exp(-t * 52.0)
    confirm = np.sin(2.0 * np.pi * 1380.0 * t) * np.exp(-np.maximum(0.0, t - 0.015) * 65.0) * (t >= 0.015)
    return (0.45 * tone + 0.35 * confirm)


def gen_ui_hover() -> np.ndarray:
    dur = 0.045
    n = int(SR * dur)
    t = np.linspace(0.0, dur, n, endpoint=False)
    return 0.24 * np.sin(2.0 * np.pi * 1120.0 * t) * np.exp(-t * 85.0)


def gen_zoom_tick() -> np.ndarray:
    dur = 0.075
    n = int(SR * dur)
    t = np.linspace(0.0, dur, n, endpoint=False)
    freq = 640.0 + 260.0 * (t / dur)
    return 0.28 * np.sin(2.0 * np.pi * freq * t) * np.exp(-t * 44.0)


def gen_tank_fire() -> np.ndarray:
    """Punchy 120mm smoothbore cannon crack + low breech thump."""
    dur = 0.55
    n = int(SR * dur)
    rng = np.random.default_rng(120001)
    t = np.linspace(0.0, dur, n, endpoint=False)

    # Sharp muzzle crack transient
    crack = rng.standard_normal(n) * np.exp(-t * 26.0)
    # Deep low-end cannon punch
    punch_f = 115.0 * np.exp(-t * 14.0) + 36.0
    punch = np.sin(2.0 * np.pi * np.cumsum(punch_f) / SR) * np.exp(-t * 7.5)
    # Distant echo tail
    tail = lowpass_smooth(rng.standard_normal(n), 18) * np.exp(-t * 5.2) * 0.45
    return (0.55 * crack + 0.65 * punch + tail) * 0.85


def gen_explosion() -> np.ndarray:
    """Heavy artillery/armor impact boom + low-pass rumble."""
    dur = 1.15
    n = int(SR * dur)
    rng = np.random.default_rng(909090)
    t = np.linspace(0.0, dur, n, endpoint=False)

    burst = lowpass_smooth(rng.standard_normal(n), 8) * np.exp(-t * 6.0)
    sub_f = 78.0 * np.exp(-t * 7.0) + 26.0
    sub = np.sin(2.0 * np.pi * np.cumsum(sub_f) / SR) * np.exp(-t * 3.8)
    debris = lowpass_smooth(rng.standard_normal(n), 24) * np.exp(-t * 2.6) * 0.6
    return (0.55 * burst + 0.70 * sub + debris) * 0.90


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", required=True)
    args = parser.parse_args()

    clips = {
        "menu_theme.wav": gen_menu_theme(),
        "battle_ambience.wav": gen_battle_ambience(),
        "ui_click.wav": gen_ui_click(),
        "ui_hover.wav": gen_ui_hover(),
        "zoom_tick.wav": gen_zoom_tick(),
        "tank_fire.wav": gen_tank_fire(),
        "explosion.wav": gen_explosion(),
    }

    for name, samples in clips.items():
        out_path = os.path.join(args.out_dir, name)
        write_wav(out_path, samples)
        size_kb = os.path.getsize(out_path) / 1024.0
        print(f"[AUDIO-GEN] Built {name} | {size_kb:.1f} KB")


if __name__ == "__main__":
    main()
