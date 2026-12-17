#!/usr/bin/env python3
"""
Export a recap narration script (src/GW2RaidStats.Server/Narration/recap-<year>.json) to:

  scripts/recap_<year>_narration.txt      readable, one line per slide
  scripts/recap_<year>_narration_tts.txt  for text-to-speech: one line per slide, plain ASCII,
                                          game names spelled out phonetically

Line N is slide N; record it as slide_NN (slide_01 … ) so the recap plays it on the right slide.

Usage: python3 scripts/export_narration.py [year]
"""
import json
import os
import re
import sys

year = sys.argv[1] if len(sys.argv) > 1 else "2026"
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
script = json.load(open(os.path.join(root, "src", "GW2RaidStats.Server", "Narration", f"recap-{year}.json"), encoding="utf-8"))

# How the voice should say names it would otherwise get wrong
PHONETIC = [
    (r"\bTyria\b", "Teer ee uh"),
    (r"\bPrimordus\b", "Pry mor dus"),
    (r"\bKralkatorrik\b", "Krall kuh tor ik"),
    (r"\bJormag\b", "Yor mahg"),
    (r"\bZhaitan\b", "Zhay tahn"),
    (r"\bSoo-Won\b", "Soo Won"),
    (r"\bFraenir\b", "Fray neer"),
    (r"\bSabetha\b", "Suh beth uh"),
    (r"\bQadim\b", "Kah deem"),
    (r"\bDhuum\b", "Doom"),
    (r"\bDecima\b", "Dess ih muh"),
    (r"\bFebe\b", "Fay bay"),
    (r"\bSabir\b", "Sah beer"),
    (r"\bKodan\b", "Koh dan"),
    (r"\bRikka\b", "Rick uh"),
    (r"\bThomin\b", "Tom in"),
    (r"\bMesmer\b", "Mez mer"),
    (r"\bVirtuoso\b", "Vur choo oh so"),
    (r"\bFulgent\b", "Full jent"),
    (r"\bDPS\b", "dee pee ess"),
    (r"\bbreakbar\b", "break bar"),
    (r"\b2026\b", "twenty twenty-six"),
    (r"\b2025\b", "twenty twenty-five"),
]


def spoken(text):
    """The words only: timing cues and emphasis markers removed."""
    text = re.sub(r"\*?\[(long pause|pause|beat)\]\*?", " ", text).replace("*", "")
    return re.sub(r"\s+", " ", text).strip()


def tts(text):
    text = spoken(text)
    for pattern, replacement in PHONETIC:
        text = re.sub(pattern, replacement, text)
    text = re.sub(r"\s*…\s*", ", ", text)      # the TTS drops "…": pause on a comma instead
    text = re.sub(r",\s*,", ",", text)
    text = re.sub(r", ([.?!:;])", r"\1", text)
    text = re.sub(r"^, ", "", text)
    non_ascii = sorted({c for c in text if ord(c) > 127})
    if non_ascii:
        raise SystemExit(f"Non-ASCII characters left for the TTS: {non_ascii} in: {text}")
    return text


lines = [l for l in script["lines"] if l["text"].strip()]
out_dir = os.path.join(root, "scripts")
with open(os.path.join(out_dir, f"recap_{year}_narration.txt"), "w", encoding="utf-8") as f:
    f.write("\n".join(spoken(l["text"]) for l in lines) + "\n")
with open(os.path.join(out_dir, f"recap_{year}_narration_tts.txt"), "w", encoding="ascii") as f:
    f.write("\n".join(tts(l["text"]) for l in lines) + "\n")

for i, l in enumerate(lines, 1):
    print(f"slide_{i:02}  {l['key']}")
print(f"{len(lines)} lines written for {year}")
