#!/usr/bin/env python3
"""Copy the heuristic dialogue pools the Unity port speaks from the Godot data.

Reads resources/dialogue/conversation.json and writes
unity/Assets/Aphae/Resources/Data/dialogue.json. Re-run after editing the
conversation pools:

    python3 unity/Tools/extract_dialogue.py

With --check it writes nothing and exits 1 if the two have drifted apart
(CI runs this).
"""
import argparse
import json
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SOURCE = REPO / "resources" / "dialogue" / "conversation.json"
TARGET = REPO / "unity" / "Assets" / "Aphae" / "Resources" / "Data" / "dialogue.json"

# Pool name in the port (DialogueLines.Data) -> kind and bucket in the Godot
# file. The kinds missing here are the ones the port does not speak yet:
# confessions, secrets, memories, mourning and romance.
POOLS = {
    "tired": ("need", "tired"),
    "hungry": ("need", "hungry"),
    "stressed": ("need", "stressed"),
    "positive": ("positive", "base"),
    "negative": ("negative", "base"),
    "neutral": ("neutral", "base"),
    "neutral_late": ("neutral", "late"),
    "trait_openness": ("trait", "openness"),
    "trait_conscientiousness": ("trait", "conscientiousness"),
    "trait_extraversion": ("trait", "extraversion"),
    "trait_agreeableness": ("trait", "agreeableness"),
    "trait_neuroticism": ("trait", "neuroticism"),
}


def extract() -> dict:
    source = json.loads(SOURCE.read_text(encoding="utf-8"))
    data = {}
    for name, (kind, bucket) in POOLS.items():
        lines = source.get(kind, {}).get(bucket)
        if not isinstance(lines, list) or not lines or not all(isinstance(line, str) for line in lines):
            raise SystemExit(f"expected a list of lines at {kind}/{bucket} in {SOURCE.relative_to(REPO)}: has its shape changed?")
        data[name] = lines
    return data


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--check", action="store_true", help="write nothing; exit 1 if the Unity file is out of date")
    args = parser.parse_args()

    data = extract()
    text = json.dumps(data, indent=2, ensure_ascii=False) + "\n"
    if args.check:
        if not TARGET.exists() or TARGET.read_text(encoding="utf-8") != text:
            sys.exit(f"{TARGET.relative_to(REPO)} does not match {SOURCE.relative_to(REPO)}.\n"
                     "Run: python3 unity/Tools/extract_dialogue.py")
        print("dialogue.json is up to date")
        return
    TARGET.write_text(text, encoding="utf-8")
    print(", ".join(f"{name}: {len(lines)}" for name, lines in data.items()))


if __name__ == "__main__":
    main()
