#!/usr/bin/env python3
"""
마블 챔피언스 PC — 효과음 합성 스크립트.
외부 음원 없이 순수 파이썬(numpy)으로 WAV 를 만든다.
    python3 tools/make_sounds.py
결과: MarvelChampionsPC/Assets/Sounds/*.wav  (44.1kHz / 16bit / mono)
"""
import os
import struct
import wave

import numpy as np

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "MarvelChampionsPC", "Assets", "Sounds")


def env(n, attack=0.005, decay=0.25, sustain=0.0, release=0.05, curve=2.0):
    """간단한 ADSR 엔벨로프(초 단위)."""
    a = max(1, int(attack * SR))
    d = max(1, int(decay * SR))
    r = max(1, int(release * SR))
    s = max(0, n - a - d - r)
    parts = []
    if a:
        parts.append(np.linspace(0, 1, a) ** 0.6)
    if d:
        parts.append(sustain + (1 - sustain) * np.exp(-np.linspace(0, 1, d) * curve * 3))
    if s:
        parts.append(np.full(s, sustain))
    if r:
        parts.append(np.linspace(sustain, 0, r) ** 0.8)
    e = np.concatenate(parts)
    if len(e) < n:
        e = np.pad(e, (0, n - len(e)))
    return e[:n]


def decay_env(n, k=8.0):
    return np.exp(-np.linspace(0, 1, n) * k)


def tone(freq, dur, kind="sine", amp=0.5, sweep_to=None, vib=0.0):
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = np.full(n, float(freq))
    if sweep_to is not None:
        f = np.linspace(freq, sweep_to, n)
    if vib > 0:
        f = f * (1 + vib * np.sin(2 * np.pi * 6 * t))
    phase = 2 * np.pi * np.cumsum(f) / SR
    if kind == "sine":
        w = np.sin(phase)
    elif kind == "tri":
        w = 2 * np.abs(2 * ((phase / (2 * np.pi)) % 1.0) - 1) - 1
    elif kind == "saw":
        w = 2 * ((phase / (2 * np.pi)) % 1.0) - 1
    elif kind == "square":
        w = np.sign(np.sin(phase))
    else:
        w = np.sin(phase)
    return w * amp


def noise(dur, amp=0.5, lowpass=0.0):
    n = int(dur * SR)
    w = np.random.uniform(-1, 1, n) * amp
    if lowpass > 0:
        # 단순 1차 IIR 로우패스
        alpha = np.exp(-2 * np.pi * lowpass / SR)
        out = np.zeros(n)
        prev = 0.0
        for i in range(n):
            prev = (1 - alpha) * w[i] + alpha * prev
            out[i] = prev
        w = out * (1 + lowpass / 2000.0)
    return w


def reverb(x, taps=((0.045, 0.35), (0.09, 0.22), (0.15, 0.14), (0.24, 0.08))):
    n = len(x)
    out = x.copy()
    for delay, gain in taps:
        d = int(delay * SR)
        if d < n:
            out[d:] += x[: n - d] * gain
    return out


def soft_clip(x, ceiling=0.98):
    return np.tanh(x / ceiling) * ceiling


def norm(x, peak=0.9):
    """최대 진폭을 일정하게 맞춘다(체감 음량 통일)."""
    m = np.max(np.abs(x)) or 1.0
    return x / m * peak


def save(name, data):
    os.makedirs(OUT, exist_ok=True)
    data = np.asarray(data, dtype=np.float64)
    peak = np.max(np.abs(data)) or 1.0
    if peak > 0.98:
        data = data / peak * 0.98
    pcm = np.clip(data, -1, 1)
    pcm = (pcm * 32767).astype("<i2")
    path = os.path.join(OUT, name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())
    print("wrote", path, len(pcm) / SR, "s")


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[: len(p)] += p
    return out


def pad(x, dur):
    n = int(dur * SR)
    if len(x) >= n:
        return x[:n]
    return np.pad(x, (0, n - len(x)))


# ────────────────────────────────────────── 효과음

def bp_noise(dur, amp=0.5, lo=300.0, hi=6000.0):
    """대역 제한 노이즈(FFT 마스킹) — 찰진 타격음의 몸통."""
    n = int(dur * SR)
    w = np.random.uniform(-1, 1, n)
    spec = np.fft.rfft(w)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    mask = np.ones_like(freqs)
    mask[freqs < lo] = 0.0
    mask[freqs > hi] = 0.0
    # 가장자리는 부드럽게
    edge = (freqs >= lo) & (freqs < lo * 1.6)
    mask[edge] *= np.linspace(0.0, 1.0, edge.sum())
    edge2 = (freqs > hi * 0.7) & (freqs <= hi)
    mask[edge2] *= np.linspace(1.0, 0.0, edge2.sum())
    out = np.fft.irfft(spec * mask, n)
    peak = np.max(np.abs(out)) or 1.0
    return out / peak * amp


