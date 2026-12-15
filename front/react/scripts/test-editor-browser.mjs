import { mkdtemp, writeFile, access, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve, basename, sep } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { spawnSync } from 'node:child_process';
import { build } from 'vite';

const cases = {
  discussions: { entry: 'discussion-state', checks: 'reply draft, form identity and retry requestId' },
  versions: { entry: 'document-versions', checks: 'revision guards, conflicts, viewer access, preview and download' },
};
const suite = cases[process.argv[2]];
if (!suite) throw new Error('Choose a browser test: discussions or versions');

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

const output = await mkdtemp(join(tmpdir(), 'diplomagit-editor-tests-'));
try {
  await build({
    configFile: false, logLevel: 'error',
    // Режим lib в Vite не подставляет NODE_ENV в код React. В браузере объекта process нет.
    define: { 'process.env.NODE_ENV': JSON.stringify('production') },
    build: {
      outDir: output, emptyOutDir: false,
      lib: { entry: fileURLToPath(new URL(`../tests/${suite.entry}.browser.tsx`, import.meta.url)), formats: ['iife'], name: 'EditorTests', fileName: () => 'tests.js' },
    },
  });
  const page = join(output, 'index.html');
  await writeFile(page, `<!doctype html><meta charset="utf-8"><body>
    <script>window.onerror = message => { document.body.textContent = String(message); };</script>
    <script src="tests.js"></script></body>`);
  const result = spawnSync(browser, ['--headless', '--disable-gpu', '--no-first-run', '--no-default-browser-check',
    `--user-data-dir=${join(output, 'profile')}`, '--virtual-time-budget=5000', '--dump-dom', pathToFileURL(page).href],
    { encoding: 'utf8', timeout: 30000, windowsHide: true });
  if (result.error) throw result.error;
  if (result.status !== 0 || !result.stdout.includes('data-result="passed"'))
    throw new Error(`${suite.entry} browser regression failed (exit ${result.status}, signal ${result.signal}):\n${result.stdout}\n${result.stderr}`);
  console.log(`Passed: ${suite.checks}.`);
} finally {
  const absolute = resolve(output);
  if (absolute.startsWith(resolve(tmpdir()) + sep) && basename(absolute).startsWith('diplomagit-editor-tests-'))
    await rm(absolute, { recursive: true, force: true });
}
