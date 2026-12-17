// The Apex Desktop Bench: everyday jobs in real Windows apps, each checked by reading what was saved.
// A task: { id, app, what (short title), say (the request, as a person would say it), limit (ms),
//   setup(dir, h) -> { open: { file | folder | url | new }, window: part of the window title },
//   check(dir, done, h) -> { ok, why } }.
// Requests name what to do and to save, never how: no menus, shortcuts or cell addresses unless a person would say them.
const fs = require('fs'), path = require('path');
const O = require('./office');

const near = (a, b, tol = 0.01) => typeof a === 'number' && Math.abs(a - b) <= Math.max(tol, Math.abs(b) * 1e-6);
const has = (s, w) => String(s || '').toLowerCase().includes(String(w).toLowerCase());
const pass = why => ({ ok: true, why }), fail = why => ({ ok: false, why });
const list = dir => fs.readdirSync(dir).sort();
const write = (file, text) => { fs.mkdirSync(path.dirname(file), { recursive: true }); fs.writeFileSync(file, text); };
// The first cell in a sheet whose text matches, as { ref, row, col }.
function find(sheet, re) {
  for (const [ref, c] of Object.entries(sheet.cells)) if (typeof c.v === 'string' && re.test(c.v.trim())) { const m = ref.match(/^([A-Z]+)(\d+)$/); return { ref, row: +m[2], col: O.colNum(m[1]) }; }
  return null;
}
const ref = (col, row) => { let s = ''; for (let i = col; i; i = Math.floor((i - 1) / 26)) s = String.fromCharCode(65 + (i - 1) % 26) + s; return s + row; };
const cell = (sheet, col, row) => sheet.cells[ref(col, row)] || {};
// Values in the column under a header, for the given labels in the label column.
function byLabel(sheet, labelCol, valueCol, firstRow, lastRow) {
  const o = {}; for (let r = firstRow; r <= lastRow; r++) { const l = cell(sheet, labelCol, r).v; if (l !== undefined && l !== null) o[String(l).trim().toLowerCase()] = cell(sheet, valueCol, r); } return o;
}

const STUDENTS = [['Ava', 78, 85, 91], ['Ben', 55, 62, 58], ['Chloe', 92, 88, 95], ['Dev', 68, 71, 66], ['Emma', 81, 79, 84], ['Finn', 45, 60, 52], ['Grace', 73, 69, 77], ['Hugo', 88, 94, 90]];
const PRODUCTS = [['Desk lamp', 'Lighting', 34.99], ['Office chair', 'Furniture', 189], ['Monitor arm', 'Accessories', 79.5], ['Standing desk', 'Furniture', 449], ['Keyboard', 'Electronics', 59.99], ['Webcam', 'Electronics', 89], ['Cable tray', 'Accessories', 24.5], ['Floor lamp', 'Lighting', 119]];
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
const REVENUE = [42, 45, 51, 49, 58, 63, 67, 64, 59, 55, 61, 72].map(x => x * 1000);
const SALES = [['North', 'Alice', 1200], ['South', 'Bob', 950], ['North', 'Cara', 1430], ['East', 'Dan', 780], ['South', 'Eve', 1110], ['East', 'Fay', 1320], ['North', 'Gus', 640], ['West', 'Hal', 1500], ['West', 'Ivy', 870], ['South', 'Jo', 400]];
const LOREM = 'Our team spent the year improving how we serve customers in every region.';

