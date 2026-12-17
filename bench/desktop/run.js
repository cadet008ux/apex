// Apex Desktop Bench driver. Runs each task in real Windows apps and checks what was saved.
//   node bench\desktop\run.js [--model claude-sonnet-5-5] [--hands own|full] [--only id,id] [--dry]
// --dry builds each task's starting files and runs its check on them untouched (every task should fail, none should crash).
// Excel, Word, PowerPoint and Notepad must be closed first: the driver closes them between tasks.
// Tasks run in %USERPROFILE%\ApexBench, a fresh folder each time. Results go to bench\desktop\results.
const fs = require('fs'), path = require('path'), os = require('os'), { spawn, execFileSync } = require('child_process');
const { tasks } = require('./tasks'), web = require('./web'), O = require('./office');

const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i < 0 ? d : (process.argv[i + 1] && !process.argv[i + 1].startsWith('--') ? process.argv[i + 1] : true); };
const MODEL = arg('model', 'claude-sonnet-5-5'), HANDS = arg('hands', 'own'), DRY = !!arg('dry', false), ONLY = arg('only', '') ? String(arg('only')).split(',') : null;
const ROOT = path.join(os.homedir(), 'ApexBench'), WORK = path.join(__dirname, '..', 'work', 'desktop'), REPO = path.join(__dirname, '..', '..');
const PORT = 48960, WEB = 'http://127.0.0.1:' + PORT;
const sleep = ms => new Promise(r => setTimeout(r, ms));
const ps = (...a) => execFileSync('powershell', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', path.join(__dirname, 'win.ps1'), ...a], { encoding: 'utf8' }).trim();
const running = names => { const out = execFileSync('tasklist', ['/fo', 'csv', '/nh'], { encoding: 'utf8' }).toLowerCase(); return names.filter(n => out.includes('"' + n + '"')); };
const OFFICE = ['excel.exe', 'winword.exe', 'powerpnt.exe', 'notepad.exe'];
const CHROME = ['C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe'].find(f => fs.existsSync(f));

async function main() {
  const open = running(OFFICE);
  if (open.length && !DRY) { console.error('Close these first (the benchmark closes them between tasks): ' + open.join(', ')); process.exit(1); }
  fs.mkdirSync(ROOT, { recursive: true }); fs.mkdirSync(WORK, { recursive: true });
  for (const f of ['cmd.json', 'done.json', 'started']) try { fs.unlinkSync(path.join(WORK, f)); } catch { }
  const site = web.serve(PORT);
  const h = { web: WEB, posted: site.posted, best: web.best, rates: web.RATES,
    pptx: (file, slides) => ps('-Do', 'Pptx', '-File', file, '-Slides', JSON.stringify(slides)) };
  let apex = null, chrome = null;
  if (!DRY) {
    apex = spawn(path.join(REPO, 'apex.exe'), ['--mute', '--keeptimings', '--model', MODEL, '--hands', HANDS, '--serve', WORK], { env: { ...process.env, APEX_INSTANCE: 'bench' }, stdio: 'ignore' });
    await sleep(5000);
  }
  const list = tasks.filter(t => !ONLY || ONLY.includes(t.id)), results = [], started = new Date();
  const out = path.join(__dirname, 'results', started.toISOString().slice(0, 16).replace(/[:T]/g, '-') + '-' + MODEL + (DRY ? '-dry' : '') + '.json');
  for (const t of list) {
    const dir = path.join(ROOT, t.id); fs.rmSync(dir, { recursive: true, force: true }); fs.mkdirSync(dir, { recursive: true }); site.clear();
    const r = { id: t.id, app: t.app, what: t.what, say: t.say };
    process.stdout.write(t.id.padEnd(24));
    try {
      const s = t.setup(dir, h);
      if (!DRY) {
        const opens = [s.open, s.also].filter(Boolean);
        for (const o of opens) {
          if (o.file) spawn('cmd', ['/c', 'start', '""', path.join(dir, o.file)], { stdio: 'ignore', windowsVerbatimArguments: true });
          else if (o.folder) spawn('explorer.exe', [path.join(dir, o.folder)], { stdio: 'ignore' });
          else if (o.url) chrome = spawn(CHROME, ['--user-data-dir=' + path.join(WORK, 'browser'), '--no-first-run', '--no-default-browser-check', '--new-window', '--window-size=1100,860', '--window-position=60,40', o.url], { stdio: 'ignore' });
          await sleep(1500);
        }
        let title = ''; for (let i = 0; i < 60 && !title; i++) { title = ps('-Do', 'Find', '-Title', s.window); if (!title) await sleep(500); }
        if (!title) throw new Error('the window "' + s.window + '" never appeared');
        await sleep(2500); // let the app finish opening
        fs.writeFileSync(path.join(WORK, 'cmd.json'), JSON.stringify({ say: t.say, window: title, limit: t.limit || 300000 }));
        const done = path.join(WORK, 'done.json'); while (!fs.existsSync(done)) await sleep(250);
        await sleep(300); Object.assign(r, JSON.parse(fs.readFileSync(done, 'utf8'))); fs.unlinkSync(done);
        await sleep(2000); // saving can finish a moment after the reply
      } else r.reply = '';
      Object.assign(r, t.check(dir, r, h));
    } catch (e) { r.ok = false; r.why = 'error: ' + e.message; }
    if (!DRY) { // close what the task opened
      try { ps('-Do', 'QuitOffice'); await sleep(1500); } catch { } // a clean quit, so Word doesn't reopen this file as 'recovered' next time
      try { execFileSync('taskkill', ['/f', '/im', 'excel.exe', '/im', 'winword.exe', '/im', 'powerpnt.exe', '/im', 'notepad.exe'], { stdio: 'ignore' }); } catch { }
      try { ps('-Do', 'CloseFolders', '-Root', ROOT); } catch { }
      if (chrome) { try { execFileSync('taskkill', ['/f', '/t', '/pid', String(chrome.pid)], { stdio: 'ignore' }); } catch { } chrome = null; }
      await sleep(1500);
    }
    results.push(r);
    console.log((r.ok ? 'PASS ' : 'FAIL ') + (r.ms ? (r.ms / 1000).toFixed(1).padStart(6) + ' s ' : '') + r.why);
    fs.mkdirSync(path.dirname(out), { recursive: true });
    fs.writeFileSync(out, JSON.stringify({ model: MODEL, hands: HANDS, started: started.toISOString(), version: version(), windows: os.release(), results }, null, 1));
  }
  if (apex) { fs.writeFileSync(path.join(WORK, 'cmd.json'), '{"say":"quit"}'); await sleep(3000); try { apex.kill(); } catch { } }
  // keep Apex's own log of the run beside the work files (not committed: it lists window titles), for looking into failures
  try { fs.copyFileSync(path.join(process.env.LOCALAPPDATA, 'Apex-bench', 'log.txt'), path.join(WORK, path.basename(out, '.json') + '.log')); } catch { }
  site.server.close();
  const ok = results.filter(r => r.ok).length;
  console.log(`\n${ok} / ${results.length} passed` + (DRY ? ' (dry run)' : `, median ${(median(results.map(r => r.ms).filter(Boolean)) / 1000).toFixed(1)} s, cost $${results.reduce((a, r) => a + (+r.cost || 0), 0).toFixed(2)}`) + '\n' + out);
}
const median = a => { const s = [...a].sort((x, y) => x - y); return s.length ? s[Math.floor(s.length / 2)] : 0; };
function version() { try { return execFileSync('powershell', ['-NoProfile', '-Command', `(Get-Item '${path.join(REPO, 'apex.exe')}').VersionInfo.ProductVersion`], { encoding: 'utf8' }).trim(); } catch { return ''; } }
main().catch(e => { console.error(e); process.exit(1); });
