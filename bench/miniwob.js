// MiniWoB++ benchmark for Apex. Opens each task in a Chrome window with its own temporary profile,
// gives Apex the task's instruction as a typed command (fresh conversation each time), and records the
// page's own reward. Usage: node bench\miniwob.js <miniwob html folder> [task ...]
// Apex must be running with: apex.exe --mute --serve <bench\work>
const fs = require('fs'), path = require('path'), { spawn } = require('child_process');

const HTML = path.resolve(process.argv[2] || '');
const WORK = path.join(__dirname, 'work'), PROFILE = path.join(WORK, 'chrome-profile');
// The task set LLM agent papers commonly report on (no drag-and-drop or free drawing tasks).
const SET = ['book-flight', 'choose-date', 'choose-list', 'click-button', 'click-button-sequence', 'click-checkboxes', 'click-checkboxes-large',
  'click-checkboxes-soft', 'click-checkboxes-transfer', 'click-collapsible', 'click-collapsible-2', 'click-color', 'click-dialog', 'click-dialog-2',
  'click-link', 'click-menu', 'click-option', 'click-pie', 'click-scroll-list', 'click-shades', 'click-shape', 'click-tab', 'click-tab-2',
  'click-tab-2-hard', 'click-test', 'click-test-2', 'click-widget', 'count-shape', 'email-inbox', 'email-inbox-forward-nl', 'email-inbox-forward-nl-turk',
  'email-inbox-nl-turk', 'enter-date', 'enter-password', 'enter-text', 'enter-text-dynamic', 'enter-time', 'find-word', 'focus-text', 'focus-text-2',
  'grid-coordinate', 'guess-number', 'identify-shape', 'login-user', 'login-user-popup', 'multi-layouts', 'multi-orderings', 'navigate-tree',
  'search-engine', 'simple-algebra', 'simple-arithmetic', 'social-media', 'social-media-all', 'social-media-some', 'terminal', 'tic-tac-toe',
  'use-autocomplete', 'use-spinner'];
const TASKS = process.argv.length > 3 ? process.argv.slice(3) : SET;
const sleep = ms => new Promise(r => setTimeout(r, ms));

async function main() {
  fs.mkdirSync(WORK, { recursive: true });
  for (const f of ['cmd.json', 'done.json']) try { fs.unlinkSync(path.join(WORK, f)); } catch { }
  const chrome = spawn('C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', ['--user-data-dir=' + PROFILE, '--remote-debugging-port=9333',
    '--no-first-run', '--no-default-browser-check', '--disable-features=Translate', '--window-size=1000,860', '--window-position=60,40', 'about:blank'], { stdio: 'ignore' });
  let list; for (let i = 0; i < 60 && !list; i++) { try { list = await (await fetch('http://127.0.0.1:9333/json')).json(); } catch { await sleep(250); } }
  const page = list.find(t => t.type === 'page');
  const ws = new WebSocket(page.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
  let id = 0; const waiting = new Map();
  // RECORD=<folder> saves what the page looked like during each task, for the showcase replay.
  const REC = process.env.RECORD ? path.resolve(process.env.RECORD) : null; let frames = null, t0 = 0;
  ws.onmessage = e => {
    const m = JSON.parse(e.data);
    if (m.method === 'Page.screencastFrame') { if (frames) frames.push({ t: Date.now() - t0, data: m.params.data }); ws.send(JSON.stringify({ id: ++id, method: 'Page.screencastFrameAck', params: { sessionId: m.params.sessionId } })); return; }
    if (m.id && waiting.has(m.id)) { waiting.get(m.id)(m); waiting.delete(m.id); }
  };
  const send = (method, params = {}) => new Promise(r => { const n = ++id; waiting.set(n, r); ws.send(JSON.stringify({ id: n, method, params })); });
  const js = async expr => { const r = await send('Runtime.evaluate', { expression: expr, returnByValue: true }); return r.result && r.result.result ? r.result.result.value : undefined; };

  const results = [], out = path.join(__dirname, 'results-' + new Date().toISOString().replace(/[:.]/g, '-') + '.json');
  for (const task of TASKS) {
    await send('Page.navigate', { url: 'file:///' + path.join(HTML, task + '.html').replace(/\\/g, '/') });
    for (let i = 0; i < 50; i++) { if (await js("document.readyState==='complete' && typeof core!=='undefined' && !!core.cover_div")) break; await sleep(100); }
    // No 10-second limit (LLM agents are scored on success, not speed); keep only the first episode's result.
    const query = await js(`window.__res=null; core.EPISODE_MAX_TIME=600000; (function(){ var o=core.endEpisode; core.endEpisode=function(r,t,why){
        if(!window.__res && core.EP_TIMER!==null) window.__res={raw:r, reason:why||''}; return o.call(core,r,t,why); }; })();
        core.startEpisodeReal(); document.title='MiniWoB benchmark'; document.getElementById('query').textContent.replace(/\\s+/g,' ').trim()`);
    await sleep(300);
    if (REC) { frames = []; t0 = Date.now(); await send('Page.startScreencast', { format: 'jpeg', quality: 72, maxWidth: 960, maxHeight: 900 }); }
    fs.writeFileSync(path.join(WORK, 'cmd.json'), JSON.stringify({ say: query, window: 'MiniWoB benchmark', limit: 180000 }));
    const done = path.join(WORK, 'done.json'); while (!fs.existsSync(done)) await sleep(200);
    await sleep(100); const d = JSON.parse(fs.readFileSync(done, 'utf8')); fs.unlinkSync(done);
    const res = await js('window.__res');
    if (REC) {
      await sleep(700); await send('Page.stopScreencast'); const dir = path.join(REC, task); fs.mkdirSync(dir, { recursive: true });
      const list = frames.map((x, i) => { const n = String(i).padStart(4, '0') + '.jpg'; fs.writeFileSync(path.join(dir, n), Buffer.from(x.data, 'base64')); return { f: task + '/' + n, t: x.t }; });
      const man = path.join(REC, 'replay.json'); const all = fs.existsSync(man) ? JSON.parse(fs.readFileSync(man, 'utf8')) : [];
      all.push({ task, query, reply: d.reply, ms: d.ms, turns: d.turns, success: !!(res && res.raw > 0), frames: list }); fs.writeFileSync(man, JSON.stringify(all, null, 1)); frames = null;
    }
    const r = { task, query, success: !!(res && res.raw > 0), reward: res ? res.raw : null, ...d };
    results.push(r); fs.writeFileSync(out, JSON.stringify(results, null, 1));
    console.log(`${r.success ? 'PASS' : 'FAIL'} ${task}  ${(r.ms / 1000).toFixed(1)}s  turns=${r.turns}  reward=${r.reward}  ${r.timedOut ? '(timed out)' : ''}  "${query}" -> ${String(r.reply).slice(0, 90)}`);
  }
  fs.writeFileSync(path.join(WORK, 'cmd.json'), JSON.stringify({ say: 'quit' }));
  const ok = results.filter(r => r.success).length, times = results.map(r => r.ms).sort((a, b) => a - b);
  console.log(`\n${ok}/${results.length} passed (${(100 * ok / results.length).toFixed(1)}%), median ${(times[times.length >> 1] / 1000).toFixed(1)} s per task, results in ${out}`);
  ws.close(); chrome.kill();
}
main().catch(e => { console.error(e); process.exit(1); });
