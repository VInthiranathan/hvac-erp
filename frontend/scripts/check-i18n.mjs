// Fails when a language is incomplete, so a missing translation is caught in CI rather than shown
// to a user as a raw key. `en.json` is the reference; for every other file in public/i18n:
//
//   - the same keys, no more, no fewer;
//   - every value a non-empty string;
//   - the same {{ placeholders }} in each value.
//
// And the language lists agree: the files in public/i18n are exactly `UI_LANGUAGES`
// (src/app/core/i18n/languages.ts); `PDF_LANGUAGES` matches the label sets `PdfLabels` registers on
// the API; every file names every UI language under `nav.languages` and every PDF language under
// `pdfTemplates.languages`.
//
// Usage: node scripts/check-i18n.mjs   (npm run check:i18n)

import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const i18nDir = join(root, 'public', 'i18n');
const languagesTs = join(root, 'src', 'app', 'core', 'i18n', 'languages.ts');
const pdfLabelsCs = join(root, '..', 'backend', 'src', 'HvacErp.Application', 'Pdf', 'PdfLabels.cs');
const reference = 'en';

const problems = [];
const fail = (message) => problems.push(message);

/** The string literals of `export const <name> = [...]` in languages.ts. */
function tsList(source, name) {
  const match = source.match(new RegExp(`export const ${name} = \\[([^\\]]*)\\]`));
  if (!match) {
    fail(`languages.ts: no ${name} array found`);
    return [];
  }
  return [...match[1].matchAll(/'([^']+)'/g)].map((m) => m[1]);
}

/** `{ a: { b: 'x' } }` → `{ 'a.b': 'x' }`; anything that is not an object is a leaf. */
function flatten(node, prefix = '', out = {}) {
  for (const [key, value] of Object.entries(node)) {
    const path = prefix ? `${prefix}.${key}` : key;
    if (value !== null && typeof value === 'object' && !Array.isArray(value)) {
      flatten(value, path, out);
    } else {
      out[path] = value;
    }
  }
  return out;
}

const placeholders = (text) =>
  [...String(text).matchAll(/\{\{\s*([\w.]+)\s*\}\}/g)]
    .map((m) => m[1])
    .sort()
    .join(', ');

const sameSet = (a, b) => a.length === b.length && a.every((x) => b.includes(x));

// The language lists.
const listsSource = readFileSync(languagesTs, 'utf8');
const uiLanguages = tsList(listsSource, 'UI_LANGUAGES');
const pdfLanguages = tsList(listsSource, 'PDF_LANGUAGES');
const files = readdirSync(i18nDir)
  .filter((f) => f.endsWith('.json'))
  .map((f) => f.slice(0, -'.json'.length));

if (!sameSet(files, uiLanguages)) {
  fail(`public/i18n has [${files.join(', ')}] but UI_LANGUAGES is [${uiLanguages.join(', ')}]`);
}

if (existsSync(pdfLabelsCs)) {
  const cs = readFileSync(pdfLabelsCs, 'utf8');
  const constants = Object.fromEntries(
    [...cs.matchAll(/public const string (\w+) = "([^"]+)";/g)].map((m) => [m[1], m[2]]),
  );
  const registry = cs.match(/ByLanguage = new\([^)]*\)\s*\{([^}]*)\}/);
  const backend = registry ? [...registry[1].matchAll(/\[(\w+)\]/g)].map((m) => constants[m[1]] ?? m[1]) : [];
  if (backend.length === 0) {
    fail('PdfLabels.cs: could not read the ByLanguage registry');
  } else if (!sameSet(backend, pdfLanguages)) {
    fail(`PDF_LANGUAGES is [${pdfLanguages.join(', ')}] but PdfLabels registers [${backend.join(', ')}]`);
  }
}

// The files.
const read = (lang) => {
  try {
    return flatten(JSON.parse(readFileSync(join(i18nDir, `${lang}.json`), 'utf8')));
  } catch (error) {
    fail(`${lang}.json: ${error.message}`);
    return null;
  }
};

const base = read(reference);
if (base) {
  for (const lang of files) {
    const entries = lang === reference ? base : read(lang);
    if (!entries) continue;

    for (const [key, value] of Object.entries(entries)) {
      if (typeof value !== 'string' || value.trim() === '') {
        fail(`${lang}.json: ${key} is empty or not text`);
      }
      if (lang === reference) continue;
      if (!(key in base)) {
        fail(`${lang}.json: ${key} is not in ${reference}.json`);
      } else if (placeholders(value) !== placeholders(base[key])) {
        fail(`${lang}.json: ${key} has placeholders {${placeholders(value)}}, ${reference}.json has {${placeholders(base[key])}}`);
      }
    }
    if (lang !== reference) {
      for (const key of Object.keys(base).filter((k) => !(k in entries))) {
        fail(`${lang}.json: missing ${key}`);
      }
    }

    for (const code of uiLanguages.filter((c) => !(`nav.languages.${c}` in entries))) {
      fail(`${lang}.json: missing nav.languages.${code} (the name of a UI language)`);
    }
    for (const code of pdfLanguages.filter((c) => !(`pdfTemplates.languages.${c}` in entries))) {
      fail(`${lang}.json: missing pdfTemplates.languages.${code} (the name of a PDF language)`);
    }
  }
}

if (problems.length > 0) {
  const shown = 60;
  const more = problems.length > shown ? `\n  … and ${problems.length - shown} more` : '';
  console.error(`check-i18n: ${problems.length} problem(s)\n  ${problems.slice(0, shown).join('\n  ')}${more}`);
  process.exit(1);
}
console.log(
  `check-i18n: ${files.length} UI languages, ${Object.keys(base ?? {}).length} keys each, ${pdfLanguages.length} PDF languages — complete.`,
);
