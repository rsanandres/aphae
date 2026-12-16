# Aphae

[![tests](https://github.com/rsanandres/aphae/actions/workflows/ci.yml/badge.svg)](https://github.com/rsanandres/aphae/actions/workflows/ci.yml)
[![release](https://img.shields.io/github/v/release/rsanandres/aphae?include_prereleases&label=download)](https://github.com/rsanandres/aphae/releases)
[![godot](https://img.shields.io/badge/godot-4.6-478cbf?logo=godotengine&logoColor=white)](https://godotengine.org)
[![play](https://img.shields.io/badge/%E2%96%B6%20PLAY%20IN%20BROWSER-no%20install-2ea043?style=for-the-badge)](https://rsanandres.github.io/aphae/)

[![The Godot version of Aphae running. Click to play it in your browser.](docs/demo.gif)](https://rsanandres.github.io/aphae/)

Aphae is a small reality show set in an office. The characters decide what to do and who to talk to. You're the producer: you can make suggestions and spread rumours, but you can't control anyone directly.

## Play it

- [Play in your browser](https://rsanandres.github.io/aphae/). This is the newest 2D build.
- [Download for Windows or Linux](https://github.com/rsanandres/aphae/releases/tag/v0.2.0). Unzip and run. On a Mac, use the browser.

Both are the 2D version, made in Godot. I'm also [rebuilding it in 3D in Unity](#the-unity-version).

## What you can do

- Suggest that someone take a break, get coffee, work or mingle. They can say no, and disagreeable people often do.
- Ask a character a question, or plant a rumour about a coworker.
- Watch the confessionals, where characters react to whatever just happened. About a third of them arrive with a secret. They deny it in the office but may admit it on camera.
- Look for the mole. Sometimes one of the cast is sabotaging the others. You can call a house meeting to vote someone out, but the cast votes on what they know and can get it wrong.
- Earn Influence when an episode ends, then spend it on furniture and interventions such as a leaked memo.
- Right-click and pick "Shrink to Desktop Pet" in the desktop build to keep the office in a small window on top of your work. It lists what you missed when you come back.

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
| Tab | Place furniture, which costs Influence |
| X | Jump to the latest drama |
| L | Log. The You tab shows what your meddling caused |
| R | Relationships |
| C | Past confessionals |
| E | Episode recap, with Markdown export |
| F5 / F9 | Save / load |
| F12 | Screenshot |
| Esc | Close the open panel, except the log and character details |

## The Unity version

This one is early. [Download it for Mac](https://github.com/rsanandres/aphae/releases/tag/v0.3.0) and play one episode, about 17 minutes. The Arcade, the Pool, the Story room and the new cast aren't in the v0.3.0 download yet and come with the next one. The app isn't signed, so macOS will block it the first time. Open System Settings > Privacy & Security and click Open Anyway. Windows is upcoming.

![The Studio: five characters, two desks, a blue couch, a coffee counter and a red confession booth](unity/docs/screenshots/studio.jpg)

![Close-up of Alice confessing in the red booth chair, with a caption](unity/docs/screenshots/confession.jpg)

Five characters live in the Studio. They talk, remember how they were treated, pass secrets around and confess in the booth. Click one to follow them and read why they made their last few choices, or cut to a close-up during a confession. You can also pause, move the camera and switch the set between Night and Paper. After the episode, press O for Velvet, a piano bar where the same five sing, play the piano and drink at the bar, and O again for an older test office where you can move the furniture.

| The panel you get by clicking Dave | The Studio in Paper |
|:--:|:--:|
| ![Dave selected in the Studio. The panel shows need bars and a Why list, with the line "Friendlier with Alice: she trusted me with a secret this morning"](unity/docs/screenshots/info-panel.jpg) | ![The whole Studio against a light cream background, with Alice and Emma at the desks](unity/docs/screenshots/studio-paper.jpg) |

![The choice card at 15:00, asking what happens to Alice's tape, with three options: Air the tape, Bury it and Warn Alice](unity/docs/screenshots/choice.jpg)

You're the producer for one day, which takes about 17 minutes. Someone tells the booth a secret, and at 15:00 you choose: air the tape, bury it or warn them. You also get two smaller moves to use at any point in the day, like asking two people to sit together or starting a rumour. There are four endings. Suggestions, interviews, goals, life events, saves and Ollama support are still missing. The people are stand-ins for an animal cast that can't move yet, which is why Alice confesses to ghost problems.

Press O to go round the places you can play in: the Studio, Velvet, the Arcade, the Pool, the Story room and the test office. In the Arcade the five play the cabinets, meet at the air hockey table, dance, sit on the sofa and confess in the photo booth. At the Pool they float in the swim rings, splash each other, dip their feet, lie on the loungers and confess in the changing cabin. In the Story room they pitch ideas at the round table, move each other's cards on the wall, write or get stuck at the two desks and confess in a small booth. The day with a choice at 15:00 is only in the Studio.

G takes you around the sets as they were first drawn. There the animals in Velvet are only posed, and nobody lives in the others.

| Velvet | Arcade | Pool |
|:--:|:--:|:--:|
| ![A bar with a frog singing on stage, a cat, a bird, a ghost and a banana](unity/docs/screenshots/velvet.jpg) | ![The Arcade: a ghost and a frog at the air hockey table, a cat on the dance floor, and a banana and a bird on the sofa](unity/docs/screenshots/arcade.jpg) | ![The Pool: a ghost and a frog in the swim rings, a banana with its feet in the water, a cat on a lounger and a bird at the little table](unity/docs/screenshots/pool.jpg) |

![The Story room: five characters round a table under a wall of cards, with two desks, a coffee counter and a blue couch](unity/docs/screenshots/story-room.jpg)

To run it from the source, open `unity/` in Unity 6000.3.29f1, load `Assets/Scenes/Office.unity` and press Play. Controls are in [unity/README.md](unity/README.md).

## Run the Godot version from source

You need [Godot 4.6](https://godotengine.org/download).

```bash
git clone https://github.com/rsanandres/aphae.git
cd aphae
godot --path .   # add --editor to open the editor
```

### Ollama (optional)

Without a language model, characters follow written rules and pick from prewritten lines. If you run [Ollama](https://ollama.com), a model on your own computer writes their lines when they talk. It also picks actions for the people on screen. Off screen they usually stick to the rules, as does everyone while the game is in the background.

```bash
ollama pull gemma3:4b
```

The desktop game looks for it at `localhost:11434`. You can change the address in Settings. To use a different model, edit `ollama_model` in the game's `settings.cfg`.

## Tests

```bash
# Godot: the test suite, then a long simulation run
GODOT=/path/to/godot bash tools/run_tests.sh
GODOT=/path/to/godot bash tools/run_soak.sh

# Unity: simulation tests (needs .NET 10, not Unity)
dotnet test unity/CoreTests/Aphae.Tests
```

The other Unity tests run from the editor's Test Runner window.

[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) explains the Godot code. [PLAN.md](PLAN.md) has the design decisions and the mistakes so far.

## License

All rights reserved. A personal project by [@rsanandres](https://github.com/rsanandres).
