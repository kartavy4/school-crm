// Focused tests of the disposable-environment helper with Node built-ins only (node:test).
// Run: node --test "scripts/lib/*.test.mjs"
import test from 'node:test';
import assert from 'node:assert/strict';
import { EventEmitter } from 'node:events';
import { mkdtemp, rm, stat } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { createResourceRegistry, DockerFailure, runDocker, startDisposablePostgres } from './disposable-environment.mjs';

// A minimal fake runner: it records the calls and replays a scripted result without Docker.
function fakeRunner(plan = []) {
  const calls = [];
  const responder = typeof plan === 'function' ? plan : (() => plan.shift() ?? { code: 0 });
  const runner = (command, args) => {
    calls.push([command, ...args]);
    const child = new EventEmitter();
    child.stdout = new EventEmitter();
    child.stderr = new EventEmitter();
    const step = responder(args, calls.length - 1) ?? { code: 0 };
    queueMicrotask(() => {
      if (step.stderr) child.stderr.emit('data', Buffer.from(step.stderr));
      if (step.stdout) child.stdout.emit('data', Buffer.from(step.stdout));
      child.emit('close', step.code ?? 0);
    });
    return child;
  };
  return { runner, calls };
}

// Captures everything the helper writes to the console during the call.
async function captureConsole(action) {
  const written = [];
  const originalOut = process.stdout.write.bind(process.stdout);
  const originalError = process.stderr.write.bind(process.stderr);
  process.stdout.write = chunk => { written.push(String(chunk)); return true; };
  process.stderr.write = chunk => { written.push(String(chunk)); return true; };
  try { await action(); }
  finally { process.stdout.write = originalOut; process.stderr.write = originalError; }
  return written;
}

test('ошибка Docker не содержит аргументов, stdout и stderr', async () => {
  const secret = 'canary-secret-value-9f3a';
  const { runner } = fakeRunner([{ code: 17, stdout: `stdout ${secret}`, stderr: `stderr ${secret}` }]);
  await assert.rejects(
    () => runDocker(['run', '--env', `POSTGRES_PASSWORD=${secret}`, 'image'], { runner, allowFailure: false }),
    error => {
      assert.ok(error instanceof DockerFailure);
      assert.equal(error.code, 17);
      assert.equal(error.category, 'run');
      assert.ok(!error.message.includes(secret), 'сообщение не содержит секрет');
      assert.ok(!JSON.stringify(error).includes(secret), 'объект ошибки не содержит секрет');
      assert.ok(!error.stack.includes(secret), 'трассировка не содержит секрет');
      return true;
    });
});

test('вывод команды не попадает в консоль, а секрет не печатается', async () => {
  const secret = 'canary-secret-value-1122';
  const { runner } = fakeRunner([{ code: 3, stdout: `stdout ${secret}`, stderr: `stderr ${secret}` }]);
  const written = await captureConsole(async () => {
    const result = await runDocker(['exec', 'name', 'sh', '-c', secret], { runner, allowFailure: true });
    // Вывод возвращается вызывающему и может быть проверен им отдельно.
    assert.equal(result.code, 3);
    assert.ok(result.stderr.includes(secret));
  });
  const printed = written.join('');
  assert.ok(!printed.includes(secret), 'в консоль не попал вывод команды');
  assert.ok(printed.length === 0, 'в консоль ничего не выведено');
});

test('диагностика пишется в защищённый файл и не печатается', async () => {
  const directory = await mkdtemp(join(tmpdir(), 'schoolcrm-helper-test-'));
  try {
    const file = join(directory, 'diagnostics.log');
    const { runner } = fakeRunner([{ code: 5, stderr: 'noise' }]);
    await runDocker(['build', '.'], { runner, allowFailure: true, diagnosticsFile: file });
    assert.equal(((await stat(file)).mode & 0o777).toString(8), '600');
  } finally {
    await rm(directory, { recursive: true, force: true });
  }
});

test('незавершённый запуск PostgreSQL удаляет только созданные ресурсы', async () => {
  const { runner, calls } = fakeRunner(args => args.includes('pg_isready') ? { code: 1 } : { code: 0 });
  const registry = createResourceRegistry({ runner });
  await assert.rejects(() => startDisposablePostgres({
    network: 'schoolcrm-test-network', name: 'schoolcrm-test-db', networkExists: false, registry, runner,
    readyTimeoutMs: 50, readyIntervalMs: 10
  }), /PostgreSQL/);
  const removals = calls.filter(call => call[1] === 'rm' || call[1] === 'network').map(call => call.join(' '));
  assert.ok(removals.some(line => line.includes('schoolcrm-test-db')), 'контейнер удалён');
  assert.ok(removals.some(line => line.includes('schoolcrm-test-network')), 'сеть удалена');
});

test('чужая сеть (networkExists) не удаляется при сбое запуска', async () => {
  const { runner, calls } = fakeRunner(args => args.includes('pg_isready') ? { code: 1 } : { code: 0 });
  const registry = createResourceRegistry({ runner });
  await assert.rejects(() => startDisposablePostgres({
    network: 'schoolcrm-caller-network', name: 'schoolcrm-test-db', networkExists: true, registry, runner,
    readyTimeoutMs: 50, readyIntervalMs: 10
  }), /PostgreSQL/);
  const removals = calls.filter(call => call[1] === 'rm' || call[1] === 'network').map(call => call.join(' '));
  assert.ok(removals.some(line => line.includes('schoolcrm-test-db')));
  assert.ok(!removals.some(line => line.includes('schoolcrm-caller-network')), 'чужая сеть не удаляется');
});

test('реестр удаляет только зарегистрированные имена', async () => {
  const { runner, calls } = fakeRunner([]);
  const registry = createResourceRegistry({ runner });
  registry.ownContainer('schoolcrm-owned-container');
  registry.ownVolume('schoolcrm-owned-volume');
  registry.ownNetwork('schoolcrm-owned-network');
  await registry.cleanup();
  const removals = calls.map(call => call.join(' '));
  assert.ok(removals.some(line => line.includes('schoolcrm-owned-container')));
  assert.ok(removals.some(line => line.includes('schoolcrm-owned-volume')));
  assert.ok(removals.some(line => line.includes('schoolcrm-owned-network')));
  assert.ok(!removals.some(line => line.includes('schoolcrm-other')), 'чужие имена не трогаются');
});
