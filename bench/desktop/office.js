// Reading and writing Office files (.xlsx, .docx, .pptx) with nothing but Node: they are zip files of XML.
// Enough to build the benchmark's starting files and to check what Apex saved. Not a general Office library.
const fs = require('fs'), zlib = require('zlib');

// ---------- zip ----------
function unzip(file) {
  const b = fs.readFileSync(file), out = {};
  let e = b.length - 22; while (e >= 0 && b.readUInt32LE(e) !== 0x06054b50) e--;
  if (e < 0) throw new Error(file + ' is not a zip file');
  let p = b.readUInt32LE(e + 16); const n = b.readUInt16LE(e + 10);
  for (let i = 0; i < n; i++) {
    const method = b.readUInt16LE(p + 10), size = b.readUInt32LE(p + 20), nl = b.readUInt16LE(p + 28), xl = b.readUInt16LE(p + 30), cl = b.readUInt16LE(p + 32), off = b.readUInt32LE(p + 42);
    const name = b.toString('utf8', p + 46, p + 46 + nl);
    const start = off + 30 + b.readUInt16LE(off + 26) + b.readUInt16LE(off + 28), data = b.subarray(start, start + size);
    out[name] = method === 8 ? zlib.inflateRawSync(data) : Buffer.from(data);
    p += 46 + nl + xl + cl;
  }
  return out;
}
function zip(file, parts) {
  fs.mkdirSync(require('path').dirname(file), { recursive: true });
  const locals = [], centrals = []; let off = 0;
  for (const [name, content] of Object.entries(parts)) {
    const raw = Buffer.isBuffer(content) ? content : Buffer.from(content, 'utf8'), data = zlib.deflateRawSync(raw), nm = Buffer.from(name, 'utf8'), crc = zlib.crc32(raw);
    const h = Buffer.alloc(30); h.writeUInt32LE(0x04034b50, 0); h.writeUInt16LE(20, 4); h.writeUInt16LE(8, 8); h.writeUInt32LE(crc, 14);
    h.writeUInt32LE(data.length, 18); h.writeUInt32LE(raw.length, 22); h.writeUInt16LE(nm.length, 26);
    const c = Buffer.alloc(46); c.writeUInt32LE(0x02014b50, 0); c.writeUInt16LE(20, 4); c.writeUInt16LE(20, 6); c.writeUInt16LE(8, 10); c.writeUInt32LE(crc, 16);
    c.writeUInt32LE(data.length, 20); c.writeUInt32LE(raw.length, 24); c.writeUInt16LE(nm.length, 28); c.writeUInt32LE(off, 42);
    locals.push(h, nm, data); centrals.push(c, nm); off += 30 + nm.length + data.length;
  }
  const cd = Buffer.concat(centrals), end = Buffer.alloc(22); end.writeUInt32LE(0x06054b50, 0);
  end.writeUInt16LE(centrals.length / 2, 8); end.writeUInt16LE(centrals.length / 2, 10); end.writeUInt32LE(cd.length, 12); end.writeUInt32LE(off, 16);
  fs.writeFileSync(file, Buffer.concat([...locals, cd, end]));
}

const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
const unesc = s => s.replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&apos;/g, "'").replace(/&amp;/g, '&');
const attr = (tag, name) => { const m = tag.match(new RegExp('\\b' + name + '="([^"]*)"')); return m ? unesc(m[1]) : null; };

