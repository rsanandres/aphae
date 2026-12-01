#!/usr/bin/env python3
"""Extract the heuristic dialogue pools from the Godot conversation script.

Reads scenes/conversations/conversation_instance.gd and writes
unity/Assets/Aphae/Resources/Data/dialogue.json, so the Unity port speaks
the same lines without a hand-copied table. Re-run after editing the pools:

    python3 unity/Tools/extract_dialogue.py
"""
import json
import re
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SOURCE = REPO / "scenes" / "conversations" / "conversation_instance.gd"
TARGET = REPO / "unity" / "Assets" / "Aphae" / "Resources" / "Data" / "dialogue.json"

STRING = re.compile(r'"((?:[^"\\]|\\.)*)"')


def unescape(text: str) -> str:
    return text.replace('\\"', '"').replace("\\\\", "\\")


def function_body(source: str, name: str) -> str:
    start = source.index(f"func {name}(")
    end = source.find("\nfunc ", start + 1)
    return source[start:end if end != -1 else len(source)]


def pool_strings(block: str) -> list:
    """The string literals of the first `[...]` array in a block, one per line."""
    lines = []
    inside = False
    for line in block.splitlines():
        stripped = line.strip()
        if not inside:
            if stripped.endswith("= ["):
                inside = True
            continue
        if stripped.startswith("]"):
            break
        match = STRING.search(stripped)
        if match:
            text = unescape(match.group(1))
            # `"... %s ..." % l_name` names the listener.
            if "% l_name" in stripped:
                text = text.replace("%s", "{listener}")
            lines.append(text)
    return lines


def main() -> None:
    source = SOURCE.read_text(encoding="utf-8")
    data = {}
    for key in ("tired", "hungry", "stressed", "positive", "negative", "neutral"):
        data[key] = pool_strings(function_body(source, f"_get_{key}_lines"))

    neutral = function_body(source, "_get_neutral_lines")
    data["neutral_late"] = [unescape(m.group(1)) for m in re.finditer(r'pool\.append\("((?:[^"\\]|\\.)*)"\)', neutral)]

    traits = function_body(source, "_personality_driven_line")
    for trait in ("openness", "conscientiousness", "extraversion", "agreeableness", "neuroticism"):
        start = traits.index(f'\t\t"{trait}":')
        data[f"trait_{trait}"] = pool_strings(traits[start:])

    for key, lines in data.items():
        if not lines:
            raise SystemExit(f"no lines found for '{key}': has the Godot script changed shape?")
    TARGET.parent.mkdir(parents=True, exist_ok=True)
    TARGET.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(", ".join(f"{key}: {len(lines)}" for key, lines in data.items()))


if __name__ == "__main__":
    main()
