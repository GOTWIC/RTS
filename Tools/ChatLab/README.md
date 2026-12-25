# ChatLab

Workbench for the chat of the computer players (`Assets/Game/Chatter`). The library works without a model, with about 1,400
prewritten lines. With one, a small language model on the CPU answers free talk; everything that needs a true or a
careful answer (is this a bot, advice, clans, other languages, attempts to give it orders) stays prewritten.

    Tools/ChatLab/get-model.sh                      # model and llama.cpp into Models/ (1.6 GB), checked by SHA256
    cd Tools/ChatLab
    dotnet run -c Release -- talk                   # chat with the players of a running match
    dotnet run -c Release -- match 10 --seed 5      # ten minutes, 8 players, a scripted person; s = prewritten, M = model
    dotnet run -c Release -- match 10 --lines       # the same without the model
    dotnet run -c Release -- bench --threads 2,4 --seed 21
    dotnet run -c Release -- bench --models <folder> --file <other.gguf>
    dotnet test Tests                               # the same tests that Unity runs, plus one with the real model

`-p:ChatterDir=<folder>` builds against a copy of the library, to try changes before Unity sees them.

## Choice: MiniCPM5-2B, Q4_K_M

openbmb/MiniCPM5-2B-GGUF, Apache-2.0, 1.56 GB, 1.7 GB of memory while running, run by llama.cpp b13368 (MIT).

All candidates answered 47 situations through the library's own prompt. "Checks" is the share of the answers that would be
given to the model in a match and pass `ChatFilter`. "Believable" is one reader's judgement of the answers to a person, not a
measurement: would I think somebody typed this? Times are per line, after the first, on a desktop CPU that was busy with
Unity and Blender, so the same model was up to 1.7 times slower in other runs.

| Model (4-bit) | File | Memory | 4 threads | 2 threads | Checks | Believable | Licence |
|---|---|---|---|---|---|---|---|
| LFM2.5-350M | 0.22 GB | 0.5 GB | 0.6 s | - | 97% | hardly ever | LFM |
| Qwen3.5-0.8B | 0.53 GB | 0.9 GB | 0.3 s | - | 93% | about a third | Apache-2.0 |
| LFM2.5-1.2B | 0.70 GB | - | 2-4 s | - | - | about a quarter | LFM |
| MiniCPM5-1B | 0.69 GB | 1.0 GB | 0.5 s | - | 97% | about a third | Apache-2.0 |
| Gemma 3 1B | 0.81 GB | 1.0 GB | 0.7 s | - | 100% | under half, repetitive | Gemma |
| LFM3-1.7B | 1.05 GB | 2.0 GB | 0.9 s | - | 97% | under half | LFM, limited commercial use |
| Qwen3.5-2B | 1.28 GB | 1.5 GB | 0.7 s | 1.1 s | 100% | about half | Apache-2.0 |
| Spark-X2.6-1.7B | 1.77 GB | 1.9 GB | 1.1 s | 1.4 s | 100% | about half | Apache-2.0 |
| **MiniCPM5-2B** | 1.56 GB | 1.7 GB | 0.9 s | 1.8 s | 97% | about two thirds | Apache-2.0 |

- The models up to 1.7B were dropped after the first round, with an earlier prompt, and not measured with 2 threads. "-" was not
  measured. Memory is with memory mapping for all but the last three; without it MiniCPM5-2B needs 1.7 instead of 2.5 GB.
- Aion-1.0-2.3B (MIT) does not load in this llama.cpp. Gemma 4 E2B is over the size limit (3 GB).
- Loading and reading the fixed part of the prompt takes 7 to 18 s, once per match, in the background.
- Settings: temperature 0.7, min-p 0.08, repetition penalty 1.05, 36 tokens at most, one line. 0.55 was no better, 0.9 was only
  tried with the first prompt.
- What seemed to help most (not measured separately): telling the model "you are ..." instead of describing a scene, and 15 examples in the tone wanted.
- All models are poor at remarks nobody asked for and at facts, so `ChatterSettings.ModelRemarks` is 0 and advice comes from the
  damage table (`Counters`).
