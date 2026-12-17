#!/usr/bin/env python3
"""
Export a recap narration script (src/GW2RaidStats.Server/Narration/recap-<year>.json) to:

  scripts/recap_<year>_narration.txt      readable, one line per slide
  scripts/recap_<year>_narration_tts.txt  for text-to-speech: one line per slide, plain ASCII,
                                          game names spelled out phonetically
  scripts/recap_<year>_narration_tts_todo.txt  only the lines that have no recorded clip yet

Recorded clips live in src/GW2RaidStats.Server/Narration/<year>/ and are named after the
slide's key (e.g. award-croc-snack.m4a); the list printed at the end says which file each line
needs and which are missing. Convert WAVs with:
  afconvert -f m4af -d aac -b 48000 in.wav out.m4a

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
    (r"\bTyria\b", "Teereeuh"),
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

def clip_name(key):
    return re.sub(r"[^a-z0-9]+", "-", key.lower()).strip("-") + ".m4a"


audio_dir = os.path.join(root, "src", "GW2RaidStats.Server", "Narration", year)
todo = [l for l in lines if not os.path.exists(os.path.join(audio_dir, clip_name(l["key"])))]
with open(os.path.join(out_dir, f"recap_{year}_narration_tts_todo.txt"), "w", encoding="ascii") as f:
    f.write("\n".join(tts(l["text"]) for l in todo) + ("\n" if todo else ""))

for i, l in enumerate(lines, 1):
    missing = "  <-- needs recording" if l in todo else ""
    print(f"{i:2}  {clip_name(l['key']):38} {l['key']}{missing}")
print(f"{len(lines)} lines written for {year}; {len(todo)} still need recording"
      + (f" (scripts/recap_{year}_narration_tts_todo.txt, in this order)" if todo else ""))
