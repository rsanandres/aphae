#!/usr/bin/env python3
"""Batch-grow the dialogue pools with a local model (the voice pipeline's
write side). Run this on a machine with Ollama up; CI never calls it.

    python3 tools/generate_dialogue.py --lint
    python3 tools/generate_dialogue.py --domain confessional --per-bucket 10
    python3 tools/generate_dialogue.py --domain conversation --url http://127.0.0.1:11500 --model gemma3:latest

Reads resources/dialogue/<domain>.json, and for every kind/bucket asks the
model for new lines in the same register, using the existing lines as
few-shot examples. New lines are validated (known {tokens} only, sane
length), deduplicated case-insensitively, and appended in place -- rerun
until the pools are as deep as you want. Nothing is ever deleted; prune by
hand, taste is the editor.

--lint checks coverage without a model: every expected domain present,
every kind/bucket populated with at least --min-lines base entries (and
at least 1 for specialized buckets), no blank or duplicate entries, and
only domain-allowed tokens used. Exit 1 on holes.
"""

import argparse
import json
import pathlib
import re
import sys
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parent.parent
DIALOGUE_DIR = ROOT / "resources" / "dialogue"

EXPECTED_DOMAINS = ("confessional", "conversation", "secrets", "goals", "quirks")

DOMAIN_TOKENS = {
    "confessional": {"name", "detail", "desc", "desc_cap", "partner", "lost", "enemy"},
    "conversation": {
        "speaker", "listener", "quirk", "goal", "l_quirk",
        "greeting", "time", "deceased", "memory", "emotion",
    },
    "secrets": set(),
    "goals": set(),
    "quirks": set(),
}
KNOWN_TOKENS = set().union(*DOMAIN_TOKENS.values())
TOKEN_RE = re.compile(r"\{([a-z_]+)\}")

BUCKET_VOICE = {
    "base": "any personality",
    "anxious": "an anxious, high-neuroticism worrier",
    "catty": "a blunt, low-agreeableness office cat",
    "bold": "a loud, high-extraversion showboat",
    "even": "a deadpan, mid-range personality",
    "partner": "someone naming their new flame {partner}",
    "lost": "someone mourning a colleague named {lost}",
    "enemy": "someone trash-talking rival group {enemy}",
    "late": "talking late at night when the office is quiet",
    "emotion": "naming how they feel ({emotion}) about {memory}",
    "openness": "a curious, imaginative, high-openness thinker",
    "conscientiousness": "an organized, list-making, high-conscientiousness worker",
    "extraversion": "an outgoing, chatty, high-extraversion socializer",
    "agreeableness": "a warm, conflict-averse, high-agreeableness peacemaker",
    "neuroticism": "an anxious, overthinking, high-neuroticism colleague",
    "tired": "exhausted and running on fumes",
    "hungry": "distractedly hungry and thinking about food",
    "stressed": "overwhelmed and behind on work",
}

KIND_CONTEXT = {
    "secret": "finally admitting a hidden truth to the camera; every line MUST contain {detail} mid-sentence (the secret, phrased like 'is quietly interviewing at a rival company')",
    "farewell": "a departing cast member's last word to the camera",
    "intro": "introducing themselves on day one; lines may use {name}, {desc} (their description, mid-sentence) or {desc_cap}",
    "romance": "reacting to their new office romance",
    "tragedy": "reacting to a colleague's death; subdued, human, no work-speak",
    "rivalry": "their crew is at war with another group",
    "drama": "reacting to general office chaos",
    "confess": "confessing romantic feelings to {listener}",
    "accept": "accepting a romantic confession",
    "reject": "gently turning down a romantic confession",
    "probe": "hinting that they know {listener}'s secret",
    "deflect": "awkwardly changing the subject to hide a secret",
    "memory": "bringing up a recent memory ({memory}) in casual conversation",
    "trait": "making small talk shaped by their dominant personality trait",
    "mourning": "grieving a deceased colleague ({deceased}) in conversation",
    "need": "complaining about a pressing personal need during a chat",
    "romantic": "flirting warmly with a crush or partner",
    "positive": "chatting warmly with a friend at work",
    "negative": "giving curt, chilly replies to a rival at work",
    "neutral": "making casual office small talk with a coworker",
    "solo": "a mid-sentence office secret phrase (e.g. 'is quietly interviewing at a rival company')",
    "goal": "a mid-sentence personal office goal (e.g. 'make a genuine friend in the office')",
    "quirk": "a short lowercase personal habit phrase (e.g. 'talks to plants')",
}


