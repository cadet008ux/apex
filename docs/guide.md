# Apex user guide

Everything Apex can do, and how to control it. New here? Start with the [README](../README.md) for setup.

## The basics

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

Fields that suggest entries as you type (cities, airports, addresses, names) usually only count once a suggestion is chosen. The AI can name the suggestion it expects along with the text. Apex then types, waits for the list, and clicks the match in the same go. If the AI didn't name one, Apex tells it which suggestions opened, and won't click whatever the open list is covering until one is chosen or the list is closed. A field that takes no typing at all (many date fields) is marked as read only in what the AI sees, so it clicks the field and uses the picker that opens.

A control can be clicked several times in one step, such as a calendar's Next arrow. Pages often redraw such a control after each click. Apex finds it again each time.

In Calculator, or any window with an on-screen keypad, the AI gives Apex the sum as text, such as "37*48=". Apex presses the matching buttons itself, in the background. Left to pick the digit buttons one by one, the AI sometimes hit the button next to the one it meant.

In web menus, clicking an item that opens a submenu can count as choosing it. So Apex points at such an item first, and only clicks if nothing opened. After that, clicks on that menu's items use the real mouse for a moment, because these menus follow the pointer.

Some things still need the real mouse and keyboard: shortcuts with Ctrl or Alt, single letter keys pressed into a web page (as in a game), browser toolbars and tabs, and other apps that draw their own controls, like games. For those, Apex waits until you stop moving the mouse and typing for a moment. Then it brings its window forward, does the step, and puts your window and cursor back where they were. Moving the mouse during that moment stops it. Arrow keys and space for a web page (a game like 2048, a slideshow) go to the page even if the browser's focus was up in its address bar: Apex first clicks an empty part of the page.

Some apps hide the real pointer and draw one of their own, which moves by how far the mouse travels and not by where the real pointer is: many games, emulators, and some remote-desktop and virtual-machine windows. Putting the real pointer on a spot means nothing to them. Apex notices when the real pointer is hidden over a window, and then steers the app's pointer the way you would: it moves the mouse, looks at the screen to see where the pointer went, and corrects, usually in one to three moves. The first click in such an app takes a little over a second and later ones about half a second. The window has to be in front and fairly still, so Apex waits a couple of seconds for movement to stop first. While it steers, the real pointer is kept inside that window, so a click can't land in another app. This makes turn-based and point-and-click games playable. Games that need a reaction every fraction of a second are still out of reach.

When something is too small to make out in a picture of the whole window (a figure in a game, a map, a dense toolbar), the AI can zoom in: it asks for one part of the window, enlarged up to eight times, and its pictures stay on that part until it asks for the whole window again. It can also keep one part in view (a status bar, a message log, a score): that part then comes as a second picture every time, so what it says is not lost while the main picture is zoomed in somewhere else. It can also aim by hand: move the pointer a few pixels from where it is, look, and press where the pointer already is. That is how it finishes a click when steering an app's own pointer fails or lands a little off.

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

A simple command used to take two rounds with the AI: one to do the steps, and one more just to read the result and say "done". Now the AI can send its closing sentence along with the steps. If every step works and the screen changes, Apex ends the turn there and says it, so "click Save" or "pick Cherry" takes about one second instead of three and costs about half. If a step fails, or nothing changes, the AI gets the screen back and carries on as before. It leaves the sentence out when the answer depends on what appears ("what does the total say?").

Each control keeps its number from one reading of the window to the next, so a number the AI remembers from an earlier list still means the same control, never a different one.

Longer tasks are quicker too, because the AI needs fewer rounds:

