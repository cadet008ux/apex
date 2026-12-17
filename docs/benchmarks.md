# Apex benchmarks

*Measured on 2026-12-16 with the dev copy (`APEX_INSTANCE=dev`), Sonnet 5.5 on a Claude Code login, Own cursor (background), Vision Steps, in a 1000×860 Chrome window. Each task starts a fresh conversation.*

## MiniWoB++ (58 tasks)

The task set LLM-agent papers commonly report on: clicks, forms, menus, dates, search, simple games. There is no time limit, and only the first episode of each task counts. Run it with `apex.exe --mute --serve bench\work` and `node bench\miniwob.js <miniwob html folder>`.

| Run | Passed | Median per task | Mean per task | Cost at API prices | Tasks that used the real mouse |
|---|---|---|---|---|---|
| Before today's changes (build of the morning of 2026-12-16) | 53/58 (91.4%) | 3.1 s | 6.0 s | $2.13 | 8 |
| After them | **54/58 (93.1%)** | 4.2 s | 6.3 s | **$1.70** | 11 |

Five earlier full runs of older builds scored 49–56/58. A single full run varies by about ±2 tasks, so the headline difference is within that variation. The tasks the changes targeted moved clearly, though. Counts below cover the targeted reruns and the final full run, all made after the fixes:

| Task | Before | After | What changed |
|---|---|---|---|
| click-menu (nested web menus) | failed in the baseline run, and in all 7 attempts with the first two partial fixes | 8/9 | Menu items are hovered first and clicked only if nothing opened. After that, the real mouse is used along the opened menu path |
| enter-text, enter-text-dynamic, login-user, login-user-popup, use-autocomplete | passed | 37/37 | Same result, but now as real keystrokes in the background (posted characters, with the dropped first letter put back), so suggestion lists react |
| terminal | passed before; broke mid-change (field set on top of the page's own key handling) | 4/5 | No value is set on top when the page takes keys itself |
| simple-arithmetic | passed; broke mid-change (a single dropped character) | 4/5, then 3/3 after the last fix | First-letter repair for any length |
| enter-time, enter-date | failed in the baseline (no check before Submit) | 6/6 | Instruction to check field values before submitting |
| click-shades | failed in the baseline: the click check moved swatch clicks onto the heading text | passes when the colours are judged right | Clicks move only onto interactive controls whose names match closely |
| book-flight | failed (search never ran) | 2/2 | Typed keystrokes trigger the airport suggestion list |

After the last two fixes (spinners count as typeable, and a shorter focus wait), a final check passed 9/9 typing, menu and form tasks: enter-text, login-user, use-autocomplete, book-flight (23 s, against 37–50 s earlier), simple-arithmetic, click-menu, search-engine, form-sequence-2 and enter-password.

Still failing at times: **choose-date** (the date picker needs to be used rather than typed into), **use-spinner** (1 of 4 after the spinner fix: when the AI types without naming the field, Apex can't see which field has focus in a background window), **click-pie**, **count-shape** and **tic-tac-toe**. The last three are judgement and strategy, not input.

Likely reasons it's a little slower (not measured one by one): hovering before clicking a web menu item costs about 0.5 s. Each web field waits about 140 ms for focus and paces its keys at about 8 ms each. And every new conversation now carries the last five commands. Cost went down. Fewer retries is the likely reason.

## Speech

A WAV of a 4.3 s sentence was fed through the microphone checks at real-time speed (`--earlytest`):

| | Text ready after the end of speech |
|---|---|
| Before (transcribe after the end) | 525 ms |
| After (start at a 300 ms pause, use it if nothing more is said) | **0 ms** |

The same sentence with a 700 ms pause in the middle still came out whole: the first early start was dropped, and the one after the final pause was used.

## Routines

Three steps (click a button, type into a field, pick a list item) were replayed by name with no AI in **636 ms**. The same command through the AI takes 3–5 s and costs about $0.02–0.04.

## OCR

Reading the 420×460 test window with Windows' own OCR, enlarged 3x: **99–139 ms**, 13 phrases. Nothing leaves the PC.

## Checks that don't call the AI

| Test | Result |
|---|---|
| `--aimtest` | Exact click kept. A 40 px miss moved onto "Add one". A click on a different named control (215 px off) refused once, then allowed when sent again |
| `--roomtest` | With the target under the bar, it moves to the top of the screen, both clicks land, and the bar is back 3 s after the command |
| `--heldtest` | Held after a no-change click, once |
| `--nevertest` | 20 of 20 dangerous lines blocked, 9 of 9 harmless ones allowed |
| `--agentstest` | 403 without the token; tools, status, look and a quick task work with it |
| `--handstest`, `--stucktest` | Unchanged: background clicks with the cursor and focus untouched; stuck nudge and model escalation |

Raw results: `bench\results-*.json`. The full runs are `results-2026-12-16T23-44-53-451Z.json` (before) and `results-2026-12-17T00-28-58-868Z.json` (after).
