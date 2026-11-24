import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { copyFileSync, mkdtempSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import test from 'node:test';

const source = resolve(dirname(fileURLToPath(import.meta.url)), '..');

test('aprovação respeita ordem e é invalidada após alteração do documento', () => {
  const temp = mkdtempSync(join(tmpdir(), 'keel-codex-'));
  try {
    const base = join(temp, 'keel');
    mkdirSync(join(base, 'bin'), { recursive: true });
    mkdirSync(join(base, 'templates'));
    copyFileSync(join(source, 'bin', 'flow.mjs'), join(base, 'bin', 'flow.mjs'));
    for (const part of ['requirements', 'tasks', 'design']) copyFileSync(join(source, 'templates', `${part}.md`), join(base, 'templates', `${part}.md`));
    const run = (...args) => spawnSync(process.execPath, [join(base, 'bin', 'flow.mjs'), ...args], { encoding: 'utf8' });
    assert.equal(run('init', 'CRM-1', 'teste', 'standard').status, 0);
    assert.equal(run('approve', 'CRM-1-teste', 'tasks', 'Jonathan').status, 1);
    assert.equal(run('ready', 'CRM-1-teste').status, 2);

    const folder = join(base, 'features', 'CRM-1-teste');
    writeFileSync(join(folder, 'requirements.md'), '# História\nR1. WHEN pedido chega THE CRM SHALL registrar.\nAC-1.1 GIVEN lead WHEN cadastrar THEN salvo.\n');
    writeFileSync(join(folder, 'tasks.md'), '# Tarefas\n## T1\nVerification: `node --test`\n');
    assert.equal(run('approve', 'CRM-1-teste', 'requirements', 'Jonathan').status, 0);
    assert.equal(run('approve', 'CRM-1-teste', 'tasks', 'Jonathan').status, 0);
    assert.equal(run('ready', 'CRM-1-teste').status, 0);

    writeFileSync(join(folder, 'requirements.md'), readFileSync(join(folder, 'requirements.md'), 'utf8') + 'Mudança posterior.\n');
    assert.equal(run('ready', 'CRM-1-teste').status, 2);
    assert.equal(run('approve', 'CRM-1-teste', 'requirements', 'Jonathan').status, 0);
    assert.equal(run('ready', 'CRM-1-teste').status, 2, 'nova aprovação dos requisitos invalida tarefas');
  } finally {
    rmSync(temp, { recursive: true, force: true });
  }
});
