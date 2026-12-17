#!/usr/bin/env python3
"""
Import recorded narration: slide_01.wav … slide_NN.wav (one per line of
scripts/recap_<year>_narration_tts.txt, in order) become

  src/GW2RaidStats.Server/Narration/<year>/<slide-key>.m4a   AAC, small enough to ship
  src/GW2RaidStats.Server/Narration/<year>/cues.json          subtitle timings

Subtitles are timed from the audio itself: each line is split into phrases (sentences, long
ones at commas), the pauses in the recording are found, and each phrase starts where the voice
resumes after the pause that best matches it.

Either a full set (one WAV per line of the script) or just the re-recordings: one WAV per
line of scripts/recap_<year>_narration_tts_todo.txt, i.e. the lines with no clip yet. Those are
added alongside the existing clips and cues.

Usage: python3 scripts/import_narration.py <wav folder> [year]
Needs macOS (afconvert).
"""
import array
import json
import os
import re
import subprocess
import sys
import wave

if len(sys.argv) < 2:
    raise SystemExit(__doc__)
wav_dir = sys.argv[1]
year = sys.argv[2] if len(sys.argv) > 2 else "2026"
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
script = json.load(open(os.path.join(root, "src", "GW2RaidStats.Server", "Narration", f"recap-{year}.json"), encoding="utf-8"))
lines = [l for l in script["lines"] if l["text"].strip()]
out_dir = os.path.join(root, "src", "GW2RaidStats.Server", "Narration", year)

FRAME = 0.02          # seconds per loudness frame
MIN_GAP = 0.12        # shortest pause that can separate two phrases


def clip_name(key):
    return re.sub(r"[^a-z0-9]+", "-", key.lower()).strip("-") + ".m4a"


def spoken(text):
    text = re.sub(r"\*?\[(long pause|pause|beat)\]\*?", " ", text).replace("*", "")
    return re.sub(r"\s+", " ", text).strip()


def phrases_of(text):
    """Sentences; a sentence over ~90 characters is split at commas."""
    out = []
    for s in re.findall(r"[^.!?]+[.!?]+[\"')]*|[^.!?]+$", text):
        s = s.strip()
        if not s:
            continue
        if len(s) <= 90:
            out.append(s)
            continue
        chunk = ""
        for part in re.split(r"(?<=[,;:])\s+", s):
            if chunk and len(chunk) + 1 + len(part) > 90:
                out.append(chunk)
                chunk = part
            else:
                chunk = f"{chunk} {part}".strip()
        if chunk:
            out.append(chunk)
    return out or [text]


def weight(p):
    return len(p) + (14 if re.search(r"[.!?][\"')]*$", p) else 6) + 5 * len(re.findall(r"[,…:;]", p))


def pauses(path):
    """(start, end) of every quiet stretch of at least MIN_GAP seconds, and the clip length."""
    with wave.open(path) as w:
        rate, width, channels = w.getframerate(), w.getsampwidth(), w.getnchannels()
        if width != 2:
            raise SystemExit(f"{path}: expected 16-bit audio")
        samples = array.array("h", w.readframes(w.getnframes()))
    if channels > 1:
        samples = samples[::channels]
    step = int(rate * FRAME)
    rms = []
    for i in range(0, len(samples), step):
        frame = samples[i:i + step]
        rms.append((sum(s * s for s in frame) / max(len(frame), 1)) ** 0.5)
    loud = sorted(rms)[int(len(rms) * 0.95)] or 1
    quiet = [r < loud * 0.06 for r in rms]
    gaps, start = [], None
    for i, q in enumerate(quiet + [False]):
        if q and start is None:
            start = i
        elif not q and start is not None:
            if (i - start) * FRAME >= MIN_GAP:
                gaps.append((start * FRAME, i * FRAME))
            start = None
    duration = len(samples) / rate
    # Leading/trailing silence isn't a gap between phrases
    gaps = [g for g in gaps if g[0] > 0.05 and g[1] < duration - 0.05]
    return gaps, duration


