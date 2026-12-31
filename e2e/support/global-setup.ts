import fs from 'node:fs';
import path from 'node:path';
import { assertSafeE2eDatabase, e2eEnv } from './env';

export default async function globalSetup(): Promise<void> {
  const database = assertSafeE2eDatabase();
  fs.mkdirSync(e2eEnv.artifactsRoot, { recursive: true });
  fs.mkdirSync(e2eEnv.localVideoRoot, { recursive: true });
  fs.mkdirSync(path.join(e2eEnv.artifactsRoot, 'auth'), { recursive: true });
  console.log(`E2E database verified: ${database}`);
}
