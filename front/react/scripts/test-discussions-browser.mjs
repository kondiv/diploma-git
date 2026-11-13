import { mkdtemp, writeFile, access, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve, basename, sep } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { spawnSync } from 'node:child_process';
import { build } from 'vite';

const candidates = [process.env.BROWSER_BINARY,
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
  '/usr/bin/chromium', '/usr/bin/chromium-browser', '/usr/bin/google-chrome',
].filter(Boolean);
let browser;
for (const candidate of candidates) {
  try { await access(candidate); browser = candidate; break; } catch { /* Try the next browser. */ }
}
if (!browser) throw new Error('Set BROWSER_BINARY to a Chrome or Edge executable.');

const output = await mkdtemp(join(tmpdir(), 'diplomagit-discussion-tests-'));
try {
  await build({
    configFile: false, logLevel: 'error',
    build: {
      outDir: output, emptyOutDir: false,
      lib: { entry: fileURLToPath(new URL('../tests/discussion-state.browser.tsx', import.meta.url)), formats: ['iife'], name: 'DiscussionTests', fileName: () => 'tests.js' },
    },
  });
  const page = join(output, 'index.html');
  await writeFile(page, '<!doctype html><meta charset="utf-8"><body><script src="tests.js"></script></body>');
  const result = spawnSync(browser, ['--headless', '--disable-gpu', '--no-first-run', '--no-default-browser-check',
    `--user-data-dir=${join(output, 'profile')}`, '--virtual-time-budget=5000', '--dump-dom', pathToFileURL(page).href],
    { encoding: 'utf8', timeout: 30000, windowsHide: true });
  if (result.error) throw result.error;
  if (result.status !== 0 || !result.stdout.includes('data-result="passed"'))
    throw new Error(`Discussion browser regression failed (exit ${result.status}, signal ${result.signal}):\n${result.stdout}\n${result.stderr}`);
  console.log('Passed: reply draft, form identity and retry requestId survive close/reopen.');
} finally {
  const absolute = resolve(output);
  if (absolute.startsWith(resolve(tmpdir()) + sep) && basename(absolute).startsWith('diplomagit-discussion-tests-'))
    await rm(absolute, { recursive: true, force: true });
}
