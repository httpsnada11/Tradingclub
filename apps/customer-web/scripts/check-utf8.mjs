#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';

const roots = process.argv.slice(2);
const targets = roots.length > 0 ? roots : [
  path.resolve(process.cwd(), 'src'),
  path.resolve(process.cwd(), '../../backend'),
];

const ignore = new Set(['node_modules', 'dist', '.git', 'bin', 'obj', '.angular']);
const decoder = new TextDecoder('utf-8', { fatal: true });
const bad = [];

function walk(dir) {
  let entries;
  try {
    entries = fs.readdirSync(dir, { withFileTypes: true });
  } catch {
    return;
  }
  for (const entry of entries) {
    if (ignore.has(entry.name)) continue;
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      walk(full);
      continue;
    }
    if (!entry.isFile()) continue;
    let bytes;
    try {
      bytes = fs.readFileSync(full);
    } catch {
      continue;
    }
    let text;
    try {
      text = decoder.decode(bytes);
    } catch (error) {
      bad.push(`${full}: invalid UTF-8 (${error.message})`);
      continue;
    }
    if (text.includes('\uFFFD')) {
      const lines = text.split(/\r?\n/);
      lines.forEach((line, index) => {
        if (line.includes('\uFFFD')) bad.push(`${full}:${index + 1}: contains U+FFFD replacement character`);
      });
    }
  }
}

for (const target of targets) {
  walk(target);
}

if (bad.length > 0) {
  console.error('UTF-8 scan failed:');
  for (const item of bad) console.error(`- ${item}`);
  process.exit(1);
}

console.log(`UTF-8 scan passed (${targets.join(', ')})`);