def punch(dur, f0, f1, amp=0.8, k=7.0):
    """아주 짧게 떨어지는 저역 타격(주먹이 들어가는 느낌)."""
    n = int(dur * SR)
    body = tone(f0, dur, amp=amp, sweep_to=f1) * decay_env(n, k)
    # 살짝 비틀어진 2배음으로 '찰진' 배색
    body += tone(f0 * 2.02, dur, amp=amp * 0.32, sweep_to=f1 * 1.9) * decay_env(n, k * 1.5)
    return body


def hit_light():
    """짧고 날카로운 타격 — 손바닥이 스치는 소리."""
    d = 0.22
    n = int(d * SR)
    slap = bp_noise(0.05, 0.75, 900, 9000) * decay_env(int(0.05 * SR), 22)
    body = punch(0.14, 190, 74, 0.62, 15) * pad(np.ones(1), 0.14)
    thump = tone(72, 0.16, amp=0.35, sweep_to=48) * decay_env(int(0.16 * SR), 16)
    x = mix(slap, body, thump)
    return pad(norm(soft_clip(x * 1.15), 0.88), d)


def hit_heavy():
    """묵직하고 찰진 강타 — 저역 펀치 + 크런치 + 짧은 잔향."""
    d = 0.78
    n = int(d * SR)
    sub = tone(96, d, amp=0.85, sweep_to=33) * decay_env(n, 4.6)
    body = punch(0.34, 230, 70, 0.6, 9)
    crack = bp_noise(0.16, 0.62, 700, 5200) * decay_env(int(0.16 * SR), 13)
    debris = bp_noise(0.5, 0.22, 1600, 9000) * decay_env(int(0.5 * SR), 6)
    click = bp_noise(0.012, 0.5, 2500, 12000) * decay_env(int(0.012 * SR), 30)
    x = mix(sub, body, crack, debris, click)
    x = reverb(x, ((0.055, 0.30), (0.12, 0.18), (0.22, 0.09)))
    return pad(norm(soft_clip(x * 1.25), 0.95), d)


def deny():
    """지금 폼에서는 쓸 수 없다 — 낮게 떨어지는 두 음."""
    d = 0.34
    n = int(d * SR)
    a = tone(300, 0.16, kind="square", amp=0.16, sweep_to=190) * decay_env(int(0.16 * SR), 9)
    b = tone(210, 0.2, kind="square", amp=0.14, sweep_to=130) * decay_env(int(0.2 * SR), 8)
    thud = tone(90, 0.18, amp=0.18, sweep_to=60) * decay_env(int(0.18 * SR), 14)
    x = np.zeros(n)
    x[: len(a)] += a
    off = int(0.11 * SR)
    x[off : off + len(b)] += b[: n - off]
    x[: len(thud)] += thud
    return pad(norm(soft_clip(x * 1.1), 0.72), d)


