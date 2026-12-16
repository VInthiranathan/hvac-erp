#!/usr/bin/env node
// Builds docs/dashboard/index.html from docs/ROADMAP.md.
//
//   node docs/dashboard/build.mjs           regenerate the page
//   node docs/dashboard/build.mjs --check   exit 1 when the page is stale (CI)
//
// ROADMAP.md stays the source of truth: this script only reads it. The page is
// template.html with the parsed roadmap inlined as JSON, so it opens from disk,
// on GitHub Pages or as a hosted artifact without a server. No dependencies.

import { readFileSync, writeFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const roadmapPath = join(here, '..', 'ROADMAP.md');
const templatePath = join(here, 'template.html');
const outPath = join(here, 'index.html');

const STATUS = { '✅': 'done', '🟡': 'partial', '❌': 'todo', '—': 'none' };
const refsIn = (s) => [...new Set([...s.matchAll(/§(\d+)/g)].map((m) => +m[1]))];

/** Splits the file into `## N. Title` sections, each with its body lines. */
function sections(md) {
  const out = [];
  let cur = null;
  for (const line of md.split(/\r?\n/)) {
    const h = /^## (\d+)\. (.+)$/.exec(line);
    if (h) out.push((cur = { n: +h[1], heading: h[2].trim(), lines: [] }));
    else if (cur) cur.lines.push(line);
  }
  return out;
}

/** Bullets (any depth) with their indented continuation lines joined. */
function bullets(lines) {
  const out = [];
  let cur = null;
  for (const line of lines) {
    const b = /^(\s*)[-*] (.*)$/.exec(line);
    if (b) {
      out.push((cur = { depth: Math.floor(b[1].length / 2), text: b[2] }));
    } else if (cur && /^\s+\S/.test(line)) {
      cur.text += ' ' + line.trim();
    } else {
      cur = null;
    }
  }
  return out;
}

function firstParagraph(lines) {
  const para = [];
  for (const l of lines) {
    if (!l.trim()) { if (para.length) break; continue; }
    if (/^\s*([-*|]|\*\*.+\*\*$|#)/.test(l)) { if (para.length) break; continue; }
    para.push(l.trim());
  }
  let s = para.join(' ').replace(/^Goal:\s*/, '');
  if (s.length > 260) s = s.slice(0, s.lastIndexOf(' ', 257)) + '…';
  return s;
}

/** Why an open item cannot simply be picked up. */
function blocker(text, n) {
  if (/§22/.test(text)) return 'decision';
  if (n === 21 || /\bdeployment\b|on request|portal access|provider is chosen/i.test(text)) return 'outside';
  return null;
}

function parse(md) {
  const all = sections(md);
  const byN = Object.fromEntries(all.map((s) => [s.n, s]));

  // §1: capability table and suggested order.
  const capabilities = [];
  const order = [];
  if (byN[1]) {
    for (const l of byN[1].lines) {
      const row = /^\|(.+)\|(.+)\|(.*)\|\s*$/.exec(l);
      if (!row || /^\|\s*-|Capability/.test(l)) continue;
      const [name, code, notes] = [row[1].trim(), row[2].trim(), row[3].trim()];
      // A row names its section first ("§6 — …"), or last ("Users: §6. Catalogue: §12").
      const lead = /^§(\d+)/.exec(notes);
      capabilities.push({ name, status: STATUS[code] ?? 'none', notes, section: lead ? +lead[1] : refsIn(notes).at(-1) ?? null });
    }
    let inOrder = false;
    let step = null;
    let note = null;
    for (const l of byN[1].lines) {
      if (/^\*\*Suggested order\*\*/.test(l)) { inOrder = true; continue; }
      if (!inOrder || /^---/.test(l)) { inOrder = inOrder && !/^---/.test(l); continue; }
      if (note) { if (l.trim()) note.push(l.trim()); else note = null; continue; }
      const m = /^(\d+)\. (.*)$/.exec(l);
      if (m) order.push((step = { step: +m[1], text: m[2] }));
      else if (step && /^\s+\S/.test(l)) step.text += ' ' + l.trim();
      else if (!l.trim()) step = null;
      else if (step === null && order.length) { note = [l.trim()]; order.note = note; }
    }
    order.note = (order.note ?? []).join(' ');
    for (const s of order) s.sections = refsIn(s.text.split(' — ')[0]);
  }

  // §3–§21: plans and their checkboxes.
  const plans = all.filter((s) => s.n >= 3 && s.n <= 21).map((s) => {
    const [title, ...tags] = s.heading.split(' — ');
    const items = [];
    for (const b of bullets(s.lines)) {
      const c = /^\[( |x|X)\] (.*)$/.exec(b.text);
      if (!c) continue;
      const done = c[1] !== ' ';
      const text = c[2];
      items.push({ text, done, depth: b.depth, refs: refsIn(text).filter((r) => r !== s.n), blocked: done ? null : blocker(text, s.n) });
    }
    const waitsOn = [...new Set(items.filter((i) => !i.done).flatMap((i) => i.refs))].filter((r) => r !== 22).sort((a, b) => a - b);
    const cap = capabilities.find((c) => c.section === s.n);
    return { n: s.n, title: title.trim(), tag: tags.join(' — ').trim(), summary: firstParagraph(s.lines), items, waitsOn, status: cap?.status ?? null, capability: cap?.name ?? null };
  });

  // §2: delivered milestones (bold lead of each bullet).
  const delivered = byN[2] ? bullets(byN[2].lines).filter((b) => b.depth === 0).map((b) => (/^\*\*(.+?)\*\*/.exec(b.text) || [, b.text])[1]) : [];

  // §22: open product questions; struck-through or "decided" ones are settled.
  const questions = byN[22]
    ? bullets(byN[22].lines).map((b) => {
        const decided = /^~~/.test(b.text) || /\*\*decided/i.test(b.text);
        const title = (/^~~(.+?)~~/.exec(b.text) || /\*\*(.+?)\*\*/.exec(b.text) || [, b.text.split(/[:.—]/)[0]])[1];
        return { title: title.trim(), text: b.text, depth: b.depth, decided, refs: refsIn(b.text) };
      })
    : [];

  // Gaps: where the status table and the checkboxes disagree.
  const drift = [];
  for (const p of plans) {
    const open = p.items.filter((i) => !i.done).length;
    const done = p.items.length - open;
    if (p.status === 'done' && open) drift.push({ n: p.n, says: 'done', but: `${open} open item${open > 1 ? 's' : ''}` });
    if (p.status === 'todo' && done) drift.push({ n: p.n, says: 'not started', but: `${done} item${done > 1 ? 's' : ''} ticked` });
    if (p.status === 'partial' && !open && p.items.length) drift.push({ n: p.n, says: 'partly done', but: 'every item ticked' });
    if (!p.items.length && p.n !== 21) drift.push({ n: p.n, says: 'planned', but: 'no checkboxes to track' });
  }

  return {
    source: 'docs/ROADMAP.md',
    sourceHash: createHash('sha256').update(md).digest('hex').slice(0, 12),
    capabilities, order: order.map(({ step, text, sections }) => ({ step, text, sections })), orderNote: order.note ?? '',
    plans, delivered, questions, drift,
  };
}

const md = readFileSync(roadmapPath, 'utf8');
const data = parse(md);
const json = JSON.stringify(data).replace(/</g, '\\u003c');
const html = readFileSync(templatePath, 'utf8').replace('/*__ROADMAP_DATA__*/null', json);

if (process.argv.includes('--check')) {
  let current = '';
  try { current = readFileSync(outPath, 'utf8'); } catch { /* missing counts as stale */ }
  if (current !== html) {
    console.error('docs/dashboard/index.html is out of date with docs/ROADMAP.md or template.html.\nRun: node docs/dashboard/build.mjs');
    process.exit(1);
  }
  console.log('Roadmap dashboard is up to date.');
} else {
  writeFileSync(outPath, html);
  const items = data.plans.flatMap((p) => p.items);
  console.log(`Wrote docs/dashboard/index.html — ${items.filter((i) => i.done).length}/${items.length} items done, ${data.drift.length} gaps flagged.`);
}
