# Small talk from a model on this computer

A test script. It asks a language model for lines of small talk, as the game
would, and counts how many are on time and good enough to show. Nothing in the
game uses it, or the prompt and checks it tests, yet.

- The prompt is `Assets/Aphae/Resources/Data/small_talk_prompt.txt`, and the
  words the checks look for are in `small_talk_words.json` beside it. The code
  is in `Assets/Aphae/Core/SmallTalk`.
- The network code is in `Ollama.cs` here and nowhere else. It talks to
  `127.0.0.1:11434`, goes round any proxy and refuses a model that Ollama
  marks as remote. It downloads nothing.
- It does not run where `CI` is set. The core tests never call a model.

## How a line is made

The sim picks every line as it always has. When one appears, the script asks
the model for the next, with the mood worked out from how warm that person is
right now. No random number is drawn for that. The first line of a talk is
ours. When the next line is due, the answer is shown if it is there, passes
the checks and fits the kind of line the sim then picked. Otherwise ours is.
In an episode kind lines, cold lines, jokes and news stay ours as well.

While anybody talks, the script runs in real time, so two talks at once
really do ask at once. A line is 3.5 seconds at 1x, 1.75 at 2x and 1.17 at 3x.
An answer that is late is dropped.

## What was tested

Only on a Mac with an Apple chip (M3 Pro, 18 GB), so the numbers only
count for such Macs. Two builds were tried:

- `ministral-3:3b`, id `f04aa1c738f6`, 2.95 GB. This is the one picked.
- `qwen3.5:4b`, the Apple build (MLX, nvfp4), id `7f3251fa6878`, 3.97 GB.
  The normal build was not tested.

Qwen runs in Ollama's MLX runner, which answers two requests side by side.
Ministral runs in `llama-server`, which takes one at a time. Ministral maps
its weights from the file, so `ollama ps` shows only about 0.7 GB for it.
The script reads the real process instead, and adds the mapped part.

## Run it

It needs a Mac, the .NET 10 SDK and Ollama running with the model already
there. Keep what it writes outside the repo: it holds the model's lines.

    cd unity/Tools/small-talk
    dotnet run -c Release -- count --free 1-4 --episodes 1-4
    dotnet run -c Release -- measure --model qwen3.5:4b --speed 1 --free 900 --episodes 900-901 --out ~/small-talk/q1.jsonl
    dotnet run -c Release -- report --in ~/small-talk/q1.jsonl,~/small-talk/q2.jsonl

- `count` plays the days without a model and says how many lines would be asked for.
- `measure` plays them with one. `--free` takes seeds for a day in each of the
  five places, `--episodes` seeds for episodes. `--wait y` waits for every
  answer, to try out words in the prompt; its times mean nothing. It also
  writes how much memory was used, every five seconds, next to the lines.
- `report` prints the counts. It never prints a line.
- `recheck --in run.jsonl --out again.jsonl` plays the same days again with the
  answers of a saved run and judges them with the checks as they are now. It
  prints how many shown lines would now be turned down. If any are, the run
  is not exact any more, because those lines were in later prompts. It keeps
  the deadlines as they were measured.
- `selftest` checks without a model that an answer with an error, or one that
  is late, is never shown, whatever text came with it.
- `load` times a cold start, `drop` finds out whether Ollama stops working on
  a request that is dropped, `unload` frees the memory.
- `blind` draws the pairs for a blind read and writes the key to another file.
  `blind-check` looks for anything that gives the sides away. `--draw` is the
  seed for the talks. What goes left is drawn by another that is only in the key:

      dotnet run -c Release -- blind --in days.jsonl --draw 7 --pairs pairs.json --key key.json
      dotnet run -c Release -- blind-check --pairs pairs.json --key key.json