// ---------- writing starting files ----------
const CT = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>';
// sheets: { name: [[row...], ...] }. Numbers are numbers, strings starting with = are formulas, other strings text.
function writeXlsx(file, sheets) {
  const names = Object.keys(sheets), col = i => { let s = ''; for (i++; i; i = Math.floor((i - 1) / 26)) s = String.fromCharCode(65 + (i - 1) % 26) + s; return s; };
  const parts = {
    '[Content_Types].xml': CT + '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>' +
      names.map((n, i) => `<Override PartName="/xl/worksheets/sheet${i + 1}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>`).join('') + '</Types>',
    '_rels/.rels': CT + '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>',
    'xl/workbook.xml': CT + '<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>' +
      names.map((n, i) => `<sheet name="${esc(n)}" sheetId="${i + 1}" r:id="rId${i + 1}"/>`).join('') + '</sheets></workbook>',
    'xl/_rels/workbook.xml.rels': CT + '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">' +
      names.map((n, i) => `<Relationship Id="rId${i + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet${i + 1}.xml"/>`).join('') + '</Relationships>',
  };
  names.forEach((n, si) => {
    const rows = sheets[n].map((r, ri) => `<row r="${ri + 1}">` + r.map((v, ci) => {
      const ref = col(ci) + (ri + 1);
      if (v === null || v === undefined || v === '') return '';
      if (typeof v === 'number') return `<c r="${ref}"><v>${v}</v></c>`;
      if (String(v).startsWith('=')) return `<c r="${ref}"><f>${esc(String(v).slice(1))}</f></c>`;
      return `<c r="${ref}" t="inlineStr"><is><t xml:space="preserve">${esc(v)}</t></is></c>`;
    }).join('') + '</row>').join('');
    parts[`xl/worksheets/sheet${si + 1}.xml`] = CT + `<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>${rows}</sheetData></worksheet>`;
  });
  zip(file, parts);
}
// paragraphs: plain strings, or { text, bold, size (pt), center }
function writeDocx(file, paragraphs) {
  const p = x => { const o = typeof x === 'string' ? { text: x } : x;
    const rpr = (o.bold ? '<w:b/>' : '') + (o.size ? `<w:sz w:val="${o.size * 2}"/>` : '');
    return `<w:p>${o.center ? '<w:pPr><w:jc w:val="center"/></w:pPr>' : ''}<w:r>${rpr ? '<w:rPr>' + rpr + '</w:rPr>' : ''}<w:t xml:space="preserve">${esc(o.text)}</w:t></w:r></w:p>`; };
  zip(file, {
    '[Content_Types].xml': CT + '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>',
    '_rels/.rels': CT + '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/></Relationships>',
    'word/document.xml': CT + '<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>' + paragraphs.map(p).join('') +
      '<w:sectPr><w:pgSz w:w="12240" w:h="15840"/><w:pgMar w:top="1440" w:right="1440" w:bottom="1440" w:left="1440" w:header="720" w:footer="720" w:gutter="0"/></w:sectPr></w:body></w:document>',
  });
}

