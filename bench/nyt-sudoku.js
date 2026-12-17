// Has Apex solve today's New York Times Sudoku puzzles in Chrome (temporary profile), timing and recording each one.
// Apex must be running with: apex.exe --mute --serve <bench\work>
// Usage: node bench\nyt-sudoku.js [easy medium hard]
const fs = require('fs'), path = require('path'), { spawn, execFileSync } = require('child_process');
const WORK = path.join(__dirname, 'work'), PROFILE = path.join(WORK, 'chrome-profile'), OUT = path.join(__dirname, '..', 'showcase', 'video');
const LEVELS = process.argv.length > 2 ? process.argv.slice(2) : ['easy', 'medium', 'hard'];
const sleep = ms => new Promise(r => setTimeout(r, ms));

async function main() {
  fs.mkdirSync(OUT, { recursive: true });
  for (const f of ['cmd.json', 'done.json', 'started']) try { fs.unlinkSync(path.join(WORK, f)); } catch { }
  const chrome = spawn('C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', ['--user-data-dir=' + PROFILE, '--remote-debugging-port=9333',
    '--no-first-run', '--no-default-browser-check', '--disable-features=Translate', '--window-size=1100,760', '--window-position=0,0', 'about:blank'], { stdio: 'ignore' });
  let list; for (let i = 0; i < 60 && !list; i++) { try { list = await (await fetch('http://127.0.0.1:9333/json')).json(); } catch { await sleep(250); } }
  const page = list.find(t => t.type === 'page');
  const ws = new WebSocket(page.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
  let id = 0; const waiting = new Map();
  ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id && waiting.has(m.id)) { waiting.get(m.id)(m); waiting.delete(m.id); } };
  const send = (method, params = {}) => new Promise(r => { const n = ++id; waiting.set(n, r); ws.send(JSON.stringify({ id: n, method, params })); });
  const js = async expr => { const r = await send('Runtime.evaluate', { expression: expr, returnByValue: true }); return r.result && r.result.result ? r.result.result.value : undefined; };

  const results = [];
  for (const level of LEVELS) {
    await send('Page.navigate', { url: 'https://www.nytimes.com/puzzles/sudoku/' + level });
    for (let i = 0; i < 100; i++) { if (await js("document.readyState==='complete'")) break; await sleep(200); }
    await sleep(4000);
    const title = 'NYT Sudoku ' + level;
    await js(`document.title=${JSON.stringify(title)}; setInterval(()=>{ if(document.title!==${JSON.stringify(title)}) document.title=${JSON.stringify(title)}; }, 500); 1`);
    await sleep(800);
    const w = await send('Browser.getWindowForTarget'); const b = w.result.bounds;
    // The visible window, inside Windows' invisible resize border.
    const x = b.left + 8, y = b.top, W = (b.width - 16) & ~1, H = (b.height - 8) & ~1;
    const say = 'Solve the puzzle.';
    fs.writeFileSync(path.join(WORK, 'cmd.json'), JSON.stringify({ say, window: title, limit: 900000 }));
    const started = path.join(WORK, 'started'); while (!fs.existsSync(started)) await sleep(50); fs.unlinkSync(started);
    const file = path.join(OUT, 'nyt-sudoku-' + level + '.mp4');
    const rec = spawn('ffmpeg', ['-y', '-loglevel', 'error', '-f', 'gdigrab', '-framerate', '30', '-draw_mouse', '1', '-offset_x', x, '-offset_y', y, '-video_size', W + 'x' + H,
      '-i', 'desktop', '-c:v', 'libx264', '-preset', 'ultrafast', '-crf', '20', '-pix_fmt', 'yuv420p', file].map(String), { stdio: ['pipe', 'ignore', 'inherit'] });
    const done = path.join(WORK, 'done.json'); while (!fs.existsSync(done)) await sleep(200);
    await sleep(3000); rec.stdin.write('q'); rec.stdin.end(); await new Promise(r => rec.on('exit', r));
    const d = JSON.parse(fs.readFileSync(done, 'utf8')); fs.unlinkSync(done);
    // The game's own verdict: its congratulations screen.
    const text = await js("document.body.innerText"); const solved = /congratulations|you solved|solved it|nice work|well done/i.test(text || '');
    const r = { level, solved, ms: d.ms, turns: d.turns, cost: d.cost, timedOut: d.timedOut, reply: d.reply, video: file };
    results.push(r); fs.writeFileSync(path.join(__dirname, 'nyt-sudoku-results.json'), JSON.stringify(results, null, 1));
    console.log(`${solved ? 'SOLVED' : 'NOT SOLVED'} ${level}  ${(d.ms / 1000).toFixed(1)} s  turns=${d.turns}  cost=$${(+d.cost).toFixed(3)}${d.timedOut ? ' (timed out)' : ''}\n   ${String(d.reply).replace(/\s+/g, ' ').slice(0, 300)}`);
  }
  fs.writeFileSync(path.join(WORK, 'cmd.json'), JSON.stringify({ say: 'quit' }));
  ws.close(); chrome.kill();
}
main().catch(e => { console.error(e); process.exit(1); });
