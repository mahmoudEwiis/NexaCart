// Starts the API with an empty store: a new database, and no images or emails of earlier runs.
import { spawn, spawnSync } from 'node:child_process';
import { rmSync } from 'node:fs';
import { join } from 'node:path';

const backend = join(import.meta.dirname, '../../../backend');
const files = join(import.meta.dirname, '.data');
const connection =
  process.env.NEXACART_E2E_CONNECTION ??
  'Server=.\\SQLEXPRESS;Database=NexaCartDb_E2E;Trusted_Connection=True;TrustServerCertificate=True';

const database = /(?:Database|Initial Catalog)\s*=\s*([^;]+)/i.exec(connection)?.[1].trim();
if (!database?.endsWith('_E2E')) {
  throw new Error(`Refusing to drop '${database}': its name must end with _E2E.`);
}

const env = {
  ...process.env,
  ConnectionStrings__DefaultConnection: connection,
  Jwt__Key: 'end-to-end-tests-only-signing-key-0123456789',
  Email__PickupDirectory: join(files, 'emails'),
  Images__Directory: join(files, 'images'),
  // Whatever a developer has in appsettings.Local.json.
  Payments__Provider: 'Fake',
  // All tests come from one address.
  RateLimiting__CredentialsPerMinute: '100000',
  RateLimiting__SessionPerMinute: '100000',
};
const release = ['--configuration', 'Release'];
const projects = ['-p', 'src/NexaCart.Infrastructure', '-s', 'src/NexaCart.API', '--no-build'];

function run(...args) {
  const { status, error } = spawnSync('dotnet', args, { cwd: backend, env, stdio: 'inherit' });
  if (status !== 0) {
    throw error ?? new Error(`dotnet ${args.join(' ')} failed`);
  }
}

rmSync(files, { recursive: true, force: true });
run('tool', 'restore');
// Another configuration than for development, whose files are locked on Windows while the API runs.
run('build', 'src/NexaCart.API', ...release);
run('ef', 'database', 'drop', '--force', ...projects, ...release);
run('ef', 'database', 'update', ...projects, ...release);

const api = spawn(
  'dotnet',
  ['run', '--project', 'src/NexaCart.API', '--no-build', '--no-launch-profile', ...release],
  { cwd: backend, env, stdio: 'inherit' },
);
api.on('exit', (code) => process.exit(code ?? 1));
for (const signal of ['SIGINT', 'SIGTERM']) {
  process.on(signal, () => api.kill(signal));
}
