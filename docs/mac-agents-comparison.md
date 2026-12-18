# Apex vs the open-source Skydive agents

> **Update, later on 2026-12-16:** the top 3 and the hard block list (#1, #2, #3, #4, #5) are now built. See "Status" at the end. Rows below marked *(done)* describe Apex after that work.

*Research date: 2026-12-16. This is research only, and no code was changed. Repo facts come from each repo's README and source, read through the GitHub API without cloning or running anything. Star counts are as of today. Apex facts come from `README.md` and `src/` as they stand now, including the gaps closed earlier today: instant commands, streamed steps, posted input in Chrome pages, hover, model escalation, lessons and timings.*

## 1. The repos

| Repo | Stars | Stack | Platforms | License | In one line |
|---|---|---|---|---|---|
| walidboulanouar (reference project) | 17.1k | Python brain + SwiftUI app + Rust clients | macOS (Win/Linux clients) | MIT | The reference project. It is the most complete: AX element table, line-by-line streaming, a two-brain decider, routines and an MCP server |
| [Anil-matcha/open-skydive](https://github.com/Anil-matcha/open-skydive) | 3.8k | Python | macOS | MIT | A derivative of the reference project that adds a `claudecode:` provider (the Claude Code CLI with its tools off), the same idea Apex uses |
| [saadkamal/opensky](https://github.com/saadkamal/opensky) | 2.4k | Electron (JS) + koffi FFI | macOS, Windows, Linux | MIT | Cross-platform, with local OCR pointing, `show numbers` set-of-marks, a guard on every click, workflows and a headless CLI |
| [lymvista/DeskDive](https://github.com/lymvista/DeskDive) | 889 | Rust, one 16 MB binary | Linux, Windows, macOS | Apache-2.0 | Built for speed: 49 ms/step loop, local Dexter-1 pointer and a VLX-Decide post-action verifier on the GPU |
| [milind-soni/tiptour-macos](https://github.com/milind-soni/tiptour-macos) | 770 | Swift | macOS | custom | Local Core ML UI detector + Apple OCR, so images never leave the Mac. One action per spoken turn |
| [icodehq/icode-dive](https://github.com/icodehq/icode-dive) | 501 | Go sidecar + Electron | macOS | Apache-2.0 | Realtime-voice only. Confirm pill anchored to the target, loop guards, JSONL journal and replay, can hand tasks to coding agents |
| [EschatiaLabs/localdive](https://github.com/EschatiaLabs/localdive) | 299 | Python | macOS, Windows, Linux | Apache-2.0 | Fully local: always-on listening with barge-in, a logprob-confidence decider that asks instead of acting when unsure |
| [Steelman-Labs/open-skydive](https://github.com/Steelman-Labs/open-skydive) | 142 | Python (MLX) | macOS | Apache-2.0 | Streaming two-decode STT agreement with early dispatch, and a Dexter-1 VLA for mouse actions |
| [Rikinshah787/open-skydive](https://github.com/Rikinshah787/open-skydive) | 24 | Rust (egui) | macOS | MIT/Apache-2.0 | Checked clicks and an aim check, a reflex engine, an advisor model that steps in when stuck, SKILL.md skills and an MCP client |
| **Apex (ours)** | — | C# (.NET Framework, built with the Windows compiler), 335 KB exe | Windows | — | Runs on the user's Claude Code login. Own-cursor background control via UIA + PostMessage, streamed steps, 5 permission modes, 4 vision modes |

## 2. Feature-by-feature

✅ = has it, ◐ = partly, ❌ = no. "Best of the Mac set" names the strongest open implementation.

| Area | Apex today | Best of the Mac set | Verdict |
|---|---|---|---|
| **Screen as structure** | ✅ UIA control list with ids, popups, ARIA haspopup/expanded, TextPattern snippets (`Desktop.cs` Snapshot/Walk) | Reference AX element table `#N`, re-checked just before acting | Even |
| **Screen as pixels** | ✅ Vision Off/Steps/On/Live. Steps = the target window only; Live = changed frames about every 1 s (`Vision.cs`) | Reference ScreenCaptureKit diff gate (96×60 thumb, 2 s heartbeat); DeskDive 5.7 ms capture | Even; Apex's Steps mode is a good default |
| **Local OCR / UI detection** | ❌ none (unlabelled UI needs a screenshot to the model) | OpenSky tesseract-wasm labels; TipTour Core ML YOLO + Apple OCR | **Gap** |
| **Set-of-marks on images** | ❌ x,y on raw screenshot | OpenSky `show numbers`; Reference `#N` | **Gap** (small) |
| **Click verification / aim** | ✅ *(done)* id clicks are exact. x,y clicks are checked against their `label`: a near miss snaps to the named control within 150 px, and a different named control is refused once (`Desktop.Aim`) | Rikinshah787 checked clicks: snaps to the best-named element within 160 pt, refuses a mismatch once, aim check on unlabelled screens (32→58/64 on chess) | **Gap** |
| **Did-it-work checks** | ✅ *(done)* settle waits (`Settle.cs`), stuck detector, Steps picture, typed text read back (`Landed`, already there), and now a held "done" after a batch that changed nothing (`ToolServer.HoldDone`) | Rikinshah787 reads typed text back from the field and holds `done` if the last click changed nothing; DeskDive VLX-Decide verifier; Reference decider "done?" | **Gap** (medium) |
| **Background control** | ✅ Own cursor: UIA patterns, BM_CLICK, PostMessage to Chrome render widgets, borrows the real input only when needed and puts it back | Reference Background mode (AX + per-app input) | **Apex ahead** on Windows |
| **Streaming execution** | ✅ act steps run while the tool call is still being written (`Stream.cs`, `StepFeed`) | Reference line grammar, each line dispatched when complete | Even |
| **Instant commands** | ✅ scroll/tabs/zoom/keys/type/open/switch/again/a little more (`Instant.cs`) | Reference `instant.py` (~1 ms), OpenSky (266 ms end-to-end, multilingual) | Even (Apex is English-only) |
| **Speech in** | ✅ *(done, except multilingual)* local whisper.cpp `small.en` q5. Transcription starts at a 300 ms pause and is used if nothing more is said (`Mic.Paused`, `App.EarlyStart`) | Reference partials + VAD early start (~520 ms p50 end of speech); OpenSky early transcription in the 260–360 ms pause; Steelman two-decode agreement | **Gap**: no streaming or early start, English only |
| **Wake word / always listening** | ❌ | localdive always-on + barge-in | Gap (low priority) |
| **Realtime voice mode** | ❌ | Reference/Rikinshah787/OpenSky: Gemini Live, OpenAI Realtime | Gap (larger) |
| **Speech out** | ◐ System.Speech SAPI voice, final sentence only | macOS `say` / OpenAI voice / Kokoro / Piper | Gap (sound quality) |
| **Models** | ✅ Claude via the Claude Code login or an Anthropic key, plus OpenAI/Gemini/OpenRouter/Groq/xAI/Mistral/DeepSeek/custom (`Api.cs`, `Keys.cs`) | Reference `vendor:model` incl. local Ollama, ChatGPT via Codex | Even (no clear local-model recipe in Apex, but custom covers Ollama) |
| **Escalate when stuck** | ✅ Haiku→Sonnet→Opus on stuck, skipped above 85% of the 5-hour limit | Rikinshah787 advisor model | Even |
| **Fast router / decider** | ❌ every non-instant command goes to the chosen planner | Reference two-brain decider (speech-for-me, done?, risky?, stale?); localdive logprob confidence | **Gap** |
| **Memory** | ◐ per-app lessons (8/app, `Lessons.cs`); the conversation stays until New | Reference: 12 recent tasks + 12 preferences + per-app notes; Rikinshah787 lessons with mistake counts | Gap (small): no cross-app preferences, and recent tasks are lost after New or a restart |
| **Routines / replay without AI** | ✅ *(done)* "save that as X", then "X": steps kept by role + name, replayed with no AI, and the AI takes over if a step fails (`Routines.cs`, `Desktop.Replay`) | Reference routines (role/label steps, no coordinates, gated replay); OpenSky workflows | **Gap** |
| **Skills** | ❌ | Rikinshah787: 12 `SKILL.md` skills, loaded on demand | Gap |
| **MCP client (use other tools)** | ❌ Claude Code runs with `--tools "" --strict-mcp-config` and sees only Apex's 5 tools | Rikinshah787 stdio + HTTP MCP client | Gap |
| **MCP server (be a tool for other agents)** | ◐ an internal token-guarded server that only its own Claude Code child uses | Reference `mcp` command, DeskDive, localdive | Gap (cheap to close) |
| **Guide mode / drawing** | ◐ `point` draws one labelled outline | Reference Guide mode: point/circle/arrow/highlight; OpenSky overlay | Small gap |
| **Confirm UX** | ◐ modal Ask in the bar + spoken "Okay to go ahead?" | Countdown pill anchored to the target with Cancel/Now (Reference, icode-dive); DeskDive requires a physical Confirm click | Small gap |
| **Hard block list in every mode** | ✅ *(done)* `Desktop.Never`, checked on typed text and opened targets in every mode | Rikinshah787 always blocks `rm -rf /`, mkfs, `curl | sh`; Reference refuses `--no-confirm` self-launch | **Gap** (safety) |
| **Kill switch / takeover** | ✅ Esc×2, "stop", mouse takeover, "wait/go on" pause | Same everywhere | Even |
| **Privacy indicators** | ◐ README explains what is sent | Reference menu bar "Screen → OpenAI", private mode (one app, rest blacked out), SHA-pinned local models | Small gap |
| **Telemetry / timing** | ✅ `timings.jsonl`, Speed report (`Timing.cs`) | Reference six-clock logs + `replay` command | Even |
| **Benchmarks** | ◐ MiniWoB (`bench/miniwob.js`) and NYT Sudoku runs, not published | Reference `BENCHMARKS.md`, OpenSky `docs/latency.md` + `docs/costs.md`, DeskDive `bench --json` | Gap (presentation) |
| **Headless / CLI** | ◐ test switches (`--handstest`) only | OpenSky headless CLI, Reference `serve`/`doctor`/`replay` | Small gap |
| **Footprint** | ✅ one 335 KB exe, no runtime to install beyond Claude Code + whisper folder | DeskDive 16 MB binary; the others need Python or Electron | **Apex ahead** |

**Where Apex already leads:**
- True background work on Windows. Clicks posted to Chrome and Electron render widgets don't move the user's cursor.
- Runs on the user's existing Claude plan, with live 5-hour and weekly limit readouts.
- Five permission modes.
- Escalation that checks the plan's limits first.
- Vision "Steps" captures only the target window.
- A tiny binary.

## 3. Where Apex still falls short, ranked

Ranked by impact divided by effort. Effort: S ≈ a day or less, M ≈ 2–4 days, L ≈ a week or more.

| # | Gap | How to fix it | Effort | Impact |
|---|---|---|---|---|
| 1 | **x,y clicks aren't checked against their label** | In `Hands.cs`/`GuardClick`, when `it == null`, read `AutomationElement.FromPoint`. If its name (or its parent's) doesn't fuzzy-match `label`, search the newest `items` for the best name match within ~120 px and snap to its centre. Failing that, refuse once with "nothing named X at x,y; nearest is Y". For canvases with no UIA labels, add an optional aim check: the model names two visible texts and Apex compares OCR positions (see #6) to correct scale or offset. | S–M | High: fewer missed clicks on web and canvas; the MiniWoB `click-menu` failures are this kind |
| 2 | **No "did it land" checks before finishing** | (a) *Correction: Apex already reads typed text back (`Landed` in `Desktop.cs`, and the background `type` path) and reports a mismatch.* (b) Track whether the last act batch changed anything. If the model ends the turn right after a no-change batch, send one automatic nudge ("your last step changed nothing; check before saying done"), the way Rikinshah787 holds `done`. | S | High: stops false "done" replies like the Sudoku "I didn't see a solved message" |
| 3 | **Speech waits for the whole clip** | Run VAD on the mic stream (energy + zero-crossing is enough). Start transcription in the trailing ~300 ms pause and cancel it if speech resumes. Also transcribe rolling 2–3 s windows while the user talks, so the instant-command matcher and the bar can show partials. Offer `ggml-large-v3-turbo` / multilingual `small` as a choice. | M | High: voice-first latency is what users feel first (Reference p50 ~520 ms, OpenSky 266 ms for "scroll down") |
| 4 | **Unrestricted has no floor** | Keep a short list that is refused in every mode, Unrestricted included: `rm -rf /`, `format`, `diskpart clean`, `curl…|sh`/`iwr…|iex`, `Remove-Item -Recurse C:\`, editing Apex's own settings or launching Apex with flags. Put it next to the lists at the top of `Desktop.cs`. Also fix the README: it marks both "Ask if risky" and "Unrestricted" as "(default)", while the code defaults to `Permit.Risky`. | S | High (safety), low cost |
| 5 | **Routines: no replay without the AI** | History keeps only plain-word steps (`History.Entry.Steps`), so record the structured steps as `Desktop.Run` executes them. When a command finishes OK, keep them as portable steps (`do` + control role + name + window/app, never raw x,y or typed secrets). Add "save as routine" and "run <name>" to the bar and to `Instant`. Replay through `Desktop.Run` with the permission mode applied; if a control can't be found by role+name, hand off to the AI with the routine as context. | M | High for repeat tasks: 0 tokens, sub-second |
| 6 | **No local OCR** | `Windows.Media.Ocr` is built into Windows 10/11 (WinRT, callable from .NET Framework via the `Windows.winmd` reference). Run it on the target-window capture when UIA gives fewer than 4 controls, and list the words as pseudo-controls with boxes, so the model clicks by id with no image. It also drives the aim check in #1 and the numbered marks in #11. | M | Medium–High: games, canvases and remote desktops without image tokens |
| 7 | **No fast router or decider** | Before the planner, send the transcript + window title to Haiku 5.5 through the warm process (or a second warm `claude -p` with Haiku) with a strict JSON schema: `{route: instant/simple/plan, steps?}`. Simple one-step commands run straight away. Reference also uses the decider for "is this speech for me", which would allow an always-listening mode later. | M | Medium–High: cost and latency for the long tail just past `Instant` |
| 8 | **No skills or MCP client** | Add `%LOCALAPPDATA%\Apex\skills\*\SKILL.md`. Put only names and descriptions in `system.txt` and add a `skill` tool that returns the body on demand. For MCP, allow opt-in extra servers in `mcp.json` (Claude Code already supports them; drop `--strict-mcp-config` for a user-chosen list) so mail, calendar and file connectors work without driving the GUI. | M | Medium: many tasks get faster and more reliable through an API than through clicks |
| 9 | **Memory is per-app only** | Extend `Lessons` with an app-less "preferences" bucket (cap 12) and a "recent tasks" ring (last 12 commands + outcome, one line each) added to each request. Both are already near `History.cs`. | S | Medium |
| 10 | **Not usable by other agents** | Add `apex.exe --mcp` (stdio) exposing `run_task`, `status`, `stop`, `look`, `act`, with the same permission gate. A physical Confirm stays in the bar, so an agent can't approve itself. | S–M | Medium: lets Claude Code, Cursor and others drive the desktop through Apex |
| 11 | **Confirm and guide UX** | (a) Anchor the confirm prompt next to the target (reuse the `point` outline), with a 3 s countdown in Auto mode and Cancel/Now. (b) Extend `point` with arrow/circle/highlight for a Guide mode ("show me how"). (c) Number the marks on screenshots when the list is thin. | S–M | Medium |
| 12 | **Robotic voice** | Use Windows OneCore neural voices (`Windows.Media.SpeechSynthesis`) when present; keep SAPI as the fallback. Optionally Piper. | S | Low–Medium |
| 13 | **No realtime conversation mode** | Add a "Live" voice mode through OpenAI Realtime or Gemini Live using the existing key store, with tools mapped to `act/look/point`. Large job: audio duplex, echo cancel, barge-in. | L | Medium (impressive, but optional) |
| 14 | **No published numbers** | Turn `timings.jsonl` and `bench/` into `docs/benchmarks.md`: end-of-speech to first action p50/p90, instant command latency, MiniWoB success by task, cost per command. | S | Low–Medium (credibility) |
| 15 | **Privacy cues** | Show "Screen → Anthropic" (or the provider) in the bar while a request is in flight. Add a "this app only" capture option for On/Live that blacks out other windows. | S | Low–Medium |

Skipped on purpose:
- Cross-platform clients: not Apex's goal.
- A reflex or colour-blob engine: a niche, game-only win.
- Local VLA pointers such as Dexter-1: they need a GPU, and Claude handles grounding well with UIA ids.

## 4. Top 3 to do first

1. **Checked clicks + "did it land" checks (#1 and #2 together).** They touch the same code (`GuardClick`, the act result, `Watch` in `Brain.cs`), cost about two days, and target the failures already seen in `bench/` (missed submenu clicks, finishing without confirming success). It is the cheapest gain in task success.
2. **Early-start streaming speech (#3).** Voice is Apex's front door, and every rival now starts transcribing during the end-of-speech pause. Cutting about 0.5–1 s from every command is felt more than any planner change. A multilingual model choice comes almost free with it.
3. **Routines from History (#5).** Repeated tasks become instant and free. It builds on History and the `Instant` path. It needs structured step capture in `Desktop.Run`, which History doesn't keep today. It also gives a natural place for the hard block list (#4, a half-day fix that should ship with whichever of these lands first).

## Status (end of 2026-12-16)

Built and tested with the dev copy (`APEX_INSTANCE=dev`) on the "Apex hands test" window:

| # | Change | Where | Test result |
|---|---|---|---|
| 1 | Checked x,y clicks | `Desktop.Aim/AimNow/Fits`, used by click, type, hover and drag start in `Desktop.cs` and `Hands.cs` | `--aimtest`: right on target → clicked. 40 px off → "aimed at Add one, 40 px from your x,y". On "Fig" labelled "Night mode" → refused, naming the closest match. The same step again → went ahead and said what it clicked |
| 2 | Held "done" | `ToolServer.HoldDone` in `Brain.cs`, used for Claude Code and API models | `--heldtest`: after a change → finish; after a no-change click → held; second time → finish |
| 3 | Early-start speech | `Mic.Feed/Paused/Upto` in `Speech.cs`, `App.EarlyStart/EndTalk` | `--earlytest`: text ready 0 ms after the end vs 525 ms without. A 700 ms mid-sentence pause dropped the early text and still gave the full sentence |
| 4 | Never list | `Desktop.Never`, `NeverAllowed` in `GuardKeys` and `Open` | `--nevertest dev\never.txt`: all 20 dangerous lines blocked, all 9 harmless ones allowed |
| 5 | Routines | `Routines.cs`, `Desktop.Record/Replay/Find/UseApp`, `App.RoutineCommand/RunRoutine`, tray > Routines | `--routinetest`: 3 steps recorded by role and name, saved by voice, replayed with no AI in 636 ms |

The existing `--handstest` and `--stucktest` still pass.

Second round, same day:

| # | Change | Where |
|---|---|---|
| 6 | Local OCR (`Windows.Media.Ocr`, through WinMetadata, with no SDK). Runs when a window lists fewer than 4 controls, on `look` with `text:true`, and feeds the click check. Small text is enlarged up to 3x. About 100–140 ms | `Ocr.cs`, `Desktop.ReadText`, `build.ps1` |
| 8 | The user's own MCP servers from `mcp-servers.json`, with optional `allowTools` (MCP client half; skills not done) | `Brain.Extra` |
| 9 | Preferences in every app (lesson with app `any`, up to 12), and the last 5 commands at the start of each conversation | `Lessons.cs`, `App.Earlier` |
| 11 | The confirm prompt outlines its target ("This one?") | `Desktop.GuardClick` |
| — | Bar moves out of the way of targets under it | `Desktop.Room`, `App.MakeRoom` |
| — | Web fields typed as posted characters (Shift primes, the first letter is put back if dropped, light pacing), so autocompletes react. No value is set on top when the page takes keys itself | `Hands.WebType`, `Native.PostChars` |
| — | Web menus: hover first, click only if nothing opened; real mouse along an opened menu path | `Desktop.HoverOpens/MenuPath` |
| — | Address-bar guard; ctrl+a then type replaces; stricter click snapping (interactive controls only, close names) | `Desktop.NotOmnibox`, `Aimed/SelectedAll`, `Close/Snappable` |

Benchmark numbers are in [benchmarks.md](benchmarks.md).

Third round, 2026-12-17 (dev copy, no model calls):

| # | Change | Where | Test result |
|---|---|---|---|
| 8 | Skills: `skills\<name>\SKILL.md` or `*.md` in the data folder. Names and one-liners go with the instructions; a `skill` tool returns the body on demand (Claude Code and API-key models). Apex won't write or open its own skills folder | `Skills.cs`, `ToolServer`, `Prompts`, tray > Skills | `--skilltest`: 2 of 4 files loaded (draft and README ignored), body returned, unknown name lists the real ones, skills paths blocked by the Never list |
| 11b | Guide drawing: `point` takes `shape` (box, circle, arrow, highlight), `step` and `keep`, drawn on a click-through overlay that stays out of the AI's pictures | `Guide.cs`, `Desktop.Point` | `--guidetest`: four marks with step numbers and labels, none covering its target |
| 11c | Set-of-marks, both ways. For the user: "show numbers", then "twelve" / "click 7" clicks with no AI. For the AI: `screenshot` with `marks:true` draws each listed control's id beside it | `App.NumberCommand/ShowNumbers`, `Desktop.Numbered/DrawIds` | `--guidetest`, `--markstest`: 19 controls numbered, "Click one." pressed Add one, "number 250" refused, spoken numbers parsed up to 99 |
| 15 | Privacy cue and private mode: a "Goes to <provider>: …" line while a command is with the AI; private mode drops other windows' titles and never sends the whole screen | `App.SendsNote/UsePrivate`, `Desktop.Private`, `Vision.cs` | `--sendstest`: right line for each of the 4 vision settings with and without private mode; hidden again afterwards |
| 3 | Multilingual speech choice: tray > Speech language > Any language downloads multilingual `small` q5 (SHA-256 pinned) and runs Whisper with `-l auto`; the AI is told to reply in the user's language | `SpeechSetup.InstallAny`, `Whisper.Start`, `App.UseSpeech` | Settings and menu only. **The model was not downloaded, so no transcription was tested** |

`--handstest`, `--aimtest`, `--routinetest`, `--stucktest`, `--heldtest`, `--agentstest` and `--roomtest` still pass. #10 (Apex as an MCP server for other agents) was already built on 2026-12-16 (`Agents.cs`).

Not done yet:
- #7, a fast router or decider. Instant commands, routines and numbers cover the cheapest cases, and escalation covers the hard ones; a Haiku pre-pass for the middle is still open.
- #12, a neural voice. Windows' newer natural voices aren't available to apps through the speech API, so a better voice means bundling one, such as Piper.
- #13, realtime voice, and a wake word or always-listening mode. Both need a microphone to build against.
- The countdown half of #11a (the confirm prompt already outlines its target), and a documented headless CLI.
- Quick commands and "show numbers" in languages other than English.
- A live run through the AI of the skill tool, the new point shapes and marked screenshots. The tests above call no model.