def load(domain: str) -> tuple[pathlib.Path, dict]:
    path = DIALOGUE_DIR / f"{domain}.json"
    return path, json.loads(path.read_text(encoding="utf-8"))


def _slugify(text: str, used_ids: set[str]) -> str:
    words = re.findall(r"[a-z0-9]+", text.lower())
    base = "_".join(words[:3]) if words else "secret"
    candidate = base
    n = 2
    while candidate in used_ids:
        candidate = f"{base}_{n}"
        n += 1
    return candidate


def lint(min_lines: int) -> int:
    problems = []
    present = {p.stem for p in DIALOGUE_DIR.glob("*.json")}
    for domain in EXPECTED_DOMAINS:
        if domain not in present:
            problems.append(f"missing expected domain file: {domain}.json")

    for path in sorted(DIALOGUE_DIR.glob("*.json")):
        domain = path.stem
        allowed = DOMAIN_TOKENS.get(domain, KNOWN_TOKENS)
        try:
            data = json.loads(path.read_text(encoding="utf-8"))
        except json.JSONDecodeError as exc:
            problems.append(f"{path.name}: invalid JSON ({exc})")
            continue
        if not isinstance(data, dict):
            problems.append(f"{path.name}: root must be an object")
            continue

        kinds_found = 0
        for kind, buckets in data.items():
            if kind.startswith("_"):
                continue
            kinds_found += 1
            if not isinstance(buckets, dict) or not buckets:
                problems.append(f"{path.name}/{kind}: not a non-empty object")
                continue
            for bucket, lines in buckets.items():
                if not isinstance(lines, list):
                    problems.append(f"{path.name}/{kind}/{bucket}: not a list")
                    continue
                required = min_lines if bucket == "base" else 1
                if len(lines) < required:
                    problems.append(f"{path.name}/{kind}/{bucket}: {len(lines)} entries, want >= {required}")
                seen_texts: set[str] = set()
                seen_ids: set[str] = set()
                for idx, entry in enumerate(lines):
                    if isinstance(entry, str):
                        text = entry
                    elif isinstance(entry, dict):
                        eid = entry.get("id")
                        text = entry.get("text")
                        if not isinstance(eid, str) or not eid.strip():
                            problems.append(f"{path.name}/{kind}/{bucket}[{idx}]: missing non-empty 'id'")
                            continue
                        if eid in seen_ids:
                            problems.append(f"{path.name}/{kind}/{bucket}[{idx}]: duplicate id {eid!r}")
                        seen_ids.add(eid)
                        if not isinstance(text, str):
                            problems.append(f"{path.name}/{kind}/{bucket}[{idx}]: missing string 'text'")
                            continue
                    else:
                        problems.append(f"{path.name}/{kind}/{bucket}[{idx}]: entry must be string or {{id, text}}")
                        continue
                    if not text.strip():
                        problems.append(f"{path.name}/{kind}/{bucket}[{idx}]: blank text")
                        continue
                    norm = text.strip().lower()
                    if norm in seen_texts:
                        problems.append(f"{path.name}/{kind}/{bucket}[{idx}]: duplicate entry {text!r}")
                    seen_texts.add(norm)
                    bad = set(TOKEN_RE.findall(text)) - allowed
                    if bad:
                        problems.append(f"{path.name}/{kind}/{bucket}: unknown tokens {sorted(bad)} in: {text!r}")
        if kinds_found == 0:
            problems.append(f"{path.name}: no kinds defined")

    for p in problems:
        print("LINT:", p)
    print(f"lint: {'OK' if not problems else f'{len(problems)} problem(s)'}")
    return 1 if problems else 0


