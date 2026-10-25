import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { basename, join, resolve, sep } from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { build } from 'vite';

// Use the existing Vite compiler; no separate test framework or dependencies.
const output = await mkdtemp(join(tmpdir(), 'diplomagit-document-tests-'));
try {
  await build({
    configFile: false,
    logLevel: 'error',
    build: {
      outDir: output,
      emptyOutDir: false,
      lib: { entry: fileURLToPath(new URL('../tests/document-formatting.test.ts', import.meta.url)), formats: ['es'], fileName: () => 'tests.mjs' },
      rolldownOptions: { external: ['node:test', 'node:assert/strict'] },
    },
  });
  const result = spawnSync(process.execPath, ['--test', join(output, 'tests.mjs')], { stdio: 'inherit' });
  if (result.error) throw result.error;
  process.exitCode = result.status ?? 1;
} finally {
  const absolute = resolve(output);
  if (absolute.startsWith(resolve(tmpdir()) + sep) && basename(absolute).startsWith('diplomagit-document-tests-'))
    await rm(absolute, { recursive: true, force: true });
}
