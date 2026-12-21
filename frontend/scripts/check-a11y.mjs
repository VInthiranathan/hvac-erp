// Fails on the accessibility mistakes a template can show by itself, so they are caught in CI
// rather than by a screen-reader user (the full audit, with axe-core in a browser, is in the
// docs/features.md, *Accessibility*):
//
//   - an icon-only button (`mat-icon-button`, `mat-mini-fab`) without an `aria-label`: a tooltip
//     is not a name;
//   - a `mat-button-toggle` whose only content is an icon or a shape, without `aria-label`;
//   - a `mat-spinner` / `mat-progress-spinner` / `mat-progress-bar` without `aria-label`;
//   - an `<img>` without `alt` (`alt=""` for a decorative one).
//
// Usage: node scripts/check-a11y.mjs   (npm run check:a11y)

import { readdirSync, readFileSync } from 'node:fs';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const app = join(root, 'src', 'app');

function* templates(dir) {
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) yield* templates(path);
    else if (entry.name.endsWith('.html')) yield path;
  }
}

/** Every opening tag of `name` with its line, attributes included (`>` inside quotes allowed). */
function* openingTags(source, name) {
  const pattern = new RegExp(`<${name}\\b(?:"[^"]*"|'[^']*'|[^'">])*>`, 'g');
  for (const match of source.matchAll(pattern)) {
    yield { tag: match[0], line: source.slice(0, match.index).split('\n').length, end: match.index + match[0].length };
  }
}

const named = (tag) => /\s(\[attr\.aria-label\]|\[aria-label\]|aria-label|\[attr\.aria-labelledby\]|aria-labelledby)=/.test(tag);

const problems = [];
for (const file of templates(app)) {
  const source = readFileSync(file, 'utf8');
  const where = (line) => `${relative(root, file)}:${line}`;

  for (const element of ['button', 'a']) {
    for (const { tag, line } of openingTags(source, element)) {
      if (/\s(mat-icon-button|mat-mini-fab)[\s>=]/.test(tag) && !named(tag)) {
        problems.push(`${where(line)}: icon-only button without aria-label`);
      }
    }
  }

  for (const { tag, line, end } of openingTags(source, 'mat-button-toggle')) {
    const content = source.slice(end, source.indexOf('</mat-button-toggle>', end));
    const text = content.replace(/<[^>]*>[^<]*<\/mat-icon>/g, '').replace(/<[^>]*>/g, '').trim();
    if (!text && !named(tag)) problems.push(`${where(line)}: icon-only button toggle without aria-label`);
  }

  for (const element of ['mat-spinner', 'mat-progress-spinner', 'mat-progress-bar']) {
    for (const { tag, line } of openingTags(source, element)) {
      if (!named(tag)) problems.push(`${where(line)}: ${element} without aria-label`);
    }
  }

  for (const { tag, line } of openingTags(source, 'img')) {
    if (!/\s(\[alt\]|alt|\[attr\.alt\])=/.test(tag)) problems.push(`${where(line)}: img without alt`);
  }
}

if (problems.length) {
  console.error(`check-a11y: ${problems.length} problem(s)\n  ${problems.join('\n  ')}`);
  process.exit(1);
}
console.log('check-a11y: icon buttons, toggles, progress indicators and images are named.');