def align(phrases, gaps, duration):
    """Pick one pause per phrase boundary, in order, close to where the text says it should be
    and preferring longer pauses (sentence ends). Returns each phrase's start time."""
    n = len(phrases)
    if n == 1:
        return [0.0], 0.0
    weights = [weight(p) for p in phrases]
    total = sum(weights)
    expected, acc = [], 0
    for w in weights[:-1]:
        acc += w
        expected.append(duration * acc / total)
    if len(gaps) < n - 1:
        return [0.0] + expected, None  # not enough pauses: fall back to text-length timing

    INF = float("inf")
    cost = lambda k, g: abs((gaps[g][0] + gaps[g][1]) / 2 - expected[k]) - 1.5 * min(gaps[g][1] - gaps[g][0], 0.8)
    # best[k][g]: cheapest way to place boundaries 0..k with boundary k at gap g
    best = [[INF] * len(gaps) for _ in range(n - 1)]
    back = [[-1] * len(gaps) for _ in range(n - 1)]
    for g in range(len(gaps)):
        best[0][g] = cost(0, g)
    for k in range(1, n - 1):
        run, arg = INF, -1
        for g in range(len(gaps)):
            if g - 1 >= 0 and best[k - 1][g - 1] < run:
                run, arg = best[k - 1][g - 1], g - 1
            if run < INF:
                best[k][g] = run + cost(k, g)
                back[k][g] = arg
    g = min(range(len(gaps)), key=lambda j: best[n - 2][j])
    chosen = []
    for k in range(n - 2, -1, -1):
        chosen.append(g)
        g = back[k][g]
    chosen.reverse()
    starts = [0.0] + [max(0.0, gaps[c][1] - 0.05) for c in chosen]
    drift = max(abs((gaps[c][0] + gaps[c][1]) / 2 - e) for c, e in zip(chosen, expected))
    return starts, drift


wavs = sorted(f for f in os.listdir(wav_dir) if re.fullmatch(r"slide_\d+\.wav", f))
todo = [l for l in lines if not os.path.exists(os.path.join(out_dir, clip_name(l["key"])))]
cues_path = os.path.join(out_dir, "cues.json")
partial = len(wavs) != len(lines)
if partial and len(wavs) != len(todo):
    raise SystemExit(f"{len(wavs)} WAVs in {wav_dir}, but the script has {len(lines)} lines "
                     f"and {len(todo)} still need recording")
if partial:
    print(f"Importing {len(todo)} re-recorded lines (slide_01 = first line of the todo list)\n")

os.makedirs(out_dir, exist_ok=True)
cues = json.load(open(cues_path, encoding="utf-8")) if partial and os.path.exists(cues_path) else {}
warnings = []
for i, line in enumerate(todo if partial else lines, 1):
    wav = os.path.join(wav_dir, f"slide_{i:02}.wav")
    if not os.path.exists(wav):
        raise SystemExit(f"missing {wav}")
    subprocess.check_call(["afconvert", "-f", "m4af", "-d", "aac", "-b", "48000", wav,
                           os.path.join(out_dir, clip_name(line["key"]))])
    text = spoken(line["text"])
    phrases = phrases_of(text)
    gaps, duration = pauses(wav)
    starts, drift = align(phrases, gaps, duration)
    cues[line["key"]] = [{"t": round(t, 2), "text": p} for t, p in zip(starts, phrases)]
    rate = len(text) / duration
    note = ""
    if drift is None:
        note = "  (too few pauses: timed by text length)"
    elif drift > 1.5:
        note = f"  (a pause {drift:.1f}s from where the text expects it: check)"
    if note:
        warnings.append(f"slide_{i:02} {line['key']}{note}")
    print(f"slide_{i:02}  {duration:5.1f}s  {rate:4.1f} chars/s  {len(phrases)} phrases  {clip_name(line['key'])}{note}")

# Drop clips for lines that no longer exist
keep = {clip_name(l["key"]) for l in lines}
for f in os.listdir(out_dir):
    if f.endswith(".m4a") and f not in keep:
        os.remove(os.path.join(out_dir, f))

# Drop cues for lines that no longer exist, and keep them in script order
cues = {l["key"]: cues[l["key"]] for l in lines if l["key"] in cues}
with open(cues_path, "w", encoding="utf-8") as f:
    json.dump(cues, f, ensure_ascii=False, indent=1)
print(f"\n{len(todo) if partial else len(lines)} clips imported for {year}" + (f"; {len(warnings)} to check:" if warnings else "."))
for w in warnings:
    print("  " + w)
