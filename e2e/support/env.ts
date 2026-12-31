import fs from 'node:fs';
import path from 'node:path';

const cwd = process.cwd();
export const repoRoot = path.basename(cwd) === 'e2e' ? path.dirname(cwd) : cwd;

function loadEnvFile(file: string): void {
  if (!fs.existsSync(file)) return;
  for (const rawLine of fs.readFileSync(file, 'utf8').split(/\r?\n/)) {
    const line = rawLine.trim();
    if (!line || line.startsWith('#')) continue;
    const separator = line.indexOf('=');
    if (separator <= 0) continue;
    const key = line.slice(0, separator).trim();
    const value = line
      .slice(separator + 1)
      .trim()
      .replace(/^"(.*)"$/, '$1')
      .replace(/^'(.*)'$/, '$1');
    if (process.env[key] === undefined) process.env[key] = value;
  }
}

loadEnvFile(path.join(repoRoot, 'e2e', '.env'));

function value(key: string, fallback: string): string {
  const current = process.env[key];
  return current === undefined || current === '' ? fallback : current;
}

const dbName = value('E2E_DB_NAME', 'tradingclub_e2e');
const connectionString = value(
  'E2E_DATABASE_CONNECTION',
  `Host=${value('E2E_DB_HOST', 'localhost')};Port=${value('E2E_DB_PORT', '55432')};Database=${dbName};Username=${value(
    'E2E_DB_USER',
    'postgres',
  )};Password=${value('E2E_DB_PASSWORD', 'e2e')}`,
);

export const e2eEnv = {
  repoRoot,
  artifactsRoot: path.join(repoRoot, 'e2e', '.artifacts'),
  localVideoRoot: path.join(repoRoot, 'e2e', '.artifacts', 'academy-media'),
  backendUrl: value('E2E_BACKEND_URL', 'http://localhost:5280').replace(/\/$/, ''),
  customerUrl: value('E2E_CUSTOMER_URL', 'http://localhost:4200').replace(/\/$/, ''),
  adminUrl: value('E2E_ADMIN_URL', 'http://localhost:4300').replace(/\/$/, ''),
  connectionString,
  dbName,
  dbHost: value('E2E_DB_HOST', 'localhost'),
  dbPort: value('E2E_DB_PORT', '55432'),
  dbUser: value('E2E_DB_USER', 'postgres'),
  dbPassword: value('E2E_DB_PASSWORD', 'e2e'),
  jwtKey: value('E2E_JWT_KEY', 'E2E_ONLY_JWT_SECRET_KEY_32_CHARS_MINIMUM_123'),
  playbackKey: value('E2E_ACADEMY_PLAYBACK_KEY', 'E2E_ONLY_ACADEMY_PLAYBACK_TOKEN_KEY_32'),
  adminEmail: value('E2E_ADMIN_EMAIL', 'admin@tradingclub.local'),
  adminPassword: value('E2E_ADMIN_PASSWORD', 'Admin12345!'),
  adminFullName: value('E2E_ADMIN_FULL_NAME', 'Test Admin'),
  reuseServers: value('E2E_REUSE_SERVERS', '0') === '1',
};

export function databaseNameFromConnectionString(connectionString: string): string | null {
  const match = connectionString.match(/(?:^|;)\s*(?:Database|Initial Catalog)\s*=\s*([^;]+)/i);
  return match ? match[1].trim() : null;
}

export function assertSafeE2eDatabase(connectionString = e2eEnv.connectionString): string {
  const name = databaseNameFromConnectionString(connectionString);
  if (!name || !name.toLowerCase().endsWith('_e2e')) {
    throw new Error(
      `Refusing to run: database name "${name ?? '(missing)'}" must end with "_e2e". Never point E2E at the development database.`,
    );
  }
  return name;
}