// ---------- reading what was saved ----------
const colNum = s => s.split('').reduce((n, c) => n * 26 + c.charCodeAt(0) - 64, 0);
// { sheets: { name: { cells: { A1: { v, f, s } }, xml } }, styles, files }
function readXlsx(file) {
  const z = unzip(file), str = k => z[k] ? z[k].toString('utf8') : '';
  const shared = []; for (const m of str('xl/sharedStrings.xml').matchAll(/<si>([\s\S]*?)<\/si>/g)) shared.push(unesc([...m[1].matchAll(/<t[^>]*>([\s\S]*?)<\/t>/g)].map(x => x[1]).join('')));
  const wb = str('xl/workbook.xml'), rels = str('xl/_rels/workbook.xml.rels'), sheets = {};
  for (const m of wb.matchAll(/<sheet\b[^>]*>/g)) {
    const name = attr(m[0], 'name'), rid = attr(m[0], 'r:id');
    const rel = [...rels.matchAll(/<Relationship\b[^>]*>/g)].map(r => r[0]).find(r => attr(r, 'Id') === rid);
    const target = 'xl/' + attr(rel, 'Target').replace(/^\/?xl\//, ''), xml = str(target), cells = {};
    for (const c of xml.matchAll(/<c\b([^>]*?)(?:\/>|>([\s\S]*?)<\/c>)/g)) {
      const ref = attr(c[1], 'r'), t = attr(c[1], 't'), s = attr(c[1], 's'), body = c[2] || '';
      const fm = body.match(/<f[^>]*>([\s\S]*?)<\/f>/), vm = body.match(/<v>([\s\S]*?)<\/v>/), im = body.match(/<is>([\s\S]*?)<\/is>/);
      let v = vm ? unesc(vm[1]) : im ? unesc([...im[1].matchAll(/<t[^>]*>([\s\S]*?)<\/t>/g)].map(x => x[1]).join('')) : null;
      if (t === 's' && v !== null) v = shared[+v]; else if (v !== null && t !== 'str' && t !== 'inlineStr' && t !== 'e' && t !== 'b' && !isNaN(+v)) v = +v;
      cells[ref] = { v, f: fm ? unesc(fm[1]) : (/<f\b[^>]*\/>/.test(body) ? '(shared)' : null), s: s === null ? 0 : +s };
    }
    sheets[name] = { cells, xml, target };
  }
  return { sheets, styles: str('xl/styles.xml'), files: z, str };
}
// Rows of a sheet as arrays of values, from row 1 down, columns A onward.
function rows(sheet) {
  const out = [];
  for (const [ref, c] of Object.entries(sheet.cells)) { const m = ref.match(/^([A-Z]+)(\d+)$/); const r = +m[2] - 1, k = colNum(m[1]) - 1; (out[r] = out[r] || [])[k] = c.v; }
  return out;
}
// The number format code and font of a cell's style.
function cellStyle(x, cell) {
  const xfs = [...((x.styles.match(/<cellXfs[^>]*>([\s\S]*?)<\/cellXfs>/) || [])[1] || '').matchAll(/<xf\b[^>]*?(?:\/>|>[\s\S]*?<\/xf>)/g)].map(m => m[0]);
  const xf = xfs[cell ? cell.s : 0] || '', numFmtId = +(attr(xf, 'numFmtId') || 0), fontId = +(attr(xf, 'fontId') || 0), fillId = +(attr(xf, 'fillId') || 0);
  const custom = [...x.styles.matchAll(/<numFmt\b[^>]*>/g)].map(m => m[0]).find(m => +attr(m, 'numFmtId') === numFmtId);
  const BUILTIN = { 5: '$#,##0', 6: '$#,##0', 7: '$#,##0.00', 8: '$#,##0.00', 9: '0%', 10: '0.00%', 44: '$ #,##0.00' };
  const fonts = [...((x.styles.match(/<fonts[^>]*>([\s\S]*?)<\/fonts>/) || [])[1] || '').matchAll(/<font\b[^>]*?(?:\/>|>[\s\S]*?<\/font>)/g)].map(m => m[0]);
  const fills = [...((x.styles.match(/<fills[^>]*>([\s\S]*?)<\/fills>/) || [])[1] || '').matchAll(/<fill\b[^>]*?(?:\/>|>[\s\S]*?<\/fill>)/g)].map(m => m[0]);
  return { numFmt: custom ? attr(custom, 'formatCode') : (BUILTIN[numFmtId] || String(numFmtId)), bold: /<b\s*\/>|<b\s+val="(1|true)"/.test(fonts[fontId] || ''), fill: fills[fillId] || '' };
}
// Paragraphs of a .docx: { text, style, numbered, bold, center, size }, plus the raw XML.
function readDocx(file) {
  const z = unzip(file), xml = z['word/document.xml'].toString('utf8'), paras = [];
  for (const m of xml.matchAll(/<w:p\b[\s\S]*?<\/w:p>/g)) {
    const p = m[0], ppr = (p.match(/<w:pPr>[\s\S]*?<\/w:pPr>/) || [''])[0];
    paras.push({ text: unesc([...p.matchAll(/<w:t(?:\s[^>]*)?>([\s\S]*?)<\/w:t>/g)].map(x => x[1]).join('')), style: (ppr.match(/<w:pStyle w:val="([^"]+)"/) || [])[1] || '',
      numbered: /<w:numPr>/.test(ppr), center: /<w:jc w:val="center"/.test(ppr), bold: /<w:b\/>|<w:b w:val="(1|true)"\/>/.test(p), size: +((p.match(/<w:sz w:val="(\d+)"/) || [])[1] || 0) / 2 });
  }
  const parts = Object.keys(z);
  return { xml, paras, files: z, parts, str: k => z[k] ? z[k].toString('utf8') : '' };
}
// Slides of a .pptx in order: { texts: [paragraph text...], title, xml }, plus notes.
function readPptx(file) {
  const z = unzip(file), str = k => z[k] ? z[k].toString('utf8') : '';
  const pres = str('ppt/presentation.xml'), rels = str('ppt/_rels/presentation.xml.rels'), slides = [];
  for (const m of pres.matchAll(/<p:sldId\b[^>]*>/g)) {
    const rid = attr(m[0], 'r:id'), rel = [...rels.matchAll(/<Relationship\b[^>]*>/g)].map(r => r[0]).find(r => attr(r, 'Id') === rid);
    const path = 'ppt/' + attr(rel, 'Target').replace(/^\/?ppt\//, ''), xml = str(path);
    const shapes = [...xml.matchAll(/<p:sp>[\s\S]*?<\/p:sp>/g)].map(s => s[0]);
    const text = s => [...s.matchAll(/<a:p>[\s\S]*?<\/a:p>/g)].map(p => unesc([...p[0].matchAll(/<a:t>([\s\S]*?)<\/a:t>/g)].map(x => x[1]).join(''))).filter(t => t.trim());
    const titleShape = shapes.find(s => /<p:ph type="(title|ctrTitle)"/.test(s));
    const notesRel = str(path.replace('slides/', 'slides/_rels/') + '.rels').match(/Target="\.\.\/notesSlides\/([^"]+)"/);
    slides.push({ path, xml, title: titleShape ? text(titleShape).join(' ') : '', texts: shapes.filter(s => s !== titleShape).flatMap(text), notes: notesRel ? text(str('ppt/notesSlides/' + notesRel[1])).join(' ') : '' });
  }
  return { slides, files: z };
}

module.exports = { unzip, zip, writeXlsx, writeDocx, readXlsx, readDocx, readPptx, rows, cellStyle, colNum };
