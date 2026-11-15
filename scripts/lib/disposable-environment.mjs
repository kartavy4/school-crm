// Shared helpers for the disposable verification scripts. Node built-ins and Docker only.
//
// Security rules of this module:
//  * raw argv, stdout and stderr of Docker never appear in an error message or in the console;
//  * a failed Docker call reports only the operation category and the exit code;
//  * stdout is captured by default and never printed; only a build may inherit it (opt-in);
//  * stderr is always drained, so a child process can never block on a full pipe;
//  * diagnostics can be written to a protected file (0600) on explicit request, never to stdout;
//  * every created resource is registered by its exact name and only those names are removed.
import { spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { chmod, mkdir, open, rm, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { homedir } from 'node:os';

const SAFE_CATEGORIES = new Set(['build', 'run', 'exec', 'cp', 'network', 'volume', 'ps', 'logs', 'images', 'rm', 'restart']);

export class DockerFailure extends Error {
  constructor(category, code) {
    // Only the operation category and the exit code are exposed: no arguments, no output.
    super(`Команда Docker «${category}» завершилась с кодом ${code}.`);
    this.name = 'DockerFailure';
    this.category = category;
    this.code = code;
  }
}

function categoryOf(args) {
  const first = String(args[0] ?? '');
  return SAFE_CATEGORIES.has(first) ? first : 'операция';
}

export function runDocker(args, { allowFailure = false, runner = spawn, diagnosticsFile = null, cwd = process.cwd(), inheritStdout = false } = {}) {
  return new Promise((resolve, reject) => {
    // stdout is captured and returned to the caller; it is never printed unless a build asks for it.
    const child = runner('docker', args, { cwd, stdio: ['ignore', inheritStdout ? 'inherit' : 'pipe', 'pipe'] });
    let stdout = '';
    let stderr = '';
    let settled = false;
    child.stdout?.on('data', chunk => { stdout += chunk.toString(); });
    child.stderr?.on('data', chunk => { stderr += chunk.toString(); });
    const finish = async (code) => {
      // The child can emit both 'error' and 'close': the first result wins.
      if (settled) return;
      settled = true;
      if (diagnosticsFile && (stdout || stderr)) {
        try {
          await writeFile(diagnosticsFile, `operation=${categoryOf(args)} exit=${code}\n--- stdout ---\n${stdout}\n--- stderr ---\n${stderr}`,
            { mode: 0o600 });
          await chmod(diagnosticsFile, 0o600);
        } catch { /* diagnostics are optional */ }
      }
      if (code === 0 || allowFailure) resolve({ code: code ?? 1, stdout, stderr });
      else reject(new DockerFailure(categoryOf(args), code ?? 1));
    };
    child.on('error', () => finish(1));
    child.on('close', code => finish(code));
  });
}

export function randomName(prefix) {
  return `${prefix}-${randomBytes(6).toString('hex')}`;
}

export function delay(milliseconds) {
  return new Promise(done => setTimeout(done, milliseconds));
}

// Registry of the resources a script owns. Cleanup removes exactly the registered names.
export function createResourceRegistry({ runner = spawn } = {}) {
  const containers = new Set();
  const networks = new Set();
  const volumes = new Set();
  let cleaning = null;

  const registry = {
    containers, networks, volumes,
    ownContainer(name) { containers.add(name); return name; },
    ownNetwork(name) { networks.add(name); return name; },
    ownVolume(name) { volumes.add(name); return name; },
    async cleanup() {
      if (cleaning) return cleaning;
      cleaning = (async () => {
        for (const name of containers) await runDocker(['rm', '--force', name], { allowFailure: true, runner });
        for (const name of volumes) await runDocker(['volume', 'rm', name], { allowFailure: true, runner });
        for (const name of networks) await runDocker(['network', 'rm', name], { allowFailure: true, runner });
        containers.clear(); volumes.clear(); networks.clear();
      })();
      return cleaning;
    },
    // Orderly shutdown on interruption: cleanup runs once and the process exits with a non-zero code.
    installSignalHandlers() {
      const stop = async () => {
        await registry.cleanup();
        process.exitCode = 130;
        process.exit(130);
      };
      process.once('SIGINT', stop);
      process.once('SIGTERM', stop);
    }
  };
  return registry;
}

// A disposable PostgreSQL on an internal network: no published port, no volume, tmpfs data only.
// The container is registered before it is created, so a failed start is cleaned up as well.
// A network passed with networkExists belongs to the caller and is never removed here.
export async function startDisposablePostgres({ network, name, database = 'schoolcrm_check', user = 'schoolcrm_check', subnet, networkExists = false, registry, runner = spawn, readyTimeoutMs = 60_000, readyIntervalMs = 1_000 }) {
  const owner = registry ?? createResourceRegistry({ runner });
  const ownsNetwork = !networkExists;
  if (ownsNetwork) owner.ownNetwork(network);
  const password = randomBytes(24).toString('hex');
  try {
    if (ownsNetwork) {
      await runDocker(['network', 'create', '--internal', ...(subnet ? ['--subnet', subnet] : []), network], { runner });
    }
    owner.ownContainer(name);
    await runDocker(['run', '--detach', '--name', name, '--network', network,
      '--tmpfs', '/var/lib/postgresql/data:rw,mode=0700',
      '--env', `POSTGRES_DB=${database}`, '--env', `POSTGRES_USER=${user}`, '--env', `POSTGRES_PASSWORD=${password}`,
      'postgres:17.11-alpine'], { runner });
    const deadline = Date.now() + readyTimeoutMs;
    let ready = false;
    while (Date.now() < deadline) {
      // Readiness is checked over TCP: during the init phase the server answers only on the socket.
      const probe = await runDocker(['exec', name, 'pg_isready', '-h', '127.0.0.1', '-p', '5432', '-U', user, '-d', database], { allowFailure: true, runner });
      if (probe.code === 0) { ready = true; break; }
      await delay(readyIntervalMs);
    }
    if (!ready) throw new Error('Временная PostgreSQL не запустилась.');
    return {
      network, name, database, user, password,
      connectionString: `Host=${name};Port=5432;Database=${database};Username=${user};Password=${password};Timeout=10;Command Timeout=60`,
      // SQL runs inside the container; only the plain result text leaves the container.
      async sql(query, { database: target = database } = {}) {
        const result = await runDocker(['exec', name, 'psql', '-U', user, '-d', target, '-v', 'ON_ERROR_STOP=1', '-tA', '-c', query],
          { allowFailure: true, runner });
        if (result.code !== 0) throw new Error(`Запрос к временной базе не выполнен (код ${result.code}).`);
        return result;
      },
      async cleanup() {
        await owner.cleanup();
      }
    };
  } catch (error) {
    // Partial creation: the registered resources are removed (with a shared registry — all resources of the run).
    // A network created by the caller is never registered here and is not removed.
    await owner.cleanup();
    throw error;
  }
}

// Protected storage outside the repository: 0700 directory, 0600 files.
export async function protectedDirectory(prefix) {
  const root = join(homedir(), '.local', 'share', 'schoolcrm', 'backups');
  const directory = join(root, `${prefix}-${randomBytes(4).toString('hex')}`);
  await mkdir(directory, { recursive: true, mode: 0o700 });
  await chmod(directory, 0o700);
  return {
    directory,
    async writeFile(name, content) {
      const path = join(directory, name);
      await writeFile(path, content, { mode: 0o600 });
      await chmod(path, 0o600);
      return path;
    },
    async mode(name) {
      const handle = await open(join(directory, name), 'r');
      try { const stats = await handle.stat(); return (stats.mode & 0o777).toString(8).padStart(4, '0'); }
      finally { await handle.close(); }
    },
    async directoryMode() {
      const handle = await open(directory, 'r');
      try { const stats = await handle.stat(); return (stats.mode & 0o777).toString(8).padStart(4, '0'); }
      finally { await handle.close(); }
    }
  };
}

export async function removeDirectory(path) {
  await rm(path, { recursive: true, force: true });
}