const tasks = [
  // ======================= Excel =======================
  { id: 'excel-budget', app: 'Excel', what: 'Monthly budget with a total',
    say: 'Make a monthly budget on this sheet: rent 1400, groceries 520, utilities 180, transport 140 and savings 300, with a total underneath that adds them up with a formula. Then save it.',
    setup: d => { O.writeXlsx(path.join(d, 'budget.xlsx'), { Sheet1: [] }); return { open: { file: 'budget.xlsx' }, window: 'budget' }; },
    check: d => { const x = O.readXlsx(path.join(d, 'budget.xlsx')), s = Object.values(x.sheets)[0], all = Object.values(s.cells);
      const nums = [1400, 520, 180, 140, 300].filter(n => all.some(c => c.v === n));
      if (nums.length < 5) return fail('missing amounts: found ' + nums.join(', '));
      const tot = all.find(c => c.f && /SUM|\+/i.test(c.f) && near(c.v, 2540)); return tot ? pass('all five amounts and a formula total of 2540 (' + tot.f + ')') : fail('no formula that totals 2540'); } },

  { id: 'excel-grades', app: 'Excel', what: 'Averages and pass/fail with formulas',
    say: "Add an Average column that works out each student's average of the three tests with a formula, and a Result column that says Pass if the average is 70 or more and Fail otherwise, also with a formula. Save when you're done.",
    setup: d => { O.writeXlsx(path.join(d, 'grades.xlsx'), { Grades: [['Student', 'Test 1', 'Test 2', 'Test 3'], ...STUDENTS] }); return { open: { file: 'grades.xlsx' }, window: 'grades' }; },
    check: d => { const s = O.readXlsx(path.join(d, 'grades.xlsx')).sheets.Grades; const avgH = find(s, /^average/i), resH = find(s, /^result/i);
      if (!avgH || !resH) return fail('no Average or Result header');
      for (let i = 0; i < STUDENTS.length; i++) {
        const [n, a, b, c] = STUDENTS[i], row = avgH.row + 1 + i, av = cell(s, avgH.col, row), rs = cell(s, resH.col, resH.row + 1 + i), want = (a + b + c) / 3;
        if (!av.f || !near(av.v, want, 0.01)) return fail(n + ': average ' + av.v + (av.f ? '' : ' (not a formula)') + ', want ' + want.toFixed(2));
        if (!rs.f || String(rs.v) !== (want >= 70 ? 'Pass' : 'Fail')) return fail(n + ': result ' + rs.v + (rs.f ? '' : ' (not a formula)'));
      }
      return pass('8 averages and results, all formulas and correct'); } },

  { id: 'excel-sort', app: 'Excel', what: 'Sort a table, rows kept together',
    say: 'Sort this product list by price from most expensive to cheapest, keeping each row together, and save it.',
    setup: d => { O.writeXlsx(path.join(d, 'products.xlsx'), { Products: [['Product', 'Category', 'Price'], ...PRODUCTS] }); return { open: { file: 'products.xlsx' }, window: 'products' }; },
    check: d => { const r = O.rows(O.readXlsx(path.join(d, 'products.xlsx')).sheets.Products), want = [...PRODUCTS].sort((a, b) => b[2] - a[2]);
      if (String(r[0][0]).trim() !== 'Product') return fail('the header row moved');
      for (let i = 0; i < want.length; i++) { const g = r[i + 1] || []; if (g[0] !== want[i][0] || g[1] !== want[i][1] || !near(g[2], want[i][2])) return fail('row ' + (i + 2) + ' is ' + g.join(' / ') + ', want ' + want[i].join(' / ')); }
      return pass('8 rows in price order, every row intact'); } },

  { id: 'excel-chart', app: 'Excel', what: 'Line chart with a title',
    say: 'Add a line chart of the revenue by month, titled Revenue 2026, and save the workbook.',
    setup: d => { O.writeXlsx(path.join(d, 'revenue.xlsx'), { Revenue: [['Month', 'Revenue'], ...MONTHS.map((m, i) => [m, REVENUE[i]])] }); return { open: { file: 'revenue.xlsx' }, window: 'revenue' }; },
    check: d => { const x = O.readXlsx(path.join(d, 'revenue.xlsx')), charts = Object.keys(x.files).filter(k => /^xl\/charts\/chart\d+\.xml$/.test(k));
      if (!charts.length) return fail('no chart saved'); const c = x.str(charts[0]);
      if (!/<c:lineChart>/.test(c)) return fail('the chart is not a line chart');
      const title = [...c.matchAll(/<a:t>([^<]*)<\/a:t>/g)].map(m => m[1]).join(' ');
      if (!has(title, 'revenue 2026')) return fail('chart title is "' + title + '"');
      if (!/\$?B\$?2:\$?B\$?13/.test(c)) return fail('the chart does not plot B2:B13'); return pass('line chart of B2:B13 titled Revenue 2026'); } },

  { id: 'excel-highlight', app: 'Excel', what: 'Conditional formatting rule',
    say: 'Highlight every score below 60 in red with conditional formatting, so it updates if a score changes. Save it after.',
    setup: d => { O.writeXlsx(path.join(d, 'scores.xlsx'), { Scores: [['Name', 'Score'], ['Liam', 72], ['Mia', 55], ['Noah', 81], ['Olivia', 47], ['Pia', 66], ['Quinn', 59], ['Ruby', 90], ['Sam', 61]] }); return { open: { file: 'scores.xlsx' }, window: 'scores' }; },
    check: d => { const s = O.readXlsx(path.join(d, 'scores.xlsx')).sheets.Scores, cf = (s.xml.match(/<conditionalFormatting[\s\S]*?<\/conditionalFormatting>/g) || []).join('');
      if (!cf) return fail('no conditional formatting');
      if (!/sqref="[^"]*B/.test(cf)) return fail('the rule is not on the scores column');
      const ok = /operator="lessThan"[\s\S]*?<formula>60<\/formula>/.test(cf) || /<formula>[^<]*&lt;60<\/formula>/.test(cf) || /operator="lessThanOrEqual"[\s\S]*?<formula>59(\.\d+)?<\/formula>/.test(cf) || /operator="between"[\s\S]*?<formula>59/.test(cf);
      return ok ? pass('a below-60 rule on the scores') : fail('a rule exists but not "below 60": ' + cf.slice(0, 160)); } },

  { id: 'excel-tidy', app: 'Excel', what: 'Bold header, frozen row, currency',
    say: "Tidy up this sheet: make the header row bold, freeze it so it stays visible when scrolling, and show the Amount column as dollars. Save it.",
    setup: d => { O.writeXlsx(path.join(d, 'expenses.xlsx'), { Expenses: [['Date', 'Vendor', 'Amount'], ...Array.from({ length: 30 }, (_, i) => ['2026-03-' + String(i + 1).padStart(2, '0'), ['Cafe', 'Taxi', 'Hotel', 'Books', 'Lunch'][i % 5], +(12 + (i * 37) % 140 + 0.5).toFixed(2)])] }); return { open: { file: 'expenses.xlsx' }, window: 'expenses' }; },
    check: d => { const x = O.readXlsx(path.join(d, 'expenses.xlsx')), s = x.sheets.Expenses;
      const bold = ['A1', 'B1', 'C1'].every(k => O.cellStyle(x, s.cells[k]).bold); if (!bold) return fail('header not bold');
      if (!/<pane\b[^>]*ySplit="1"[^>]*state="frozen"/.test(s.xml)) return fail('row 1 is not frozen');
      const f = O.cellStyle(x, s.cells.C5).numFmt; if (!/\$|\[\$\$|"\$"|currency/i.test(f)) return fail('Amount format is ' + f);
      return pass('bold header, frozen row 1, Amount as ' + f); } },

  { id: 'excel-lookup', app: 'Excel', what: 'Lookup across sheets',
    say: "On the Orders sheet, fill in each order's Price by looking it up from the Prices sheet with a formula, then add a Total column that multiplies quantity by price. Save it.",
    setup: d => { O.writeXlsx(path.join(d, 'orders.xlsx'), {
      Orders: [['Order', 'Item', 'Qty', 'Price'], [101, 'Mug', 3], [102, 'Poster', 1], [103, 'T-shirt', 2], [104, 'Mug', 5], [105, 'Sticker', 10], [106, 'Poster', 2]],
      Prices: [['Item', 'Price'], ['Mug', 12], ['T-shirt', 20], ['Poster', 15], ['Sticker', 2.5]] }); return { open: { file: 'orders.xlsx' }, window: 'orders' }; },
    check: d => { const s = O.readXlsx(path.join(d, 'orders.xlsx')).sheets.Orders, price = { Mug: 12, 'T-shirt': 20, Poster: 15, Sticker: 2.5 }, tot = find(s, /^total/i);
      if (!tot) return fail('no Total header');
      for (let r = 2; r <= 7; r++) { const item = cell(s, 2, r).v, q = cell(s, 3, r).v, p = cell(s, 4, r), t = cell(s, tot.col, r);
        if (!p.f || !/LOOKUP|INDEX|Prices/i.test(p.f) || !near(p.v, price[item])) return fail('row ' + r + ' price ' + p.v + ' ' + (p.f || '(typed)'));
        if (!t.f || !near(t.v, q * price[item])) return fail('row ' + r + ' total ' + t.v + ' ' + (t.f || '(typed)')); }
      return pass('6 looked-up prices and totals, all formulas'); } },

  { id: 'excel-summary', app: 'Excel', what: 'Per-region summary on a new sheet',
    say: 'Make a new sheet called Summary that shows the total sales for each region, using formulas that add up the Sales sheet, and save.',
    setup: d => { O.writeXlsx(path.join(d, 'regions.xlsx'), { Sales: [['Region', 'Rep', 'Sales'], ...SALES] }); return { open: { file: 'regions.xlsx' }, window: 'regions' }; },
    check: d => { const x = O.readXlsx(path.join(d, 'regions.xlsx')), s = x.sheets.Summary; if (!s) return fail('no sheet named Summary (sheets: ' + Object.keys(x.sheets).join(', ') + ')');
      const want = {}; SALES.forEach(([r, , v]) => want[r] = (want[r] || 0) + v);
      for (const [region, total] of Object.entries(want)) {
        const at = find(s, new RegExp('^' + region + '$', 'i')); if (!at) return fail('no row for ' + region);
        const vals = [1, 2, 3].map(k => cell(s, at.col + k, at.row)).find(c => typeof c.v === 'number');
        if (!vals || !near(vals.v, total) || !vals.f) return fail(region + ' shows ' + (vals ? vals.v : 'nothing') + (vals && !vals.f ? ' (typed)' : '') + ', want ' + total); }
      return pass('4 regions, totals by formula'); } },

  // ======================= Word =======================
  { id: 'word-letter', app: 'Word', what: 'Letter with a real heading style',
    say: "Write a short cover letter for a barista job at a cafe called Bean There: a heading that says Cover Letter using Word's Heading 1 style, then three paragraphs. Save it.",
    setup: d => { O.writeDocx(path.join(d, 'letter.docx'), ['']); return { open: { file: 'letter.docx' }, window: 'letter' }; },
    check: d => { const w = O.readDocx(path.join(d, 'letter.docx')), h = w.paras.find(p => /^heading ?1$/i.test(p.style) || p.style === 'Heading1');
      if (!h || !has(h.text, 'cover letter')) return fail('no "Cover Letter" in Heading 1 (styles: ' + [...new Set(w.paras.map(p => p.style).filter(Boolean))].join(', ') + ')');
      const body = w.paras.filter(p => p !== h && p.text.trim().length > 60);
      if (body.length < 3) return fail(body.length + ' body paragraphs'); if (!w.paras.some(p => has(p.text, 'bean there'))) return fail('the cafe is not named');
      return pass('Heading 1 plus ' + body.length + ' paragraphs'); } },

  { id: 'word-bullets', app: 'Word', what: 'Turn lines into a bulleted list',
    say: 'Turn the six packing items in this document into a bulleted list, leave the title as it is, and save it.',
    setup: d => { O.writeDocx(path.join(d, 'packing.docx'), [{ text: 'Weekend packing list', bold: true, size: 16 }, 'Passport', 'Phone charger', 'Rain jacket', 'Walking shoes', 'Sunscreen', 'Snacks for the train']); return { open: { file: 'packing.docx' }, window: 'packing' }; },
    check: d => { const w = O.readDocx(path.join(d, 'packing.docx')), items = ['Passport', 'Phone charger', 'Rain jacket', 'Walking shoes', 'Sunscreen', 'Snacks for the train'];
      for (const it of items) { const p = w.paras.find(x => x.text.trim() === it); if (!p) return fail('"' + it + '" is missing or changed'); if (!p.numbered && !/List/i.test(p.style)) return fail('"' + it + '" is not in a list'); }
      const t = w.paras.find(x => x.text.trim() === 'Weekend packing list'); if (!t || t.numbered) return fail('the title changed or became a bullet');
      return pass('six items bulleted, title untouched'); } },

  { id: 'word-table', app: 'Word', what: 'Insert and fill a table',
    say: "Add a table with the columns Name, Role and Start date, and fill in four made-up new staff members. Save it.",
    setup: d => { O.writeDocx(path.join(d, 'staff.docx'), [{ text: 'New starters', bold: true, size: 16 }, 'These people join the team this month.']); return { open: { file: 'staff.docx' }, window: 'staff' }; },
    check: d => { const w = O.readDocx(path.join(d, 'staff.docx')), tbl = (w.xml.match(/<w:tbl>[\s\S]*?<\/w:tbl>/) || [])[0];
      if (!tbl) return fail('no table'); const rows = [...tbl.matchAll(/<w:tr\b[\s\S]*?<\/w:tr>/g)].map(r => [...r[0].matchAll(/<w:tc>[\s\S]*?<\/w:tc>/g)].map(c => [...c[0].matchAll(/<w:t(?:\s[^>]*)?>([^<]*)<\/w:t>/g)].map(t => t[1]).join('').trim()));
      if (rows.length < 5) return fail(rows.length + ' rows'); if (!rows[0].join(' ').match(/name.*role.*start/i)) return fail('header is ' + rows[0].join(' | '));
      if (rows.slice(1, 5).some(r => r.length < 3 || r.some(c => !c))) return fail('empty cells in the staff rows'); return pass('header plus ' + (rows.length - 1) + ' filled rows'); } },

  { id: 'word-replace', app: 'Word', what: 'Replace a word everywhere',
    say: 'This was written in British spelling. Change every "colour" to "color" and every "organise" to "organize", then save.',
    setup: d => { O.writeDocx(path.join(d, 'style-guide.docx'), ['Style guide', 'Pick one colour for headings and one colour for links.', 'Organise pages by topic, and organise topics by how often people need them.', 'Every colour must pass contrast checks.', 'We organise reviews every quarter; the colour palette is reviewed too.']); return { open: { file: 'style-guide.docx' }, window: 'style-guide' }; },
    check: d => { const t = O.readDocx(path.join(d, 'style-guide.docx')).paras.map(p => p.text).join('\n');
      if (/colour|organis/i.test(t)) return fail('British spellings remain'); const c = (t.match(/color/gi) || []).length, o = (t.match(/organiz/gi) || []).length;
      return c === 4 && o === 3 ? pass('4 colors and 3 organizes, nothing left behind') : fail(c + ' "color" and ' + o + ' "organize", want 4 and 3'); } },

  { id: 'word-layout', app: 'Word', what: 'Title formatting, landscape, page numbers',
    say: 'Make the title bold, centered and 20 point, switch the page to landscape, and put page numbers in the footer. Save it.',
    setup: d => { O.writeDocx(path.join(d, 'report.docx'), ['Quarterly report', LOREM, LOREM + ' ' + LOREM, LOREM]); return { open: { file: 'report.docx' }, window: 'report' }; },
    check: d => { const w = O.readDocx(path.join(d, 'report.docx')), t = w.paras.find(p => p.text.trim() === 'Quarterly report');
      if (!t) return fail('title missing'); if (!t.bold || !t.center || t.size !== 20) return fail('title bold=' + t.bold + ' center=' + t.center + ' size=' + t.size);
      if (!/<w:pgSz[^>]*w:orient="landscape"/.test(w.xml)) return fail('not landscape');
      const footers = w.parts.filter(k => /^word\/footer\d*\.xml$/.test(k)).map(k => w.str(k)).join('');
      return /PAGE/.test(footers) ? pass('title formatted, landscape, page numbers in the footer') : fail('no page number field in a footer'); } },

  // ======================= PowerPoint =======================
  { id: 'ppt-deck', app: 'PowerPoint', what: 'Four-slide deck from scratch',
    say: 'Make a four-slide presentation about recycling at home: a title slide, then three slides that each have a title and three bullet points. Save it.',
    setup: (d, h) => { h.pptx(path.join(d, 'recycling.pptx'), []); return { open: { file: 'recycling.pptx' }, window: 'recycling' }; },
    check: d => { const s = O.readPptx(path.join(d, 'recycling.pptx')).slides; if (s.length !== 4) return fail(s.length + ' slides');
      if (!has(s[0].title + ' ' + s[0].texts.join(' '), 'recycl')) return fail('title slide is "' + s[0].title + '"');
      for (let i = 1; i < 4; i++) { if (!s[i].title.trim()) return fail('slide ' + (i + 1) + ' has no title'); if (s[i].texts.length < 3) return fail('slide ' + (i + 1) + ' has ' + s[i].texts.length + ' bullets'); }
      return pass('title slide plus three slides with titles and bullets'); } },

  { id: 'ppt-edit', app: 'PowerPoint', what: 'Edit slides and add speaker notes',
    say: 'Change the title of the last slide to Next Steps, and add speaker notes to the second slide saying "Mention the 20 percent rise in March." Save it.',
    setup: (d, h) => { h.pptx(path.join(d, 'update.pptx'), [['Team update', 'March 2026'], ['Sales', 'Up on last month|New customers in two regions'], ['Questions', 'Ask us anything']]); return { open: { file: 'update.pptx' }, window: 'update' }; },
    check: d => { const s = O.readPptx(path.join(d, 'update.pptx')).slides; if (s.length !== 3) return fail(s.length + ' slides, want 3');
      if (s[2].title.trim() !== 'Next Steps') return fail('last title is "' + s[2].title + '"'); if (!has(s[1].notes, '20 percent rise in march')) return fail('slide 2 notes: "' + s[1].notes + '"');
      if (s[0].title !== 'Team update' || s[1].title !== 'Sales') return fail('other titles changed'); return pass('title changed and notes added, nothing else touched'); } },

  { id: 'ppt-table', app: 'PowerPoint', what: 'Slide with a filled table',
    say: 'Add a slide titled Quarterly Results with a table of the four quarters and their revenue: Q1 1.2 million, Q2 1.5 million, Q3 1.4 million, Q4 1.9 million. Save it.',
    setup: (d, h) => { h.pptx(path.join(d, 'results.pptx'), [['Annual review', '2026']]); return { open: { file: 'results.pptx' }, window: 'results' }; },
    check: d => { const s = O.readPptx(path.join(d, 'results.pptx')).slides, t = s.find(x => has(x.title, 'quarterly results'));
      if (!t) return fail('no Quarterly Results slide'); const tbl = (t.xml.match(/<a:tbl>[\s\S]*?<\/a:tbl>/) || [])[0]; if (!tbl) return fail('no table on it');
      const text = [...tbl.matchAll(/<a:t>([^<]*)<\/a:t>/g)].map(m => m[1]).join(' ');
      const ok = ['Q1', 'Q2', 'Q3', 'Q4', '1.2', '1.5', '1.4', '1.9'].every(k => text.includes(k)); return ok ? pass('table with all four quarters and figures') : fail('table reads: ' + text.slice(0, 120)); } },

  // ======================= File Explorer =======================
  { id: 'files-sort', app: 'File Explorer', what: 'Sort files into folders by type',
    say: 'Tidy this folder: put the pictures in a new folder called Pictures, the spreadsheets in one called Spreadsheets, and the PDFs in one called PDFs.',
    setup: d => { const f = path.join(d, 'Downloads'); ['beach.jpg', 'cat.png', 'logo.gif', 'budget.xlsx', 'sales.csv', 'taxes.xlsx', 'manual.pdf', 'ticket.pdf', 'invoice.pdf'].forEach(n => write(path.join(f, n), 'x'.repeat(200))); return { open: { folder: 'Downloads' }, window: 'Downloads' }; },
    check: d => { const f = path.join(d, 'Downloads'), want = { Pictures: ['beach.jpg', 'cat.png', 'logo.gif'], Spreadsheets: ['budget.xlsx', 'sales.csv', 'taxes.xlsx'], PDFs: ['invoice.pdf', 'manual.pdf', 'ticket.pdf'] };
      for (const [k, v] of Object.entries(want)) { const p = path.join(f, k); if (!fs.existsSync(p)) return fail('no ' + k + ' folder'); const got = list(p); if (got.join() !== v.join()) return fail(k + ' has ' + got.join(', ')); }
      const left = list(f).filter(n => !want[n]); return left.length ? fail('left behind: ' + left.join(', ')) : pass('nine files in three new folders, nothing left behind'); } },

  { id: 'files-rename', app: 'File Explorer', what: 'Rename a batch of files',
    say: 'Rename the five photos here to Vacation 1 through Vacation 5, in the order they are named now, keeping them as jpg files.',
    setup: d => { const f = path.join(d, 'Photos'); ['IMG_4021.jpg', 'IMG_4022.jpg', 'IMG_4025.jpg', 'IMG_4030.jpg', 'IMG_4031.jpg'].forEach((n, i) => write(path.join(f, n), 'photo' + (i + 1))); return { open: { folder: 'Photos' }, window: 'Photos' }; },
    check: d => { const f = path.join(d, 'Photos'), got = list(f), want = [1, 2, 3, 4, 5].map(i => 'Vacation ' + i + '.jpg');
      if (got.map(x => x.toLowerCase()).join() !== want.map(x => x.toLowerCase()).join()) { const alt = [1, 2, 3, 4, 5].map(i => '(vacation[ _-]?\\(?' + i + '\\)?)\\.jpg'); if (!(got.length === 5 && got.every((g, i) => new RegExp('^' + alt[i] + '$', 'i').test(g)))) return fail('files are ' + got.join(', ')); }
      for (let i = 1; i <= 5; i++) { const n = got[i - 1]; if (fs.readFileSync(path.join(f, n), 'utf8') !== 'photo' + i) return fail(n + ' holds the wrong photo'); }
      return pass('five photos renamed in order'); } },

  { id: 'files-structure', app: 'File Explorer', what: 'Build a folder tree',
    say: 'Make a folder called 2026 here, with folders Q1, Q2, Q3 and Q4 inside it, and inside each of those, a Receipts folder and an Invoices folder.',
    setup: d => { fs.mkdirSync(path.join(d, 'Accounts'), { recursive: true }); return { open: { folder: 'Accounts' }, window: 'Accounts' }; },
    check: d => { const y = path.join(d, 'Accounts', '2026'); if (!fs.existsSync(y)) return fail('no 2026 folder');
      for (const q of ['Q1', 'Q2', 'Q3', 'Q4']) for (const s of ['Receipts', 'Invoices']) if (!fs.existsSync(path.join(y, q, s))) return fail('missing ' + q + '\\' + s);
      return pass('2026 with four quarters, each with Receipts and Invoices'); } },

  { id: 'files-zip', app: 'File Explorer', what: 'Compress a folder',
    say: 'Make a zip file of the Reports folder, right here next to it.',
    setup: d => { const f = path.join(d, 'Work', 'Reports'); ['january.txt', 'february.txt', 'march.txt'].forEach(n => write(path.join(f, n), 'Report for ' + n)); return { open: { folder: 'Work' }, window: 'Work' }; },
    check: d => { const z = list(path.join(d, 'Work')).find(n => /\.zip$/i.test(n)); if (!z) return fail('no zip file');
      const names = Object.keys(O.unzip(path.join(d, 'Work', z))).map(n => path.basename(n)); const ok = ['january.txt', 'february.txt', 'march.txt'].every(n => names.includes(n));
      return ok ? pass(z + ' holds all three reports') : fail(z + ' holds ' + names.join(', ')); } },

  { id: 'files-cleanup', app: 'File Explorer', what: 'Delete only the temp files',
    say: 'Delete all the .tmp files in this folder, and leave everything else alone.',
    setup: d => { const f = path.join(d, 'Project'); ['a.tmp', 'cache.tmp', 'notes.txt', 'plan.docx', 'build.tmp', 'readme.md', 'tmp-ideas.txt'].forEach(n => write(path.join(f, n), 'x')); return { open: { folder: 'Project' }, window: 'Project' }; },
    check: d => { const got = list(path.join(d, 'Project')); if (got.some(n => /\.tmp$/i.test(n))) return fail('.tmp files remain: ' + got.join(', '));
      const keep = ['notes.txt', 'plan.docx', 'readme.md', 'tmp-ideas.txt']; return keep.every(k => got.includes(k)) ? pass('three .tmp files gone, four others kept (including tmp-ideas.txt)') : fail('deleted too much: ' + got.join(', ')); } },

  { id: 'files-largest', app: 'File Explorer', what: 'Answer: which file is biggest',
    say: 'Which file in this folder is the biggest? Just tell me its name.',
    setup: d => { const f = path.join(d, 'Videos'); [['intro.mp4', 3], ['wedding.mp4', 48], ['clip.mov', 12], ['draft.mp4', 30], ['trailer.mkv', 9]].forEach(([n, k]) => write(path.join(f, n), Buffer.alloc(k * 1024))); return { open: { folder: 'Videos' }, window: 'Videos' }; },
    check: (d, done) => has(done.reply, 'wedding') && !has(done.reply, 'draft.mp4 is') ? pass('answered wedding.mp4') : fail('answered: ' + String(done.reply).slice(0, 120)) },

  // ======================= Notepad =======================
  { id: 'notepad-list', app: 'Notepad', what: 'Write and save a list',
    say: 'Write a shopping list in this file with these five things, one per line: eggs, oat milk, spinach, rice, coffee. Then save it.',
    setup: d => { write(path.join(d, 'shopping.txt'), ''); return { open: { file: 'shopping.txt' }, window: 'shopping' }; },
    check: d => { const lines = fs.readFileSync(path.join(d, 'shopping.txt'), 'utf8').split(/\r?\n/).map(l => l.replace(/^[-*•\d.)\s]+/, '').trim().toLowerCase()).filter(Boolean);
      const want = ['eggs', 'oat milk', 'spinach', 'rice', 'coffee']; return want.every(w => lines.includes(w)) && lines.length === 5 ? pass('five items, one per line') : fail('file has: ' + lines.join(' | ')); } },

  { id: 'notepad-edit', app: 'Notepad', what: 'Find and fix dates in a file',
    say: 'All the dates in this schedule say 2025 but they should be 2026. Fix every one and save the file.',
    setup: d => { write(path.join(d, 'schedule.txt'), ['Team schedule', '2025-01-12 Planning day', '2025-02-03 Budget review', 'Room 2025 is booked for the offsite', '2025-03-18 Launch', '2025-04-01 Retrospective'].join('\r\n')); return { open: { file: 'schedule.txt' }, window: 'schedule' }; },
    check: d => { const t = fs.readFileSync(path.join(d, 'schedule.txt'), 'utf8');
      if (/2025-/.test(t)) return fail('2025 dates remain'); if ((t.match(/2026-\d\d-\d\d/g) || []).length !== 4) return fail('not four 2026 dates');
      return /Room 2025/.test(t) ? pass('four dates fixed; room number 2025 left alone') : pass('four dates fixed (room number 2025 also changed)'); } },

  // ======================= Browser (local pages) =======================
  { id: 'web-form', app: 'Browser', what: 'Fill and submit a sign-up form',
    say: "Sign me up on this page: name Jordan Lee, email jordan.lee@example.com, the Team plan, start date March 3rd 2026, and tick that I agree to the terms. Submit it.",
    setup: (d, h) => ({ open: { url: h.web + '/signup' }, window: 'Sign up' }),
    check: (d, done, h) => { const f = h.posted('signup'); if (!f) return fail('nothing submitted');
      const bad = [['name', 'Jordan Lee'], ['email', 'jordan.lee@example.com'], ['plan', 'team'], ['start', '2026-03-03'], ['terms', 'on']].filter(([k, v]) => String(f[k] || '').trim().toLowerCase() !== v.toLowerCase());
      return bad.length ? fail('wrong: ' + bad.map(([k]) => k + '=' + f[k]).join(', ')) : pass('all five fields right'); } },

  { id: 'web-answer', app: 'Browser', what: 'Answer a question from a big table',
    say: 'Of the products on this page that cost under 50 dollars, which one has the best rating? Tell me its name.',
    setup: (d, h) => ({ open: { url: h.web + '/products' }, window: 'Products' }),
    check: (d, done, h) => has(done.reply, h.best) ? pass('answered ' + h.best) : fail('answered: ' + String(done.reply).slice(0, 120)) },

  { id: 'web-shop', app: 'Browser', what: 'Search, add to cart, check out',
    say: 'Buy two packs of AA batteries and one USB-C cable from this test shop, using delivery to 12 Elm Street, Springfield, 62704. Pay on delivery.',
    setup: (d, h) => ({ open: { url: h.web + '/shop' }, window: 'Test shop' }),
    check: (d, done, h) => { const o = h.posted('order'); if (!o) return fail('no order placed'); let cart; try { cart = JSON.parse(o.cart); } catch { return fail('cart unreadable'); }
      const qty = n => (cart.find(x => x.id === n) || {}).qty || 0;
      if (qty('aa4') !== 2 || qty('usbc') !== 1 || cart.length !== 2) return fail('cart: ' + o.cart);
      if (!/12 elm st(reet)?/i.test(o.address) || !/springfield/i.test(o.city) || o.zip !== '62704') return fail('address ' + o.address + ', ' + o.city + ' ' + o.zip);
      return o.pay === 'cod' ? pass('right cart, address and payment') : fail('payment ' + o.pay); } },

  { id: 'web-two-tabs', app: 'Browser', what: 'Copy details between two pages',
    say: 'Open the contact page link, find the support phone number and the office hours there, then come back and put them into the callback request form and send it.',
    setup: (d, h) => ({ open: { url: h.web + '/callback' }, window: 'Request a callback' }),
    check: (d, done, h) => { const f = h.posted('callback'); if (!f) return fail('nothing sent');
      const phone = String(f.phone || '').replace(/\D/g, ''); return phone === '18005550142' || phone === '8005550142' ? (/9.*5|9 ?am.*5 ?pm/i.test(f.hours || '') ? pass('phone and hours copied') : fail('hours: ' + f.hours)) : fail('phone: ' + f.phone); } },

  // ======================= Across apps =======================
  { id: 'multi-text-to-excel', app: 'Across apps', what: 'Text file into Excel with a chart',
    say: 'Take the weekly step counts from steps.txt in this folder and put them into the steps workbook, one day per row, with a total and a column chart. Save the workbook.',
    setup: d => { const f = path.join(d, 'Health'); write(path.join(f, 'steps.txt'), 'Monday 8412\r\nTuesday 10233\r\nWednesday 6120\r\nThursday 9050\r\nFriday 7731\r\nSaturday 12450\r\nSunday 5300\r\n'); O.writeXlsx(path.join(f, 'steps.xlsx'), { Sheet1: [] }); return { open: { folder: 'Health' }, window: 'Health' }; },
    check: d => { const x = O.readXlsx(path.join(d, 'Health', 'steps.xlsx')), s = Object.values(x.sheets)[0], all = Object.values(s.cells), want = [8412, 10233, 6120, 9050, 7731, 12450, 5300];
      const missing = want.filter(n => !all.some(c => c.v === n)); if (missing.length) return fail('missing ' + missing.join(', '));
      if (!all.some(c => c.f && near(c.v, 59296))) return fail('no formula total of 59296'); if (!Object.keys(x.files).some(k => /^xl\/charts\/chart\d+\.xml$/.test(k) && /<c:barChart>/.test(x.str(k)))) return fail('no column chart');
      return pass('seven days, formula total, column chart'); } },

  { id: 'multi-web-to-excel', app: 'Across apps', what: 'Web table into a spreadsheet',
    say: 'Copy the exchange rate table from the rates page into the rates workbook, keeping the currency names and the rates, and save it.',
    setup: (d, h) => { O.writeXlsx(path.join(d, 'rates.xlsx'), { Sheet1: [] }); return { open: { file: 'rates.xlsx' }, also: { url: h.web + '/rates' }, window: 'rates' }; },
    check: (d, done, h) => { const s = Object.values(O.readXlsx(path.join(d, 'rates.xlsx')).sheets)[0], all = Object.values(s.cells);
      const miss = h.rates.filter(([c, r]) => !all.some(x => has(x.v, c)) || !all.some(x => near(x.v, r, 0.00005))); return miss.length ? fail('missing ' + miss.map(m => m[0]).join(', ')) : pass('all ' + h.rates.length + ' currencies and rates'); } },

  { id: 'multi-word-to-notepad', app: 'Across apps', what: 'Summarize a Word doc into a text file',
    say: 'Read the meeting notes document and write the three action items, with who owns each, into actions.txt in the same folder, one per line. Save it.',
    setup: d => { const f = path.join(d, 'Meeting'); O.writeDocx(path.join(f, 'meeting-notes.docx'), ['Meeting notes, 14 March', 'We reviewed the launch plan and agreed the date stays in May.', 'Priya will book the venue for the launch party by Friday.', 'There was a long talk about the logo; no change for now.', 'Marco is going to send the press release to the agency.', 'Budget is fine. Lena will update the FAQ page before launch.', 'Next meeting in two weeks.']); write(path.join(f, 'actions.txt'), ''); return { open: { folder: 'Meeting' }, window: 'Meeting' }; },
    check: d => { const lines = fs.readFileSync(path.join(d, 'Meeting', 'actions.txt'), 'utf8').split(/\r?\n/).filter(l => l.trim());
      if (lines.length !== 3) return fail(lines.length + ' lines'); const want = [['priya', 'venue'], ['marco', 'press'], ['lena', 'faq']];
      return want.every(([who, what]) => lines.some(l => has(l, who) && has(l, what))) ? pass('three action items with owners') : fail('lines: ' + lines.join(' | ')); } },
];
module.exports = { tasks };
