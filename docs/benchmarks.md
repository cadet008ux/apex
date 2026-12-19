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

### 2026-12-17: finishing in one round

Same setup. The AI can now put its closing sentence on the act call (`done`); if every step works and the screen changes, Apex ends the turn there instead of waiting for a second round that only says "done". Controls also keep their ids from list to list.

| Run | Passed | Median per task | Mean per task | Cost at API prices |
|---|---|---|---|---|
| Before (the "After them" run above) | 54/58 | 4.2 s | 6.3 s | $1.70 |
| With `done` and stable ids | **55/58 (94.8%)** | **2.5 s** | **4.4 s** | **$1.42** |

41 of the 58 tasks ended in one round. Those cost about $0.008 each, against $0.016 before, and most took 1.2–2.5 s. The pass count is within the usual ±2 between runs (failed this time: choose-date, click-shape, tic-tac-toe), so read it as "no worse", not "better". Raw results: `results-2026-12-17T21-28-31-506Z.json`.

### 2026-12-17, later: fewer rounds in long tasks

Off-screen controls are listed and scrolled into view when used, a redrawn control is found again by name, typing that didn't land stops the batch, and a turn isn't ended early after a click by x,y or when a dialog has appeared.

| Run | Passed | Median per task | Mean per task | Cost at API prices | Rounds |
|---|---|---|---|---|---|
| With `done` and stable ids (above) | 55/58 | 2.5 s | 4.4 s | $1.42 | 243 |
| With these too | **56/58 (96.6%)** | 2.9 s | **3.9 s** | **$1.38** | **218** |

The 17 tasks that took over 4 s before: mean 9.8 s to 6.7 s, $0.95 to $0.77, 121 rounds to 91, 14 passed to 16. book-flight went from about 30 s to 17 s. The one new failure in that run (login-user-popup, a pop-up the AI never got to see) led to the dialog rule; with it, 4 of 4 reruns passed, and a rerun of the 14 longest tasks passed 14 of 14. Raw results: `results-2026-12-17T22-08-16-704Z.json`. Reading a 10,000-control web page with off-screen controls included took 3.5 s, which is why long pages are left out.

### 2026-12-18: rerun on 0.2.9

A full rerun on the released code, after the real-app fixes (0.2.7) and the changes to how numbers and labels are drawn (0.2.8, 0.2.9). None of those were aimed at these tasks; the run is a check that nothing got worse.

| Run | Passed | Median per task | Mean per task | Cost at API prices | Rounds | Tasks that used the real mouse |
|---|---|---|---|---|---|---|
| Fewer rounds in long tasks (above) | 56/58 | 2.9 s | 3.9 s | $1.38 | 218 | |
| 0.2.9 | **57/58 (98.3%)** | 2.9 s | 4.7 s | $1.45 | 232 | 10 |

The one failure was click-shades (it picked a lavender square as a shade of blue). The pass count is within the usual ±2 between runs, so read it as "no worse". Raw results: `results-2026-12-18T13-41-23-261Z.json`.

### 2026-12-18, later: suggestion fields, read-only fields, repeated clicks

book-flight was the slowest task by far, and it turned out to fail about half the time. Four things were behind it. The open airport suggestion list covered the next field, so the click meant for that field landed on the list. The date field takes no typing, but nothing said so. Scrolling at a point scrolled the whole page instead of the results list. And the flight results below the fold weren't listed, because a page-size check made before Chrome had its page ready was remembered for the whole session.

Now a type step can name the suggestion to choose (`pick`), fields that take no typing are marked `[read only]`, a scroll at a point goes to what is under it, a click can be repeated (`times`) even when the page redraws the control each time, and an inconclusive page-size check is asked again.

| book-flight | Passed | Time | Rounds | Cost at API prices |
|---|---|---|---|---|
| 0.2.9 (four runs) | 2/4 | 28–46 s | 16–22 | $0.18–0.30 |
| With these changes (eleven runs) | **11/11** | **7–12 s** | **5–8** | **$0.04–0.07** |

A full run afterwards, as a check on everything else:

