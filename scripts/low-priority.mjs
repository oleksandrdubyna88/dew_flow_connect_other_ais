#!/usr/bin/env node
// Runs a command at lowered CPU priority, with its exit code and output intact (see src_vs_code/scripts/lower-priority.mjs):
//
//   node scripts/low-priority.mjs ./src_mcp/tests/bin/Debug/net10.0/CoaiMcp.Tests
//
// The command is started by path or name with no shell, so on Windows name the .exe (a .cmd shim needs a shell).
import { spawnSync } from 'node:child_process';
import os from 'node:os';
import '../src_vs_code/scripts/lower-priority.mjs';

const [command, ...args] = process.argv.slice(2);
if (command === undefined) {
  process.stderr.write('usage: node scripts/low-priority.mjs <command> [args...]\n');
  process.exit(2);
}
const result = spawnSync(command, args, { stdio: 'inherit' });
if (result.error !== undefined) {
  process.stderr.write(`low-priority: ${command}: ${result.error.message}\n`);
  process.exit(127);
}
process.exit(result.status ?? 128 + (os.constants.signals[result.signal] ?? 0));
