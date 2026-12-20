#!/usr/bin/env node
// Reads the newest dated section of CHANGELOG.md ("## YYYY-MM-DD") and turns it into a GitHub
// release: tag vYYYY.MM.DD, titled by the date, with the section as its notes. The Release workflow
// runs it on main once CI is green and creates the release when the tag does not exist yet.
//
//   node .github/scripts/changelog-release.mjs                  print tag= and title= lines
//   node .github/scripts/changelog-release.mjs --notes out.md   also write the release notes
//   node .github/scripts/changelog-release.mjs --check          exit 1 when no dated section parses
//
// Relative links become absolute links at the tag, since release notes do not resolve them.
// The repository comes from GITHUB_REPOSITORY, or the origin remote locally. No dependencies.

import { execFileSync } from 'node:child_process';
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const args = process.argv.slice(2);
const notesPath = args.includes('--notes') ? args[args.indexOf('--notes') + 1] : null;

function fail(message) {
  console.error(`changelog-release: ${message}`);
  process.exit(1);
}

const lines = readFileSync(join(root, 'CHANGELOG.md'), 'utf8').split(/\r?\n/);
const start = lines.findIndex((l) => /^## \d{4}-\d{2}-\d{2}\s*$/.test(l));
if (start < 0) fail('no "## YYYY-MM-DD" section in CHANGELOG.md');
const date = lines[start].slice(3).trim();
if (Number.isNaN(Date.parse(`${date}T00:00:00Z`))) fail(`"${date}" is not a date`);
let end = lines.findIndex((l, i) => i > start && /^## /.test(l));
if (end < 0) end = lines.length;
const section = lines.slice(start + 1, end).join('\n').trim();
if (!section) fail(`the ${date} section is empty`);

const tag = `v${date.replaceAll('-', '.')}`;

if (args.includes('--check')) {
  console.log(`changelog-release: newest section ${date} → ${tag}.`);
  process.exit(0);
}

function repository() {
  if (process.env.GITHUB_REPOSITORY) return process.env.GITHUB_REPOSITORY;
  const url = execFileSync('git', ['remote', 'get-url', 'origin'], { cwd: root, encoding: 'utf8' });
  const m = /github\.com[/:]([^/]+\/[^/.\s]+)/.exec(url);
  if (!m) fail('cannot tell the GitHub repository: set GITHUB_REPOSITORY=owner/name');
  return m[1];
}

if (notesPath) {
  const base = `https://github.com/${repository()}/blob/${tag}`;
  const absolute = (target) =>
    /^[a-z][a-z0-9+.-]*:/i.test(target)
      ? target
      : target.startsWith('#')
        ? `${base}/CHANGELOG.md${target}`
        : `${base}/${target.replace(/^\.\//, '')}`;
  // Release notes keep single line breaks, so join the changelog's wrapped lines back up.
  const unwrapped = [];
  for (const line of section.split('\n')) {
    const prev = unwrapped.length ? unwrapped[unwrapped.length - 1] : '';
    const startsBlock = /^\s*([-*+]\s|\d+\.\s|#|\||>|```)/.test(line);
    if (line.trim() && prev.trim() && !startsBlock && !/^\s*(#|\||```)/.test(prev)) {
      unwrapped[unwrapped.length - 1] = `${prev} ${line.trim()}`;
    } else {
      unwrapped.push(line);
    }
  }
  const body = unwrapped
    .join('\n')
    .replace(/\]\(([^)\s]+)\)/g, (_, target) => `](${absolute(target)})`);
  const notes = [
    `HVAC ERP as of ${date}: what changed and what a deployment must do.`,
    `New here? The [README](${base}/README.md) shows what the product does and how to run it.`,
    '',
    body,
    '',
    '---',
    `[Full changelog](${base}/CHANGELOG.md) · [Roadmap](${base}/docs/ROADMAP.md) · ` +
      `[Security policy](${base}/SECURITY.md)`,
    '',
  ].join('\n');
  writeFileSync(notesPath, notes);
}

console.log(`tag=${tag}`);
console.log(`title=${date}`);