| Run | Passed | Median per task | Mean per task | Cost at API prices | Rounds | Tasks that used the real mouse |
|---|---|---|---|---|---|---|
| 0.2.9 (above) | 57/58 | 2.9 s | 4.7 s | $1.45 | 232 | 10 |
| With these changes | 55/58 (94.8%) | 3.0 s | **3.9 s** | **$1.38** | 232 | 8 |

Failed this time: click-pie, search-engine and tic-tac-toe. Reruns right after passed search-engine 5 of 5 and click-pie 3 of 3, so those two were the usual run-to-run variation; tic-tac-toe ends in a draw about as often as not. Raw results: `results-2026-12-18T20-50-14-246Z.json`.

Tried and left off: sending a picture with a result only when the AI has a use for it (`--fewpics`: the first result of a command, after x,y steps, after a failure, when nothing changed, when the list is thin, and every third result anyway). On 16 multi-step tasks, run twice each way, about a quarter of the pictures were left out. It cost $0.52 a run against $0.55, with the same mean time (5.4 s against 5.6 s) and 30 of 32 passed against 31 of 32. The two normal runs differed from each other by more than that, so there is nothing to gain here.

Also measured: a command that ends in one round takes about 1.5 s, of which about 1.2 s is the model's reply. Checking what changed takes about 0.1 s, so there is nothing left to save in that check.

### Real apps

`bench\realapps.ps1` runs nine tasks in Calculator, File Explorer (a folder of 45 test files) and Chrome on live sites (Wikipedia, a form on httpbin.org), and checks each result itself: the folder exists, the file has its new name, the right page is open. One run each way on 2026-12-17:

| Run | Passed | Time in all | Cost at API prices |
|---|---|---|---|
| Old behaviour (`--nofast --nofar --freshids`) | 9/9 | 32.3 s | $0.30 |
| Now | 9/9 | 33.1 s | $0.21 |

So on real apps the gain so far is cost, not time: File Explorer commands cost half as much ($0.027 against $0.056) and were a little quicker, while the two web tasks were slower in this run. One run each is too few to say more. Two things this found and fixed: Firefox doesn't say how long a page is, so there (and on Chrome pages over five screens) only what is on screen is listed; and a step can now name a link or button by its exact text (`name`) to reach it anywhere on a long page.

A rerun on 2026-12-18 passed 9/9 again (37.3 s, $0.27), but showed something the pass mark had hidden. Asked for 37 times 48 in Calculator, the AI clicked the digit buttons by id and got the first try wrong: 38 × 48, 98 × 48, 91 × 48, and once the Close button. It then noticed and redid it. The released 0.2.9 did the same in 3 of 3 runs, so this was not new. The list it was given was right. The ids are numbers that sit right next to the digits (31 is "Seven", 32 is "Eight"), and it mixed them up. Now the AI types the sum as text ("37*48=") and Apex presses the keypad buttons by name:

| "What is 37 times 48?" in Calculator | Right first time | Time |
|---|---|---|
| 0.2.9, and today's build before this fix (six runs) | 0/6 | 5.4–9.6 s |
| With keypad typing (three runs) | **3/3** | **2.6–2.8 s** |

Two other sums (decimals, chained steps) were also right first time, in 3.8 and 4.2 s, with the real mouse and keyboard left alone.

