// Fails on high or critical npm advisories (CI's Security job; `node scripts/audit-check.mjs`).
//
// - Production dependencies (what ships in the bundle): any finding fails, no exceptions.
// - The whole tree (build and test tooling too): any finding fails unless its package is listed in
//   audit-allowlist.json with a reason and an `until` date. An entry past its date fails as well, so
//   an exception is revisited rather than forgotten.
//
// A package flagged only because it depends on a vulnerable one is reported through that one.
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const blocking = new Set(['high', 'critical']);
const inActions = process.env.GITHUB_ACTIONS === 'true';

function audit(extraArgs) {
  let output;
  try {
    output = execFileSync('npm', ['audit', '--json', ...extraArgs], {
      cwd: root,
      encoding: 'utf8',
      maxBuffer: 64 * 1024 * 1024,
      stdio: ['ignore', 'pipe', 'inherit'],
    });
  } catch (error) {
    // npm audit exits non-zero when it finds anything; the report is still on stdout.
    output = error.stdout;
    if (!output) throw error;
  }
  const report = JSON.parse(output);
  if (report.error) {
    throw new Error(`npm audit failed: ${report.error.summary ?? JSON.stringify(report.error)}`);
  }
  return findings(report);
}

/** Packages with at least one high / critical advisory of their own, with those advisories. */
function findings(report) {
  return Object.entries(report.vulnerabilities ?? {})
    .map(([name, entry]) => ({
      name,
      advisories: entry.via.filter((via) => typeof via === 'object' && blocking.has(via.severity)),
    }))
    .filter((finding) => finding.advisories.length > 0);
}

function describe(finding) {
  const lines = finding.advisories.map((a) => `    ${a.severity}: ${a.title} (${a.url})`);
  return [`  ${finding.name}`, ...lines].join('\n');
}

const allowlist = JSON.parse(readFileSync(join(root, 'audit-allowlist.json'), 'utf8'));
const today = new Date().toISOString().slice(0, 10);
const problems = [];

const production = audit(['--omit=dev']);
if (production.length > 0) {
  problems.push(
    `Production dependencies with high / critical advisories:\n${production.map(describe).join('\n')}`,
  );
}

const expired = allowlist.filter((entry) => entry.until < today);
if (expired.length > 0) {
  problems.push(
    `audit-allowlist.json entries past their date — fix them or renew with a reason:\n${expired
      .map((entry) => `  ${entry.package} (until ${entry.until}): ${entry.reason}`)
      .join('\n')}`,
  );
}

const allowed = new Set(
  allowlist.filter((entry) => entry.until >= today).map((entry) => entry.package),
);
const everything = audit([]);
const refused = everything.filter((finding) => !allowed.has(finding.name));
if (refused.length > 0) {
  problems.push(
    `Dependencies with high / critical advisories:\n${refused.map(describe).join('\n')}`,
  );
}

for (const finding of everything.filter((finding) => allowed.has(finding.name))) {
  const entry = allowlist.find((e) => e.package === finding.name);
  const message = `${finding.name}: ${finding.advisories.length} high / critical advisories allowed until ${entry.until} — ${entry.reason}`;
  console.log(
    inActions ? `::warning title=npm audit allowlist::${message}` : `Allowed: ${message}`,
  );
}

if (problems.length > 0) {
  console.error(problems.join('\n\n'));
  process.exit(1);
}

console.log('npm audit: no high or critical advisories outside audit-allowlist.json.');