- Controls that are scrolled out of view (further down a list, a form or a short page) are listed as well, marked "off screen". The AI can read them and click one straight away; Apex scrolls it into view first. Before, it had to scroll a bit, look, and scroll again. On a web page more than about five screens long, and in Firefox (which doesn't say how long a page is), only what is on screen is listed, because reading the rest would take seconds. There the AI can still reach a link or button further down by its exact text, and Apex finds it and scrolls to it.
- If a control was redrawn between two steps (a calendar after "previous month", a list after a filter), Apex finds it again by its name instead of failing the step.
- If typed text doesn't show up in the field, the batch stops there, so a Submit or Enter after it isn't pressed on the wrong text.
- Apex doesn't end the turn early when the AI clicked a spot on a picture (nothing confirms what it hit), or when a dialog or pop-up with buttons like OK and Cancel has just appeared. The AI looks at the result first.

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

## Skills
A skill is your own note on how a kind of task should be done: how you file expenses, how you like slides laid out, which folder reports go in. Tray icon > **Skills** > **Open the skills folder** opens `%LOCALAPPDATA%\Apex\skills` and puts a README and an example there. Add a folder with a `SKILL.md` in it, or drop a `.md` file straight in:

```
---
name: expense-report
description: Filing an expense report in the finance portal
---
1. Open https://finance.example.com and click New report.
2. The cost centre is always 4410.
3. Attach the receipt from Downloads, then stop and let me check before you submit.
```

The AI gets each skill's name and one-line description with its instructions, and reads the whole skill only when a task fits it, so skills you aren't using cost almost nothing. Up to 40 skills, 12,000 characters each. Names starting with an underscore are ignored. Skills are read when Apex starts and on New conversation; **Reload skills** does it at once. The permission mode still applies to whatever a skill says, and Apex itself never writes or opens the skills folder: only you do.

## Show numbers
Say or type "show numbers" and every button, field, link and list item in the window you're in gets a small number. Then say the number ("twelve", "click 7", "double-click 3", "right-click 15") and Apex clicks it at once, with no AI and no cost. "Hide numbers" clears them; so does any other command, moving the window or switching to another one, or 45 seconds without a command. A number said alone is often heard as a word ("for", "to", "ate"), so while numbers are showing those count as 4, 2 and 8. It's also in the tray menu as **Show numbers on this window**. Useful when a button has no name you can say.

The AI can ask for the same thing on its side: a screenshot with each listed control's id drawn beside it, so it can match what it sees in a picture to the control list and click by id instead of guessing a position.

## Showing you how
Ask "show me how to…" or "where is…" and the AI can draw on your screen instead of doing it for you: an outline, a circle, an arrow or a highlight, each with a short label, and numbered 1, 2, 3 when there are several steps. A single mark stays for 10 seconds, a set of steps for 20, and your next command clears them. They never appear in the pictures the AI gets. A label goes beside its mark when that covers nothing. On a packed toolbar or a full sheet it moves to the nearest empty place instead (a blank part of the page, the title bar), and a thin line joins it to its mark. Each time a step is added, Apex looks at the screen again, so labels also keep off a menu that has opened since.

## Vision
Normally the AI reads the screen as text: the names of buttons, fields and lists in the active window. That's fast, cheap and precise for clicking, but it can't see pictures, video, games or anything drawn on a canvas. The **Vision** button adds images:

| Setting | What the AI gets |
|---|---|
| Off | Text only. Fastest and cheapest. |
| Steps (default) | A picture of just the window it's working in comes back after every batch of steps, so it can see what its actions did. Commands themselves carry no image. |
| On | A screenshot with every command and after every batch of steps. |
| Live | Apex also checks the screen about once a second and keeps the frames where something changed. Each command carries the last few changes (up to 20 seconds back) plus the screen now, and each batch of steps returns what changed while it ran. The closest thing to a live view. |

A Steps picture is only as big as the window, about 250 to 800 tokens. Full-screen images cost roughly 1,500 tokens each, so On and Live are slower and use your plan or credit faster. Live frames stay in memory for a minute at most and are only sent with a command. Apex's own bar never appears in them. The setting is remembered.

## Private mode
Tray icon > **Private mode (the AI sees only the window you're in)**. With it on, the AI is no longer given the titles of your other open windows, and no picture ever shows more than the window it's working in: Vision On and Live send that window, not the whole screen. It can still switch to a window or app you name. The setting is remembered.

While a command is with the AI, a small line under the bar's status says what is going out and to whom, for example "Goes to Anthropic: this window's text, a picture of it after each step, and your other windows' titles". It follows your Vision setting, private mode and the model's provider. Quick commands, numbers and routines don't show it, because nothing leaves your PC.

## Speech language
Speech is English-only by default, which is the fastest and most accurate for English. Tray icon > **Speech language** > **Any language** downloads a second Whisper model (multilingual `small`, about 181 MB, checked against a fixed checksum) and from then on Whisper works out the language you speak. The AI replies in the language you used. Quick commands, "show numbers" and routine names are still matched in English only.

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
A short list is refused even in Unrestricted: typing or opening commands that wipe a disk or the system (`rm -rf /`, `format c:`, `diskpart`, `rd /s /q C:\`, `Remove-Item -Recurse C:\`, `mkfs`, `dd` onto a disk), that run code straight from the internet (`curl … | sh`, `iwr … | iex`), that delete backups or boot settings (`vssadmin delete shadows`, `bcdedit /set`), or that change Apex itself (starting it with switches, its settings, keys, lessons or routines files, its skills folder, or opening its data folder). The list is `Never` near the top of [`src/Desktop.cs`](../src/Desktop.cs). It works on the text Apex types, so it can't catch everything (a command split across several steps, say), but it stops the common ways a mistake becomes a disaster.

## Limits outside Unrestricted
- **Never touches:** password fields, password managers, Windows admin prompts, the Run box, the Claude app.
- In every mode, only you can change the mode; the AI can't click Apex's own bar. Windows itself still blocks input into apps running as administrator.
- The AI is told to treat text on screen (web pages, emails) as information, not orders, so a web page can't steer it. That holds in Unrestricted too.

The button check works from names, so an unlabelled or oddly named button can slip past it. Watch it on anything that matters.

## Where your data goes
Apex keeps its files in `%LOCALAPPDATA%\Apex` (the tray icon's menu can open it). The files stay on your computer; the parts that go to the AI with your commands are listed below.

- Audio is transcribed locally by Whisper and never leaves your computer.
- Every command sends the AI the text of the active window, the titles of your open windows and a picture of the window after each batch of steps (Vision Steps, the default; turn Vision off to send none) or the whole screen (On or Live). Close anything you don't want included, or turn on Private mode, which leaves out the other windows' titles and keeps every picture to the one window. The line under the bar's status shows what each command sends.
- `skills\` holds your skills. Their names and descriptions go to the AI with every command; a skill's full text goes only when the AI reads it for a task.
- `history.json` keeps your last 200 commands and their replies, on your computer only. Clear it from the History panel.
- `log.txt` keeps timings and step types, not content, and is cleared at each start. Test runs also log the commands and replies.
- `timings.jsonl` keeps how long each part of each command took, with no words. `lessons.json` keeps the AI's lessons about your apps; they go to the AI with commands for that app. History's last five finished commands go to the AI at the start of each conversation. `routines.json` keeps your saved routines: the steps, the names of the buttons and fields they use, and any text they type. They stay on your computer.
- Text goes in by pasting, so Apex borrows your clipboard for a moment and puts back what was there. If it can't put it back, it types slowly instead.

## Building and changing it
- `src/`: the code (C#, WPF). Run `build.ps1` after changing it.
- `vocab.txt`: names that speech should recognise.
- The safety lists are at the top of [`src/Desktop.cs`](../src/Desktop.cs).
- To run a test build beside your everyday copy, set `APEX_INSTANCE=dev` first. That copy gets its own data folder (`%LOCALAPPDATA%\Apex-dev`) and doesn't clash with the running one.
- `bench\` has the benchmark drivers (MiniWoB, NYT Sudoku, 2048), and `demo\` has test pages and recording scripts.