def ask_model(url: str, model: str, prompt: str) -> list[str]:
    body = json.dumps({
        "model": model,
        "messages": [{"role": "user", "content": prompt}],
        "stream": False,
        "format": {
            "type": "object",
            "properties": {"lines": {"type": "array", "items": {"type": "string"}}},
            "required": ["lines"],
        },
        "options": {"temperature": 1.0},
    }).encode()
    req = urllib.request.Request(url.rstrip("/") + "/api/chat", body,
                                 {"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=180) as resp:
        data = json.load(resp)
    content = json.loads(data["message"]["content"])
    return [str(l) for l in content.get("lines", [])]


def valid(line: str, existing_tokens: set[str], allowed_tokens: set[str]) -> bool:
    if not (8 <= len(line) <= 140):
        return False
    tokens = set(TOKEN_RE.findall(line))
    if tokens - allowed_tokens:
        return False
    # A generated line may only use tokens the bucket already demonstrates --
    # a {partner} in the drama pool would never fill and never be drawn.
    return tokens <= existing_tokens


def grow(domain: str, url: str, model: str, per_bucket: int) -> None:
    path, data = load(domain)
    allowed_tokens = DOMAIN_TOKENS.get(domain, KNOWN_TOKENS)
    total_added = 0
    for kind, buckets in data.items():
        if kind.startswith("_") or not isinstance(buckets, dict):
            continue
        for bucket, entries in buckets.items():
            if not isinstance(entries, list) or not entries:
                continue
            structured = isinstance(entries[0], dict)
            raw_texts = [str(e["text"]) for e in entries] if structured else [str(e) for e in entries]
            existing_tokens = set()
            for text in raw_texts:
                existing_tokens |= set(TOKEN_RE.findall(text))
            examples = "\n".join(f'- "{t}"' for t in raw_texts)
            prompt = (
                f"You write short in-character entries for an office reality-TV simulation (domain: {domain}).\n"
                f"Situation: {KIND_CONTEXT.get(kind, kind)}.\n"
                f"Voice: {BUCKET_VOICE.get(bucket, bucket)}.\n"
                f"Existing entries (match the register, NEVER duplicate or lightly rephrase them):\n{examples}\n\n"
                f"Tokens in {{braces}} are placeholders filled by the game -- reuse only the tokens "
                f"the examples use, keep them mid-sentence.\n"
                f"Write {per_bucket} NEW entries. Punchy, under 120 characters, no emoji, no stage directions."
            )
            try:
                candidates = ask_model(url, model, prompt)
            except Exception as exc:  # noqa: BLE001 -- report and move on
                print(f"{domain}/{kind}/{bucket}: model call failed ({exc}); skipping")
                continue
            seen = {t.strip().lower() for t in raw_texts}
            used_ids = {str(e["id"]) for e in entries if isinstance(e, dict) and "id" in e}
            added = 0
            for cand in candidates:
                cand = cand.strip().strip('"').strip()
                if not valid(cand, existing_tokens, allowed_tokens) or cand.lower() in seen:
                    continue
                if structured:
                    eid = _slugify(cand, used_ids)
                    used_ids.add(eid)
                    entries.append({"id": eid, "text": cand})
                else:
                    entries.append(cand)
                seen.add(cand.lower())
                added += 1
            total_added += added
            print(f"{domain}/{kind}/{bucket}: +{added} (now {len(entries)})")
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"wrote {path} (+{total_added} lines total)")


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--lint", action="store_true", help="check coverage and tokens, no model needed")
    ap.add_argument("--min-lines", type=int, default=3, help="lint: minimum base-bucket depth")
    ap.add_argument("--domain", default="confessional")
    ap.add_argument("--url", default="http://127.0.0.1:11434", help="Ollama URL")
    ap.add_argument("--model", default="gemma3:4b")
    ap.add_argument("--per-bucket", type=int, default=8, help="new lines to request per bucket")
    args = ap.parse_args()
    if args.lint:
        return lint(args.min_lines)
    grow(args.domain, args.url, args.model, args.per_bucket)
    return lint(args.min_lines)


if __name__ == "__main__":
    sys.exit(main())
