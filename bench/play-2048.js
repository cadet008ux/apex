// Has Apex play 2048 (play2048.co) to a win in its own Chrome window (temporary profile), recording that window.
// Apex must be running with: apex.exe --mute --serve <bench\work>
// Usage: node bench\play-2048.js
// Output: showcase\video\2048.mp4 and bench\2048-results.json.
const fs = require('fs'), path = require('path'), { spawn } = require('child_process');
const WORK = path.join(__dirname, 'work'), PROFILE = path.join(WORK, 'chrome-profile'), OUT = path.join(__dirname, '..', 'showcase', 'video');
const sleep = ms => new Promise(r => setTimeout(r, ms));

async function main() {
  fs.mkdirSync(OUT, { recursive: true });
  for (const f of ['cmd.json', 'done.json', 'started']) try { fs.unlinkSync(path.join(WORK, f)); } catch { }
  // Keeps drawing while other windows cover it, so Apex can read it and the recorder can film it.
  const chrome = spawn('C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', ['--user-data-dir=' + PROFILE, '--remote-debugging-port=9333',
    '--no-first-run', '--no-default-browser-check', '--disable-features=Translate,CalculateNativeWinOcclusion', '--disable-backgrounding-occluded-windows',
    '--disable-renderer-backgrounding', '--window-size=1120,960', '--window-position=40,20', 'about:blank'], { stdio: 'ignore' });
  let list; for (let i = 0; i < 60 && !list; i++) { try { list = await (await fetch('http://127.0.0.1:9333/json')).json(); } catch { await sleep(250); } }
  const page = list.find(t => t.type === 'page');
  const ws = new WebSocket(page.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
  let id = 0; const waiting = new Map();
  ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id && waiting.has(m.id)) { waiting.get(m.id)(m); waiting.delete(m.id); } };
  const send = (method, params = {}) => new Promise(r => { const n = ++id; waiting.set(n, r); ws.send(JSON.stringify({ id: n, method, params })); });
  const js = async expr => { const r = await send('Runtime.evaluate', { expression: expr, returnByValue: true }); return r.result && r.result.result ? r.result.result.value : undefined; };

  await send('Page.navigate', { url: 'https://play2048.co/' });
  for (let i = 0; i < 100; i++) { if (await js("document.readyState==='complete'")) break; await sleep(200); }
  await sleep(3000);
  // A title of its own, so Apex picks this window and not another 2048 tab.
  const title = '2048 game';
  await js(`document.title=${JSON.stringify(title)}; setInterval(()=>{ if(document.title!==${JSON.stringify(title)}) document.title=${JSON.stringify(title)}; }, 500); 1`);
  await sleep(800);

  const file = path.join(OUT, '2048.mp4'), stop = file + '.stop'; try { fs.unlinkSync(stop); } catch { }
  const say = 'Start a new game of 2048 and play it until you win.';
  fs.writeFileSync(path.join(WORK, 'cmd.json'), JSON.stringify({ say, window: title, limit: 1200000 }));
  const started = path.join(WORK, 'started'); while (!fs.existsSync(started)) await sleep(50); fs.unlinkSync(started);
  const rec = spawn(path.join(WORK, 'winrec.exe'), [title, file, '20'], { stdio: ['ignore', 'inherit', 'inherit'] });
  const done = path.join(WORK, 'done.json'); while (!fs.existsSync(done)) await sleep(200);
  await sleep(3000); fs.writeFileSync(stop, ''); await new Promise(r => rec.on('exit', r));
  const d = JSON.parse(fs.readFileSync(done, 'utf8')); fs.unlinkSync(done);
  // The game's own verdict.
  const text = String(await js('document.body.innerText') || '');
  const score = (text.match(/SCORE\s*(\d+)/i) || [])[1], won = /you win/i.test(text);
  const r = { won, score: score ? +score : null, ms: d.ms, turns: d.turns, cost: d.cost, timedOut: d.timedOut, say, reply: d.reply, video: file };
  fs.writeFileSync(path.join(__dirname, '2048-results.json'), JSON.stringify(r, null, 1));
  console.log(`${won ? 'WON' : 'NOT WON'} score=${score}  ${(d.ms / 1000).toFixed(1)} s  turns=${d.turns}  cost=$${(+d.cost).toFixed(3)}${d.timedOut ? ' (timed out)' : ''}\n   ${String(d.reply).replace(/\s+/g, ' ').slice(0, 400)}`);
  fs.writeFileSync(path.join(WORK, 'cmd.json'), JSON.stringify({ say: 'quit' }));
  ws.close(); chrome.kill();
}
main().catch(e => { console.error(e); process.exit(1); });
