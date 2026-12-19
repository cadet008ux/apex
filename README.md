<div align="center">

<img src="docs/media/icon.png" width="96" alt="Apex icon">

# Apex

### Talk to your PC. Claude does the clicking.

Hold a key, say what you want, and Apex works your real Windows apps for you:<br>
Excel, Word, PowerPoint, File Explorer, your browser, anything with buttons.

[![Download](https://img.shields.io/badge/Download-apex.exe-d4a72c?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/cadet008ux/apex/releases/latest/download/apex.exe)
&nbsp;
[![User guide](https://img.shields.io/badge/Read-the%20guide-3a3a3a?style=for-the-badge)](docs/guide.md)

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white)
![MiniWoB++ 95%](https://img.shields.io/badge/MiniWoB%2B%2B-95%25-2ea44f)
![Runs on Claude](https://img.shields.io/badge/runs%20on-Claude-d97757)
![MIT license](https://img.shields.io/badge/license-MIT-blue)

<br>

<img src="docs/media/hero-excel-mortgage.gif" width="720" alt="Apex building a mortgage calculator in Excel">

*"Build a mortgage calculator for a $350,000 loan over 30 years at 6.25%, with a full 360-month payment schedule, formulas, formatting and a chart."*<br>
**Done in about two minutes, every cell a real formula.** (Sped up 9×.)

</div>

---

## Why Apex

- 🎙️ **Just say it.** Hold Right Ctrl and talk, or press Ctrl+Alt+Space and type. Speech is transcribed locally with Whisper, so your voice never leaves your computer.
- 🖱️ **Keep your mouse.** Apex works in the background with its own cursor: it presses buttons, fills fields and scrolls in the window you asked about while you carry on in another one.
- 🧠 **Reads apps like you do.** Apex sees the actual buttons, fields and menus through Windows accessibility, not just pixels, so clicks land where they should. Screenshots and on-device text recognition fill in for games, canvases and pictures.
- ⚡ **Fast.** Steps run while the AI is still writing the rest. Simple commands like "scroll down", "next tab" or "open Excel" skip the AI entirely and run in about a quarter of a second, for free.
- 🔁 **Teach it once.** Say "save that as morning report", and next time "morning report" replays the steps instantly with no AI and no cost.
- 📚 **Tell it how you work.** Drop a `SKILL.md` in the skills folder ("how we file expenses") and Apex follows it whenever a task fits.
- 🔢 **Say the number.** "Show numbers" tags every button and link; say "twelve" and it's clicked, with no AI. Or ask "show me how" and Apex draws numbered arrows and circles on your screen instead of doing it for you.
- 🛡️ **You stay in charge.** Five permission levels from *Look only* to *Unrestricted*. Esc twice or saying "stop" halts it in every mode, and a hard block list stops disk wipes and similar disasters even in Unrestricted.
- 🔌 **Bring your own model.** Uses your Claude Code login by default, or an API key from Anthropic, OpenAI, Google Gemini, OpenRouter, Groq, xAI, Mistral, DeepSeek or any OpenAI-compatible service.
- 🤝 **Works with other agents.** Turn it on and Claude Code, Cursor and other MCP clients can hand Apex desktop tasks.

## See it work

<table>
<tr>
<td colspan="2" align="center"><img src="docs/media/crossapp.gif" width="720" alt="Apex reading a Wikipedia table in Chrome, building a table and bar chart in Excel, then putting the chart on a PowerPoint slide"><br><sub><b>Three apps, one command.</b> <i>"From the Wikipedia page open in Chrome, take the eight tallest buildings with their city and height. Put them in Excel as a table with a bar chart, then put that chart on the slide in PowerPoint under a title."</i> · 57 s, sped up 4×</sub></td>
</tr>
<tr>
<td colspan="2" align="center"><img src="docs/media/guide.gif" width="720" alt="Apex drawing four numbered steps on top of Excel to show how to make a column chart"><br><sub><b>Or have it show you.</b> <i>"Show me how to turn this table into a column chart."</i> Apex opens the menus and draws the steps on your screen instead of doing it for you. · 10 s, real speed</sub></td>
</tr>
<tr>
<td colspan="2" align="center"><img src="docs/media/excel-sales-dashboard.gif" width="720" alt="Apex building a sales dashboard with formulas, conditional formatting and a chart in Excel"><br><sub><i>"Build a sales dashboard: a year of monthly sales for coffee, tea and pastries, totals and shares as formulas, dollars, each product's best month highlighted, and a column chart titled 2026 Monthly Sales."</i> · 2 min 40 s, sped up 11×</sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/media/excel.gif" alt="Monthly budget in Excel"><br><sub><i>"Make a monthly budget with a total row, dollar formatting and a pie chart."</i> · 26 s</sub></td>
<td width="50%" align="center"><img src="docs/media/word.gif" alt="Bake sale flyer in Word"><br><sub><i>"Make a one-page flyer for a neighborhood bake sale this Saturday."</i> · 50 s</sub></td>
</tr>
<tr>
<td align="center"><img src="docs/media/powerpoint.gif" alt="Three-slide deck in PowerPoint"><br><sub><i>"Make a three-slide presentation on why sleep matters."</i> · 16 s</sub></td>
<td align="center"><img src="docs/media/explorer.gif" alt="Tidying a folder in File Explorer"><br><sub><i>"Tidy up this folder: pictures, spreadsheets and notes into their own folders."</i> · 37 s</sub></td>
</tr>
<tr>
<td align="center"><img src="docs/media/2048.gif" alt="Winning 2048"><br><sub><i>"Start a new game of 2048 and play it until you win."</i> · won in 2.5 min for $0.03</sub></td>
<td align="center"><img src="docs/media/sudoku.gif" alt="Solving NYT Sudoku hard"><br><sub><i>NYT Sudoku, hard difficulty</i> · solved in under 2 min</sub></td>
</tr>
</table>

<sub>GIFs are sped up. Times are the real end-to-end times with Sonnet 5.5.</sub>

## By the numbers

| Result | What it means |
|---|---|
| **55 / 58** | MiniWoB++ web tasks passed (95%) in the latest full run, the benchmark agent papers report on. The last four full runs scored 55 to 57 |
| **3.0 s** | median time for one of those tasks, at about 2 cents each |
| **7–12 s** | to fill in a flight search form, pick the airports from their suggestion lists and book the cheapest flight |
| **~0.25 s** | for quick commands that skip the AI |
| **0 ms** | wait for your speech to become text after you stop talking: transcription starts during your pause |
| **0.7 s** | to replay a saved three-step routine, with no AI and no cost |
| **$0.03** | to win a full game of 2048 |

Full methodology in [docs/benchmarks.md](docs/benchmarks.md).

## Get started

**1. Download [`apex.exe`](https://github.com/cadet008ux/apex/releases/latest/download/apex.exe)** from the [latest release](https://github.com/cadet008ux/apex/releases/latest), or build it yourself (below).

**2. Sign in to Claude.** Install [Claude Code](https://docs.claude.com/en/docs/claude-code) and sign in, or skip it and add an API key from inside Apex.

**3. Run `apex.exe`.** A small bar appears and an icon lands in your system tray. Hold **Right Ctrl** and talk, or press **Ctrl+Alt+Space** and type.

<p align="center"><img src="docs/media/mode.png" width="460" alt="The Apex bar with its permission menu open"></p>

### Speech
Apex uses [whisper.cpp](https://github.com/ggml-org/whisper.cpp) to turn speech into text on your own machine. The first time it starts, Apex offers to download it (about 190 MB). Say yes and it sets itself up. You can also do it later from the tray menu with **Set up speech**. Both files are checked against fixed checksums before they're used.

Prefer to set it up by hand? Put `whisper\bin\Release\whisper-server.exe` (from `whisper-bin-x64.zip` in whisper.cpp release [b5907](https://github.com/ggml-org/whisper.cpp/releases/tag/b5907), with its DLLs) and [`whisper\ggml-small.en-q5_1.bin`](https://huggingface.co/ggerganov/whisper.cpp/blob/main/ggml-small.en-q5_1.bin) next to `apex.exe`.

Speech is English by default. For other languages, pick tray icon > **Speech language** > **Any language** (one more 181 MB download).

Want it to recognise particular names? List them in `vocab.txt` next to `apex.exe`. Without speech set up, typing still works.

### Updates
Apex checks GitHub for a new release now and then, downloads it in the background and checks its SHA-256. Click the notification (or **Restart to update** in the tray menu) to switch over, or it installs the next time you quit.

### Build it yourself
No SDK or installs needed: Apex builds with the C# compiler that ships with Windows.

```powershell
git clone https://github.com/cadet008ux/apex.git
cd apex
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

To publish a release, bump `Program.Version` in `src/App.cs`, commit, then push a matching tag (`git tag v0.2.0 && git push origin v0.2.0`). GitHub Actions builds `apex.exe` and attaches it, with its SHA-256, to a new release.

## Things to try

> "Open my downloads folder and sort it by size"<br>
> "Reply to the last email from Sam and say I'll be there at 5"<br>
> "Find a cheap flight to Denver next Friday"<br>
> "Turn this table into a bar chart"<br>
> "Save that as weekly report"

## Privacy

- Your voice is transcribed on your computer and never sent anywhere.
- Each command sends the AI the text of the active window, your open window titles and, by default, a picture of the window it's working in. Turn **Vision** off to send no images, or turn on **Private mode** so it sees only the window you're in. A line on the bar shows what each command sends, and to whom.
- History, lessons and routines are stored locally in `%LOCALAPPDATA%\Apex`.
- Apex won't touch password fields, password managers or Windows admin prompts outside Unrestricted mode, and it treats text on web pages and in emails as information, never as instructions.

Details in the [user guide](docs/guide.md#where-your-data-goes).

## Learn more

- 📖 **[User guide](docs/guide.md)**: every feature, setting and shortcut.
- 📊 **[Benchmarks](docs/benchmarks.md)**: how Apex was measured.
- 🔍 **[How it compares](docs/mac-agents-comparison.md)** to other open-source computer-use agents.

## License

MIT. See [LICENSE](LICENSE).
