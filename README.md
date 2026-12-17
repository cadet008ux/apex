# Apex

Talk to your Windows PC and Claude does the work: clicking, typing and moving through apps for you. Apex is a Windows take on OpenAI's Skydive. It runs on your Claude Code login, or on an API key from Anthropic or another AI provider.

Hold a key, say "open the invoice in Excel and total column D", and Apex reads the screen, plans the steps and carries them out, usually without taking over your mouse.

## What you need
- Windows 10 or 11 (64-bit).
- [Claude Code](https://docs.claude.com/en/docs/claude-code), installed and signed in. Or skip it and use an API key (see [Models with an API key](#models-with-an-api-key)).
- For speech: [whisper.cpp](https://github.com/ggml-org/whisper.cpp) and a Whisper model (see [Setting up speech](#setting-up-speech)). Without them you can still type commands.

Nothing else needs installing. Apex is built with the C# compiler that ships with Windows.

## Getting started
1. Clone or download this repository.
2. In the repository folder, run `build.ps1` in PowerShell. It creates `apex.exe` next to it:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   ```
3. Set up speech (optional, below).
4. Run `apex.exe`. A small bar appears at the edge of the screen, and an icon appears in the system tray. If Claude Code isn't signed in, the bar shows **Sign in to Claude**.

### Setting up speech
Apex turns speech into text locally with whisper.cpp, so your voice never leaves your computer. It looks for these files in a `whisper` folder next to `apex.exe`:

```
whisper\bin\Release\whisper-server.exe   (and the DLLs that come with it)
whisper\ggml-small.en-q5_1.bin
```

- **whisper.cpp:** download the Windows x64 build (`whisper-bin-x64.zip`) from the [whisper.cpp releases page](https://github.com/ggml-org/whisper.cpp/releases) and unzip it into `whisper\bin`, so the files are in `whisper\bin\Release`.
- **Model:** download `ggml-small.en-q5_1.bin` from [Hugging Face](https://huggingface.co/ggerganov/whisper.cpp/tree/main) into `whisper`.

`vocab.txt`, next to `apex.exe`, lists names that speech should recognise (app names, people, companies). Edit it to suit you.

## Using it

| To do this | Do this |
|---|---|
| Talk | Hold Right Ctrl, or tap it and pause when you're done |
| Type instead | Press **Ctrl+Alt+Space** from anywhere (or click the box in the bar). Esc closes it again |
| Correct it mid-task | Just talk; it pauses while you do, and your new words replace the old plan |
| Pause it | Say "wait" or "hold on". Its steps freeze where they are until you say "go on" (or give it something else to do) |
| Quick commands | "Scroll down", "next tab", "zoom in", "press ctrl t", "type hello", "open github.com", "open Excel", "again". These run at once with no AI (see below) |
| Stop | Esc twice, or say "stop" |
| Take over | Move the mouse while it is clicking or typing (not in Full control) |
| Switch model or permissions | Click the buttons at the bottom of the bar, or right-click the tray icon |
| Use a different talk key | Tray icon > Talk key: Right Ctrl (default), Right Alt, Right Shift, or the mouse back or forward button |
| Start Apex with Windows | Tray icon > Start with Windows. It starts hidden in the tray |
| See what it did | Click History and hover over a command: every step it took, in order |
| Run an earlier command again | Click History, or press Up/Down in the text box, or tray icon > Run again |
| Save a command to repeat it with no AI | After it's done, say "save that as morning report". Then say "morning report" (or "run morning report") any time. See Routines below |
| Start a new conversation | Click New, say "new conversation" or "start over", or tray icon > New conversation. Earlier commands are forgotten; usage totals and history stay |
| Hide the bar | Click Hide, or click the tray icon. Right Ctrl still works and brings it back |

## Own cursor
Apex works in the background by default, so you keep your mouse and keyboard while it works. It stays in the window you were in when you asked, even if you switch to something else. It presses buttons, ticks boxes, picks list items, fills in text fields and scrolls through Windows' accessibility controls or messages sent straight to that window. Your cursor doesn't move and your window stays in front. Its screenshots show its own window even when that window is behind yours.

After each step it waits only until the window stops changing, rather than a fixed time: usually about a tenth of a second, longer while an app is busy or a page is still loading (up to 2.5 seconds). Typing goes in as one block where it can, or as packets of keystrokes when it has to use the real keyboard.

Web pages in Chrome, Edge and Brave, and apps built the same way (VS Code, Slack, Discord), also take clicks at a spot (x,y), drags, scrolling and keys such as Tab, Enter, Esc and the arrows in the background, sent straight to the page. Text typed into their fields goes in as keystrokes, also in the background, so suggestion lists and search-as-you-type boxes react the way they do for you. Apex reads the field back afterwards, and fixes it if a letter went astray.

In web menus, clicking an item that opens a submenu can count as choosing it. So Apex points at such an item first, and only clicks if nothing opened. After that, clicks on that menu's items use the real mouse for a moment, because these menus follow the pointer.

Some things still need the real mouse and keyboard: shortcuts with Ctrl or Alt, single letter keys pressed into a web page (as in a game), browser toolbars and tabs, and other apps that draw their own controls, like games. For those, Apex waits until you stop moving the mouse and typing for a moment. Then it brings its window forward, does the step, and puts your window and cursor back where they were. Moving the mouse during that moment stops it. Arrow keys and space for a web page (a game like 2048, a slideshow) go to the page even if the browser's focus was up in its address bar: Apex first clicks an empty part of the page.

Tray icon > **Mouse and keyboard** picks how it works. The choice is remembered:

| Choice | What it does |
|---|---|
| Own cursor (default) | Works in the background as above. Your mouse and keyboard stay yours. |
| Shared | Uses your real mouse and keyboard for everything. Move the mouse to take over and stop it. |
| Full control | Uses your real mouse and keyboard for everything, and keeps going if you bump the mouse. Only Esc twice or saying "stop" stops it. |

You can also say "take full control" (or "you can have the mouse") to switch to Full control, and "give me back the mouse" to go back to Own cursor.

## Quick commands
Short, plain commands skip the AI and run straight away, in about a quarter of a second instead of a few seconds, and cost nothing:

| Say or type | Does |
|---|---|
| scroll down / up / left / right, scroll down a bit, scroll down a lot, scroll down 3 times | scrolls the window it works in |
| page down, page up, scroll to the top / bottom | Page Down, Page Up, Ctrl+Home, Ctrl+End |
| next tab, previous tab, new tab, close this tab, reopen tab | Ctrl+Tab, Ctrl+Shift+Tab, Ctrl+T, Ctrl+W, Ctrl+Shift+T |
| zoom in, zoom out, reset zoom, full screen | Ctrl+=, Ctrl+-, Ctrl+0, F11 |
| go back, go forward, refresh | Alt+Left, Alt+Right, F5 |
| copy, paste, cut, undo, redo, select all, save | the usual shortcuts |
| press ctrl t, hit enter twice, press the escape key | those keys |
| type hello world, type "see you at 5, ok" and press enter | types it. Put longer text in quotes; "type a reply to Sam…" goes to the AI |
| open github.com, go to youtube dot com | opens the site |
| open Excel, open the downloads folder | an installed app named outright, or Downloads, Documents, Desktop, Pictures, Music, Videos |
| switch to Excel | brings an open window to the front |
| again, a little more | repeats the last quick command within 20 seconds (half as far, for "a little more") |

Anything else, or anything said while the AI is working, goes to the AI as usual. The AI is told which quick commands ran, with your next command. They follow the permission mode like any other step.

## Speed
Steps start the moment the AI finishes writing each one, while it is still writing the rest, so the first click comes a few hundred milliseconds sooner. Tray icon > **Start steps while the AI writes them** turns this off.

Speech starts being turned into text as soon as you pause for about a third of a second, while you might still go on. If you don't, that text is used and is ready the moment you let go of the key (or the pause ends your turn), instead of half a second or so later. If you go on talking, it's thrown away and the next pause tries again.

Apex times every command: reading the screen, waiting on the AI (when its reply starts, how long it spends writing each batch of steps), and running the steps. Tray icon > **Speed report** shows the last 50 commands in Notepad. The figures are kept in `timings.jsonl` (times and counts only, no words).

## When it gets stuck
If three batches of steps in a row change nothing on screen, or the AI sends the same steps three times, Apex tells it to stop repeating and try another way. On Haiku or Sonnet it also hands the rest of that command to the next model up (Haiku to Sonnet, Sonnet to Opus), then goes back to your model afterwards. It doesn't switch while your plan's 5-hour limit is above 85%.

## Checked clicks
When the AI clicks a spot on a screenshot (x,y) rather than a listed control, it also says what it is aiming at. Before clicking, Apex reads what is really under that spot. If it's something else, but a control with that name is close by, Apex clicks the centre of that control instead and tells the AI. Close by means within about 150 pixels of a blank spot, or 40 pixels if the spot is on a different button or item. If a different named control is there and none nearby fits, nothing is clicked and the AI is told what is there. If it sends the same step again, the click goes ahead. Spots with nothing named on them, like pictures, games and canvases, can't be checked, so those clicks go ahead.

## Typing in the right place
A typing step that names no field goes wherever the keyboard focus is. In a browser that is sometimes the address bar, which would turn the text into a web search and load another page. If focus is in the address bar and the AI didn't just put it there (Ctrl+L, Alt+D, F6, Ctrl+T), the step is stopped and the AI is told to name the field.

When Apex asks before a risky click, it also outlines the button it means on screen.

## Keeping the bar out of the way
The bar stays on top of other windows, but the AI's screenshots leave it out, so the AI can pick something that is hidden under it. Before a step clicks, types, points or scrolls at a spot under the bar (or under History or another of Apex's panels), the bar moves to a free spot on that screen: the opposite edge first, then a corner. It comes back to its place 3 seconds after the command ends, unless you've dragged it somewhere else in the meantime. If no spot is free, it hides until then.

## Checking before "done"
If the AI's last batch of steps clicked, typed or pressed keys but changed nothing on screen, and it then tries to finish, Apex asks it once to check that the task really worked before it says so. Typed text is already read back from the field after every typing step.

## Routines
After a command finishes, say "save that as" and a name ("save that as weekly report"). Apex keeps the steps it took. It finds each button and field again by its type and name, not by its position, so a moved or resized window doesn't matter. Saying the name, or "run" and the name, does the same steps again at once, with no AI and no cost. If a step can't be done (a button is missing, say), the AI takes over from there with the original request. Tray icon > **Routines** lists them and can forget them; so does saying "forget the routine weekly report". Commands that dragged something, or clicked a control with no name, can't be saved. Routines follow the permission mode like any other step. They're kept in `routines.json`.

## 2048

Ask Apex to play 2048 and the AI opens the game, then hands it to Apex's own player (the `play2048` step) instead of choosing each move itself. Apex finds the 4 by 4 board in a picture of the window, learns each tile color once by reading its number (OCR), and picks every move with an expectimax search (the approach of nneonneo's 2048 AI). It plays about 7 moves a second and stops at the 2048 tile (or plays on, with keep_going). In Chrome it works in the background; in other browsers it borrows the keyboard. A recorded win: 1006 moves in 141 s, score 20,468, 4 AI turns and $0.03 (`node bench\play-2048.js`, with Apex in `--serve` mode).

## Reading text from pictures
Some windows don't describe their buttons to Windows: games, canvases, pictures, remote desktops and some web pages. When a window lists fewer than four controls, Apex reads the words in a picture of it with Windows' own text recognition, locally, and gives the AI each phrase with its position. The AI can then click words without being sent an image. It can also ask for this on any window. Clicks aimed at a word it read are checked against those words like other clicks.

## Lessons
When the AI works out something about an app that will make it quicker next time ("in this game, type the number after clicking the square"), it saves it as a lesson. Lessons come back with your commands whenever it works in that app, up to 8 per app. You can also ask it to remember how you like something done. Things that hold everywhere ("sign my emails Sam", "use metric") are kept as preferences, up to 12, and go with every command.

At the start of each new conversation, the AI also gets your last five finished commands, from History, so "do that again" and "like last time" still make sense. They're kept in `lessons.json`; tray icon > **Forget saved lessons** clears them.

## Vision
Normally the AI reads the screen as text: the names of buttons, fields and lists in the active window. That's fast, cheap and precise for clicking, but it can't see pictures, video, games or anything drawn on a canvas. The **Vision** button adds images:

| Setting | What the AI gets |
|---|---|
| Off | Text only. Fastest and cheapest. |
| Steps (default) | A picture of just the window it's working in comes back after every batch of steps, so it can see what its actions did. Commands themselves carry no image. |
| On | A screenshot with every command and after every batch of steps. |
| Live | Apex also checks the screen about once a second and keeps the frames where something changed. Each command carries the last few changes (up to 20 seconds back) plus the screen now, and each batch of steps returns what changed while it ran. The closest thing to a live view. |

A Steps picture is only as big as the window, about 250 to 800 tokens. Full-screen images cost roughly 1,500 tokens each, so On and Live are slower and use your plan or credit faster. Live frames stay in memory for a minute at most and are only sent with a command. Apex's own bar never appears in them. The setting is remembered.

## Tray icon
Apex lives in the system tray (the dot with a microphone). Its colour follows the bar: grey when idle, green while listening, orange while working, amber when it needs you. Click it to show or hide the bar; right-click for the model, permissions, recent commands, voice, the data folder and Quit. While the bar is hidden, a notification pops up when a command finishes, and the bar comes back by itself whenever it needs an answer.

## Signing in
Apex uses your Claude Code login, or an API key (see below). If Claude Code is signed out and there's no Anthropic key, the bar says so when it starts (or after a command fails to authenticate) and shows **Sign in to Claude**. Click it, finish in your browser, and Apex reconnects by itself. If Claude Code stops unexpectedly, Apex restarts it; after three stops in a minute it asks you to restart Apex instead.

## Models
Haiku 5.5 is the lightest, Sonnet 5.5 is the default, Opus 5.5 suits long or tricky tasks, and Fable 5.2 is the most capable and uses your plan fastest. A change applies from your next command and is remembered.
## Models with an API key
Click the model button, then **+ Add a model with an API key**.
- **Anthropic:** paste your key once and every Claude model in the list runs on it, with no Claude login. "Forget key" goes back to the login.
- **OpenAI, Google Gemini, OpenRouter, Groq, xAI, Mistral, DeepSeek:** paste the key, then type a model name or click **List models** to pick from what your key can use. Choose one that supports tool calling; one that reads images can also use screenshots.
- **Custom:** any other OpenAI-compatible API. Give its address ending in `/v1`.

Apex checks the key before saving. Added models appear in the list with a **Remove** button. The usage line shows tokens for these, since each provider bills differently. Keys are saved in `%LOCALAPPDATA%\Apex\keys.json`, encrypted so only your Windows account can read them.

## Usage
The line at the bottom of the bar shows what your last command cost, the total since you opened Apex, and how full your plan's 5-hour and weekly limits are. Costs are what it would be at API prices; your plan covers it until you reach a limit. The percentages count all your Claude use. The line turns amber at 80%, or when paid extra credits are being used.

## Permissions
| Mode | What happens |
|---|---|
| Look only | Reads the screen and points things out. Can switch windows and scroll, never clicks or types. |
| Ask every time | Lists the steps and waits for a yes before each batch. Risky steps ask again. |
| Ask if risky (default) | Asks before sending, deleting, paying and similar. |
| Auto | Sends and submits without asking. Still asks to delete, pay, install, accept terms or use a terminal. |
| Unrestricted | Never asks and nothing is off limits: passwords fields, terminals, the Run box, any app. Does exactly what you say. |

Auto and Unrestricted turn the button amber. Auto goes back to Ask if risky when you restart; Unrestricted is remembered. Nothing gets a second look before it happens, so stay close to the keyboard: **Esc twice or saying "stop" stops it in every mode. So does grabbing the mouse while it is using your real mouse.**

## Your own tool servers
Apex can use tool servers you already have (MCP servers for mail, calendar, files and the like) alongside the screen. Put them in `mcp-servers.json` in Apex's data folder, in the usual form:

```json
{ "mcpServers": { "files": { "command": "npx", "args": ["-y", "@modelcontextprotocol/server-filesystem", "C:\\Users\\you\\Documents"] } },
  "allowTools": ["mcp__files__read_file", "mcp__files__list_directory"] }
```

`allowTools` is optional: it limits which of their tools the AI may call. Without it, it may call all of them. They're picked up when Apex starts and on New conversation. They work with Claude models only, not with API-key models from other providers. Apex can't see or confirm what these tools do, so it tells the AI to ask you before anything that sends, deletes, pays or changes something (except in Unrestricted). Only add servers you trust.

## Letting other AI agents use Apex
Other AI tools you run, like Claude Code or Cursor, can hand Apex a task ("open the invoice in Excel and total column D") and get its reply back. This is off until you turn it on: tray icon > **Other AI agents** > **Let other AI agents give Apex tasks**. Apex then listens on `http://localhost:47800/mcp` (a test copy uses 47801), for callers holding the secret token in `agent-token.txt` in its data folder. **Copy the Claude Code setup command** puts the line that connects Claude Code on your clipboard.

An agent's task runs exactly as if you had typed it, in your permission mode. Anything Apex would ask you, it asks you on the bar, never the agent, so an agent can't approve its own steps. The AI is told the request came from an agent. Agents also get `apex_look` (the active window, read only), `apex_status` and `apex_stop`.

## Never, in any mode
A short list is refused even in Unrestricted: typing or opening commands that wipe a disk or the system (`rm -rf /`, `format c:`, `diskpart`, `rd /s /q C:\`, `Remove-Item -Recurse C:\`, `mkfs`, `dd` onto a disk), that run code straight from the internet (`curl … | sh`, `iwr … | iex`), that delete backups or boot settings (`vssadmin delete shadows`, `bcdedit /set`), or that change Apex itself (starting it with switches, its settings, keys, lessons or routines files, or opening its data folder). The list is `Never` near the top of `src\Desktop.cs`. It works on the text Apex types, so it can't catch everything (a command split across several steps, say), but it stops the common ways a mistake becomes a disaster.

## Limits outside Unrestricted
- **Never touches:** password fields, password managers, Windows admin prompts, the Run box, the Claude app.
- In every mode, only you can change the mode; the AI can't click Apex's own bar. Windows itself still blocks input into apps running as administrator.
- The AI is told to treat text on screen (web pages, emails) as information, not orders, so a web page can't steer it. That holds in Unrestricted too.

The button check works from names, so an unlabelled or oddly named button can slip past it. Watch it on anything that matters.

## Where your data goes
Apex keeps its files in `%LOCALAPPDATA%\Apex` (the tray icon's menu can open it). The files stay on your computer; the parts that go to the AI with your commands are listed below.

- Audio is transcribed locally by Whisper and never leaves your computer.
- Every command sends the AI the text of the active window, the titles of your open windows and a picture of the window after each batch of steps (Vision Steps, the default; turn Vision off to send none) or the whole screen (On or Live). Close anything you don't want included.
- `history.json` keeps your last 200 commands and their replies, on your computer only. Clear it from the History panel.
- `log.txt` keeps timings and step types, not content, and is cleared at each start. Test runs also log the commands and replies.
- `timings.jsonl` keeps how long each part of each command took, with no words. `lessons.json` keeps the AI's lessons about your apps; they go to the AI with commands for that app. History's last five finished commands go to the AI at the start of each conversation. `routines.json` keeps your saved routines: the steps, the names of the buttons and fields they use, and any text they type. They stay on your computer.
- Text goes in by pasting, so Apex borrows your clipboard for a moment and puts back what was there. If it can't put it back, it types slowly instead.

## Building and changing it
- `src\`: the code (C#, WPF). Run `build.ps1` after changing it.
- `vocab.txt`: names that speech should recognise.
- The safety lists are at the top of `src\Desktop.cs`.
- To run a test build beside your everyday copy, set `APEX_INSTANCE=dev` first. That copy gets its own data folder (`%LOCALAPPDATA%\Apex-dev`) and doesn't clash with the running one.
- `bench\` has the benchmark drivers (MiniWoB, NYT Sudoku, 2048), and `demo\` has test pages and recording scripts.

## License
MIT. See [LICENSE](LICENSE).
