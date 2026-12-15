# Aphae

[![tests](https://github.com/rsanandres/aphae/actions/workflows/ci.yml/badge.svg)](https://github.com/rsanandres/aphae/actions/workflows/ci.yml)
[![release](https://img.shields.io/github/v/release/rsanandres/aphae?include_prereleases&label=download)](https://github.com/rsanandres/aphae/releases/latest)
[![godot](https://img.shields.io/badge/godot-4.6-478cbf?logo=godotengine&logoColor=white)](https://godotengine.org)
[![play](https://img.shields.io/badge/%E2%96%B6%20PLAY%20IN%20BROWSER-no%20install-2ea043?style=for-the-badge)](https://rsanandres.github.io/aphae/)

[![The Godot version of Aphae running. Click to play it in your browser.](docs/demo.gif)](https://rsanandres.github.io/aphae/)

Aphae is a small reality show set in an office. The characters decide what to do and who to talk to. You're the producer: you can make suggestions and spread rumours, but you can't control anyone directly.

## Play it

- [Play in your browser](https://rsanandres.github.io/aphae/). This is the newest build.
- [Download for Windows or Linux](https://github.com/rsanandres/aphae/releases/latest). Unzip it and run it. There is no Mac download, so use the browser there.

Both are the 2D version, made in Godot. I'm also rebuilding the game in 3D in Unity, and [that part is below](#the-unity-version).

## What you can do

- Suggest that someone take a break, get coffee, work or mingle. They can say no, and disagreeable people often do.
- Ask a character a question, or plant a rumour about one of their coworkers.
- Watch the confessionals, where characters react to whatever just happened. About a third of them arrive with a secret. They deny it in the office and may admit it on camera.
- Look for the mole. Sometimes one of the cast is sabotaging the others. You can call a house meeting to vote someone out, but the cast votes on what they know, and they can get it wrong.
- Earn Influence when an episode ends, then spend it on furniture and interventions such as a leaked memo.
- Right-click and pick "Shrink to Desktop Pet" in the desktop build to keep the office in a small window on top of your work. It keeps running while you work and lists what you missed.

Characters also have goals, date, hold grudges, get old and die.

## Controls

| Key | Action |
|-----|--------|
| Click a character | Follow and inspect them |
| Scroll / middle-drag | Zoom / pan |
| Right-click | Menu |
| Space | Pause |
| 1 / 2 / 3 | Speed |
| P | Producer panel |
| B | Catalog, where you spend Influence |
| Tab | God mode: place furniture, add or remove characters |
| X | Jump to the latest drama |
| L | Log. The You tab shows what your meddling caused |
| R | Relationships |
| C | Past confessionals |
| E | Episode recap, which you can export as Markdown |
| F5 / F9 | Save / load |
| F12 | Screenshot |
| Esc | Close the open panel |

## The Unity version

This one is early and has no download yet.

![The Studio set in the Unity version: five characters around two desks, a blue couch, a coffee counter and a red confession booth with an On Air sign](unity/docs/screenshots/studio.jpg)

![Close-up of Alice in the red booth chair, with a caption of what Alice is confessing](unity/docs/screenshots/confession.jpg)

What works: five characters live in the Studio, talk, and remember how they were treated. Click one to see why they made their last few choices. They pass secrets around and confess in the booth, and you can cut to a close-up when they do.

What is rough: you can only watch. The producer tools, goals, events, episodes, saves and Ollama support are not in it yet. People crowd around the booth and speech bubbles cover each other. The people are stand-ins for an animal cast that can't move yet, which is why Alice confesses to ghost problems.

You can look around these sets, but nobody lives in them yet. There is also a Story room.

| Velvet | Arcade | Pool |
|:--:|:--:|:--:|
| ![The Velvet set: a frog sings on a small stage, a cat stands behind the bar, a bird in dark glasses sits at the bar, a ghost stands at a small table and a banana sits across from it](unity/docs/screenshots/velvet.jpg) | ![The Arcade set: six arcade cabinets, an air hockey table, a dance floor and a purple couch, with no characters](unity/docs/screenshots/arcade.jpg) | ![The Pool set: a pool with two swim rings, two sun loungers, an umbrella and string lights, with no characters](unity/docs/screenshots/pool.jpg) |

To try it, open `unity/` in Unity 6000.3.29f1, open `Assets/Scenes/Office.unity` and press Play. The controls are in [unity/README.md](unity/README.md).

## Run the Godot version from source

You need [Godot 4.6](https://godotengine.org/download).

```bash
git clone https://github.com/rsanandres/aphae.git
cd aphae
godot --path .   # add --editor to open the editor
```

### Ollama (optional)

Without a language model, characters follow written rules and pick from prewritten lines. If you run [Ollama](https://ollama.com), a model on your own computer makes their decisions and writes what they say.

```bash
ollama pull gemma3:4b
```

The desktop game looks for Ollama at `localhost:11434` and uses it if it's there. You can change the address under AI Backend in Settings. To use a different model, edit `ollama_model` in the game's `settings.cfg`.

## Tests

```bash
# Godot: the test suite, then a longer simulation run
GODOT=/path/to/godot bash tools/run_tests.sh
GODOT=/path/to/godot bash tools/run_soak.sh

# Unity: the simulation tests, which need .NET 10 but not Unity
dotnet test unity/CoreTests/Aphae.Tests
```

The Unity Edit Mode and Play Mode tests run from the Test Runner window in the editor.

[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) explains how the Godot code fits together. [PLAN.md](PLAN.md) has the design decisions and the mistakes so far.

## License

All rights reserved. A personal project by [@rsanandres](https://github.com/rsanandres).