A game, on 2026-12-18: Fallout 2, which draws its own pointer and ignores where the real one is. Before, Apex got through the menus by keyboard (32 s) but could not walk: every click missed, because the game's pointer did not follow. With pointer steering it started a new game, walked the character up the steps and into the Temple of Trials (22.7 s, two rounds, no failed steps), and on through the first room. A click there takes 1.5–4.5 s, most of it waiting for the character to stop walking. In the last run one click of four failed: the game's pointer stopped short of the spot, and Apex said so instead of clicking. Left to play until the character died (54 short turns over 18 minutes, $2.70), it never won a fight: 86 clicks landed and 33 failed, 29 of them because the pointer could not be steered, and giant ants wore the character down from 44 hit points to none in the first room. Most of those failures came from the pointer resting where the game changes its shape; Apex now moves it toward the middle of the window and looks again (5 failed clicks of 49 after that change). With zooming in, nudging and pressing in place added, and a correct sheet of the game's rules in the command, the same test went differently: in 20 turns over 14 minutes ($2.64) Apex put the spear in his hand, killed an ant, picked the locked door and crossed into the second level in 7 minutes with 41 of 44 hit points. Then it lost the spear, took the empty hand for a missing weapon, and stood in a fight it could not win until the turns ran out, at 24 hit points. 9 of 44 clicks by x,y failed to steer; 44 presses in place and 7 nudges took their place. Played by hand through the same steps, with the picture zoomed and the pointer nudged, the same stretch took 17 minutes with both ants killed and 41 hit points left. Two more changes finished it. In a window that lists no controls, Apex used to tell the AI after every third batch that its steps had changed nothing (23 false alarms in that run, each one also switching to the stronger model); it now compares the picture as well. And the whole game ran as one conversation, with a rules sheet covering all three levels. The first such attempt died at the sealed door on level two, standing beside its own explosives. The second finished the Temple of Trials: 31 minutes, $12.20, Opus 5.5 throughout, 170 batches of steps, 128 presses in place, 93 nudges, 33 zoomed pictures, 12 of 69 clicks by x,y failing to steer. It equipped the spear, killed the ants, picked the lock, took the explosives from the pot, blew the door from a safe distance, beat Cameron with its fists and walked out into the village with 5 of 44 hit points. It had fought badly on the way: 6 clicks on an enemy in 31 minutes, 28 presses of Enter to end combat that the game refused, and no healing though it was told how. Zoomed in on the character, it could not see the bar that shows combat, action points, health and the game's messages. With that bar kept in view as a second picture, and rules that say how to tell combat is on and to fight before moving, the first fight went as it should: both ants killed in under five minutes ($1.57), no damage taken, Enter pressed once. A second run of the whole temple with those rules finished with 31 of 44 hit points instead of 5 (32 minutes of play, $9.25, 12 presses of Enter instead of 28, First Aid used 7 times instead of never). It was not unaided: the AI took the inventory for empty at the start, played level one with bare fists, and then took the explosives pot for empty, so after 17 minutes the session was stopped and a new one started on the same game with those two facts corrected. Small, dim things in the game's own windows are still easy for it to miss.

Tried and left off: sending only the lines of the control list that changed after each batch (`--diffs`). On the 12 longest tasks, run twice each way, it cost 8% less ($0.68 against $0.74 per run) but passed 21 of 24 against 23 of 24. Too small a saving for a possible loss, so the whole list still goes each time.

## Speech

A WAV of a 4.3 s sentence was fed through the microphone checks at real-time speed (`--earlytest`):

| | Text ready after the end of speech |
|---|---|
| Before (transcribe after the end) | 525 ms |
| After (start at a 300 ms pause, use it if nothing more is said) | **0 ms** |

The same sentence with a 700 ms pause in the middle still came out whole: the first early start was dropped, and the one after the final pause was used.

## Routines

Three steps (click a button, type into a field, pick a list item) were replayed by name with no AI in **636 ms** (660–680 ms in reruns on 2026-12-18). The same command through the AI takes 3–5 s and costs about $0.02–0.04.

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
| `--rawtest` | In a test window that hides the real pointer and reads raw mouse movement (`demo\rawform.ps1`), 5 of 5 clicks land on their targets, with an arrow pointer and with a cross. First click about 1.3 s, later ones 0.5–0.7 s. Then a nudge and a press in place land on the same target, and a long nudge and a press land on the next one. With `--noraw`: 0 of 5 |
| `--zoomtest` | On the hands test window: a 180 by 100 part of the picture comes back enlarged 4 times; a click by x,y read from the zoomed picture presses "Add one"; a nudge from there to "Night mode" and a press in place ticks it, with the pointer 0 px from its middle; pictures stay zoomed until the whole window is asked for; a part kept in view comes as a second picture with the screenshot and with the picture after steps, and stops when watching is switched off |
| `--handstest`, `--stucktest` | Unchanged: background clicks with the cursor and focus untouched; stuck nudge and model escalation |

Raw results: `bench\results-*.json`. The full runs are `results-2026-12-16T23-44-53-451Z.json` (before) and `results-2026-12-17T00-28-58-868Z.json` (after).