def card_play():
    d = 0.18
    n = int(d * SR)
    whoosh = noise(d, 0.45, lowpass=5200)
    e = np.concatenate([np.linspace(0, 1, n // 3) ** 1.5, np.linspace(1, 0, n - n // 3) ** 2])
    air = tone(900, d, kind="sine", amp=0.12, sweep_to=2200) * e
    return pad(mix(whoosh * e * 0.6, air), d)


def card_slam():
    """카드를 탁자에 내려놓는 쾅 — 단단한 판 울림."""
    d = 0.5
    n = int(d * SR)
    sub = tone(58, d, amp=0.8, sweep_to=30) * decay_env(n, 5.5)
    table = bp_noise(0.09, 0.55, 400, 4200) * decay_env(int(0.09 * SR), 18)
    slap = bp_noise(0.03, 0.7, 1800, 12000) * decay_env(int(0.03 * SR), 26)
    ring = tone(196, 0.3, amp=0.12) * decay_env(int(0.3 * SR), 12)
    x = mix(sub, table, slap, ring)
    return pad(norm(soft_clip(reverb(x, ((0.045, 0.26), (0.1, 0.13))) * 1.2), 0.92), d)


def thwart():
    d = 0.34
    n = int(d * SR)
    shimmer = tone(1400, d, amp=0.22, sweep_to=2600, vib=0.02) * decay_env(n, 7)
    air = noise(d, 0.18, lowpass=7000) * decay_env(n, 9)
    return pad(mix(shimmer, air), d)


def heal():
    d = 0.6
    n = int(d * SR)
    a = tone(880, d, amp=0.22) * decay_env(n, 7)
    b = tone(1320, d, amp=0.16) * decay_env(n, 8)
    c = tone(1760, d, amp=0.08) * decay_env(n, 10)
    return pad(reverb(mix(a, b, c), ((0.07, 0.2), (0.14, 0.1))), d)


def draw():
    d = 0.08
    n = int(d * SR)
    tick = noise(0.02, 0.5, lowpass=9000) * decay_env(int(0.02 * SR), 22)
    blip = tone(1500, d, amp=0.18, sweep_to=900) * decay_env(n, 14)
    return pad(mix(tick, blip), d)


def bad():
    d = 0.34
    n = int(d * SR)
    a = tone(220, d, kind="tri", amp=0.3, sweep_to=110) * decay_env(n, 5)
    b = tone(233, d, kind="sine", amp=0.2, sweep_to=116) * decay_env(n, 6)
    return pad(mix(a, b), d)


def win():
    d = 1.6
    notes = [(523.25, 0.0, 0.28), (659.25, 0.13, 0.28), (783.99, 0.26, 0.30), (1046.5, 0.40, 0.95)]
    out = np.zeros(int(d * SR))
    for i, (f, start, dur) in enumerate(notes):
        n = int(dur * SR)
        v = (tone(f, dur, amp=0.34) + tone(f * 2, dur, amp=0.12) + tone(f * 3, dur, amp=0.05))
        v = v * env(n, attack=0.01, decay=0.18, sustain=0.5, release=0.22, curve=1.5)
        s = int(start * SR)
        out[s : s + len(v)] += v[: len(out) - s]
    return pad(reverb(out, ((0.08, 0.3), (0.16, 0.18), (0.29, 0.1))), d)


def lose():
    d = 1.4
    notes = [(349.23, 0.0, 0.5), (293.66, 0.22, 0.5), (220.0, 0.46, 1.0)]
    out = np.zeros(int(d * SR))
    for f, start, dur in notes:
        n = int(dur * SR)
        v = (tone(f, dur, kind="tri", amp=0.3) + tone(f * 0.5, dur, amp=0.18)) * env(
            n, attack=0.02, decay=0.3, sustain=0.35, release=0.3, curve=1.6
        )
        s = int(start * SR)
        out[s : s + len(v)] += v[: len(out) - s]
    return pad(reverb(out, ((0.1, 0.25), (0.21, 0.14))), d)


def phase_slam():
    """빌런 다음 단계로 넘어갈 때의 콰앙 — 아주 낮은 폭음 + 금속 울림 + 파편."""
    d = 1.5
    n = int(d * SR)
    sub = tone(74, d, amp=0.95, sweep_to=26) * decay_env(n, 3.2)
    boom = punch(0.5, 150, 42, 0.85, 6)
    crack = bp_noise(0.22, 0.7, 500, 6000) * decay_env(int(0.22 * SR), 11)
    debris = bp_noise(0.9, 0.26, 1200, 9000) * decay_env(int(0.9 * SR), 4.5)
    strike = bp_noise(0.02, 0.6, 2200, 13000) * decay_env(int(0.02 * SR), 28)
    ring = tone(118, 1.2, amp=0.22) * decay_env(int(1.2 * SR), 5.5)
    ring2 = tone(176, 1.0, amp=0.12) * decay_env(int(1.0 * SR), 6.5)
    x = mix(sub, boom, crack, debris, strike, ring, ring2)
    x = reverb(x, ((0.06, 0.34), (0.14, 0.2), (0.26, 0.11), (0.42, 0.05)))
    return pad(norm(soft_clip(x * 1.35), 0.97), d)


def phase():
    d = 0.5
    n = int(d * SR)
    a = tone(659.25, d, amp=0.22) * decay_env(n, 8)
    b = tone(987.77, d, amp=0.14) * decay_env(n, 10)
    return pad(reverb(mix(a, b), ((0.09, 0.2),)), d)


def transform():
    d = 0.8
    n = int(d * SR)
    sweep = tone(260, d, kind="saw", amp=0.18, sweep_to=1300, vib=0.01) * env(n, 0.05, 0.3, 0.5, 0.3)
    shine = tone(1600, d, amp=0.12, sweep_to=3200) * decay_env(n, 4)
    air = noise(d, 0.22, lowpass=6000) * decay_env(n, 6)
    return pad(soft_clip(reverb(mix(sweep, shine, air), ((0.07, 0.22), (0.15, 0.12))) * 1.05), d)


def reveal():
    d = 0.5
    n = int(d * SR)
    whoosh = noise(d, 0.35, lowpass=4500) * np.concatenate([np.linspace(0, 1, n // 2), np.linspace(1, 0, n - n // 2)]) ** 2
    ping = tone(1046.5, 0.3, amp=0.2) * decay_env(int(0.3 * SR), 8)
    return pad(reverb(mix(whoosh * 0.8, ping), ((0.08, 0.18),)), d)


def click():
    d = 0.05
    n = int(d * SR)
    tick = noise(0.02, 0.35, lowpass=8000) * decay_env(int(0.02 * SR), 20)
    body = tone(1200, d, amp=0.08) * decay_env(n, 25)
    return pad(mix(tick, body), d)


if __name__ == "__main__":
    np.random.seed(7)
    save("hit_light.wav", hit_light())
    save("hit_heavy.wav", hit_heavy())
    save("card_play.wav", card_play())
    save("card_slam.wav", card_slam())
    save("thwart.wav", thwart())
    save("heal.wav", heal())
    save("draw.wav", draw())
    save("bad.wav", bad())
    save("win.wav", win())
    save("lose.wav", lose())
    save("phase.wav", phase())
    save("transform.wav", transform())
    save("reveal.wav", reveal())
    save("click.wav", click())
    save("deny.wav", deny())
    save("phase_slam.wav", phase_slam())
