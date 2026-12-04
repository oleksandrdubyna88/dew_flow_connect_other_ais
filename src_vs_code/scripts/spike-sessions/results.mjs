// The results draft of the spike: the facts S1..S4 as one table each, and the closing table "the product may rely on" in the words of
// RESULTS_s1_spike.md (story s1, task t2). The draft says what the run measured; the lead decides rules R1 and R2 of the SPEC from it.

/**
 * One table cell. The words come from other programs (creds' error and hint, a terminal name), and the draft is read as Markdown: `|` would end the cell, `<`, `>`, `[`, a backtick and `\` would make
 * markup or a link, and a line break would end the row (security verify E2S-22).
 */
export const cell = (value) => String(value ?? '').replaceAll(/[\\|<>[\]`]/gu, (one) => `\\${one}`).replaceAll(/\r\n|\r|\n/gu, ' ');
const row = (...cells) => `| ${cells.map(cell).join(' | ')} |`;

/** The ssh command's own end (S2b): the exit codes of the ended executions that started with `ssh `, or `none`. */
const sshEnds = (one) => (Array.isArray(one?.shell?.ends) ? one.shell.ends.filter((end) => end.isSsh) : []);
const exitText = (end) => (typeof end.exitCode === 'number' ? String(end.exitCode) : 'undefined');
export const sshExitText = (one) => (sshEnds(one).length === 0 ? 'none' : sshEnds(one).map(exitText).join(', '));

/** The drop row from the end of the ssh command of the cut case. */
const shellDropped = (end) => (end === undefined ? 'none: no end of an ssh command was recorded for the cut connection (shell integration missing?)'
  : (end.exitCode === 255 ? 'exit code 255 of the ssh command (shell execution end event)' : `none: the cut connection ended the ssh command with exit code ${exitText(end)}`));

/** The signal of a dropped session, read from the three cases: a close event with a code other than 0 for the cut connection. */
export function signals(facts) {
  const cases = Array.isArray(facts.S2?.cases) ? facts.S2.cases : [];
  const byId = (id) => cases.find((one) => one.case === id);
  const event = (one) => (typeof one?.closeEvent === 'object' ? one.closeEvent : undefined);
  const cut = event(byId('ssh-cut'));
  const clean = event(byId('tmux-ended'));
  const user = event(byId('person-closes'));
  // S2b first: since run 6 the terminal does not close when ssh ends, so the signal is the exit code of the ssh COMMAND (255 for a drop, 0 for a clean end).
  const cutSsh = sshEnds(byId('ssh-cut'))[0];
  const cleanSsh = sshEnds(byId('tmux-ended'))[0];
  const viaShell = cutSsh !== undefined || cleanSsh !== undefined;
  const dropped = viaShell ? shellDropped(cutSsh) : cut === undefined ? 'none: no close event was recorded for the cut connection'
    : (cut.code === 'undefined' || cut.code === 0 ? `none: the cut connection closed the terminal with code ${cut.code}, reason ${cut.reason}` : `exitStatus.code ${cut.code}, reason ${cut.reason}`);
  const cleanEnd = viaShell ? (cleanSsh === undefined ? 'not measured' : `exit code ${exitText(cleanSsh)} of the ssh command (shell execution end event)`) : (clean === undefined ? 'not measured' : `exitStatus.code ${clean.code}, reason ${clean.reason}`);
  const byPerson = user === undefined ? 'not measured' : `exitStatus.code ${user.code}, reason ${user.reason}`;
  const droppedDiffers = viaShell ? (cutSsh !== undefined && cleanSsh !== undefined && cutSsh.exitCode !== cleanSsh.exitCode) : (cut !== undefined && clean !== undefined && (cut.code !== clean.code || cut.reason !== clean.reason));
  const files = Array.isArray(facts.S3?.files) ? facts.S3.files : [];
  const pngOk = files.some((one) => one.equal === true);

  return { dropped, cleanEnd, byPerson, droppedDiffers, pngOk, png: pngOk ? `creds_exec with the fixed line; ${files.filter((one) => one.equal).map((one) => `${one.bytes} bytes`).join(', ')} with an equal sha256. The data is visible in the host process list: not for real images without a stdin road` : 'none, needs a creds change (or the spike did not run S3)' };
}

/** The markdown of the draft. `results` = { startedAt, finishedAt?, host, facts }. */
export function render(results) {
  const { host, facts } = results;
  const s = signals(facts);
  const lines = [`# Spike s1 results DRAFT (${results.label})`, '', `Started ${results.startedAt}${results.finishedAt === undefined ? ' (the run is not finished)' : `, finished ${results.finishedAt}`}. A draft written by the driver; the lead copies it into RESULTS_s1_spike.md.`, ''];
  lines.push('## The host', '', row('Fact', 'Value'), row('---', '---'));
  for (const [key, value] of Object.entries(host ?? {})) { lines.push(row(key, Array.isArray(value) ? value.join(', ') : value)); }
  lines.push('', '## S1 the road', '', row('Row', 'Value'), row('---', '---'));
  const s1 = facts.S1 ?? {};
  lines.push(row('status', `${s1.status ?? 'not started'}${s1.reason === undefined ? '' : `: ${s1.reason}`}`), row('road', s1.road ?? 'none'), row('more creds-mcp binaries of the creds extension', (s1.candidates ?? []).slice(1).join(', ') || 'none'), row('binaries of other extensions (named, never started)', (s1.others ?? []).join(', ') || 'none'), row('creds-mcp ends at the end of stdin', s1.exitsAtEndOfStdin ?? 'not measured'), row('creds-mcp --version', s1.version ?? ''), row('initialize', s1.initialize ?? ''), row('tools', Array.isArray(s1.tools) ? s1.tools.join(', ') : s1.tools ?? ''));
  lines.push('', '## S4 the dialogs and the times', '', row('Call', 'Outcome', 'ms', 'Dialog (the person said)', 'Error / hint as creds wrote them'), row('---', '---', '---', '---', '---'));
  const calls = [['creds_folders', facts['S4-plain']?.creds_folders], ['creds_list', facts['S4-plain']?.creds_list], ['creds_create', facts['S4-create']]];
  for (const one of (facts.S2?.cases ?? [])) { calls.push([`${one.tool} (${one.case})`, one.call]); }
  if (facts.S2?.credsRun !== undefined) { calls.push(['creds_run (naming probe)', facts.S2.credsRun.call]); }
  for (const one of (facts.S3?.files ?? [])) { calls.push([`creds_exec (PNG ${one.bytes} bytes)`, one.call]); }
  for (const [name, one] of calls) { if (one !== undefined) { lines.push(row(name, one.outcome, one.ms, one.dialog ?? '', one.error === undefined ? (one.sentence ?? '') : `${one.error} / ${one.hint}`)); } }
  const wait = facts['S4-wait'] ?? {};
  lines.push('', row('Second-call test', 'Value'), row('---', '---'), row('status', `${wait.status ?? 'not started'}${wait.reason === undefined ? '' : `: ${wait.reason}`}`), row('creds answers a second call while a dialog waits', wait.answersSecondCall ?? wait.firstCallEndedBeforeProbe ?? 'not measured'), row('first call waited (ms)', wait.firstWaitedMs ?? ''), row('creds gives up after', wait.credsGivesUpAfter ?? 'not measured'));
  lines.push('', '## S2 the close events', '', row('Case', 'Tool', 'Terminal name', 'code', 'reason', 'ms after the instruction', 'ssh command ended: exit code', 'shell integration'), row('---', '---', '---', '---', '---', '---', '---', '---'));
  for (const one of (facts.S2?.cases ?? [])) {
    const event = typeof one.closeEvent === 'object' ? one.closeEvent : undefined;
    lines.push(row(one.doneBy === undefined ? one.case : `${one.case} (${one.doneBy})`, one.tool, one.terminalName ?? one.terminal ?? one.opened ?? '', event?.code ?? one.closeEvent ?? '', event?.reason ?? '', one.afterMs ?? '', sshExitText(one), one.shell === undefined ? '' : `${one.shell.integration}; remote prompt ${one.shell.remotePrompt ?? 'not measured'}`));
  }
  if (facts.S2?.credsRun !== undefined) { lines.push(row('creds_run naming probe', 'creds_run', facts.S2.credsRun.terminalName ?? facts.S2.credsRun.terminal ?? facts.S2.credsRun.opened ?? '', '', '', '')); }
  if (facts.S2?.status === 'not run') { lines.push('', `S2 not run: ${cell(facts.S2.reason)}`); }
  lines.push('', '## S3 the PNG', '', row('Bytes', 'Base64 chars', 'Local sha256', 'Host sha256', 'Equal'), row('---', '---', '---', '---', '---'));
  for (const one of (facts.S3?.files ?? [])) { lines.push(row(one.bytes, one.base64Chars, one.localSha256, one.remoteSha256, one.equal)); }
  if (facts.S3?.status === 'not run') { lines.push('', `S3 not run: ${cell(facts.S3.reason)}`); }
  lines.push('', '## The product may rely on (proposed by the driver; the lead checks each row)', '', row('Rely on', 'Value', 'Proof row'), row('---', '---', '---'));
  lines.push(row('the signal of a dropped session', s.dropped, 'S2, case ssh-cut'), row('the signal of a clean end', s.cleanEnd, 'S2, case tmux-ended'), row('a close by the person', s.byPerson, 'S2, case person-closes'), row('the PNG road', s.png, 'S3'));
  lines.push('', `Rule R1 (no automatic reconnect): ${s.dropped.startsWith('none') ? 'APPLIES. The spike shows no signal for a dropped session. The lead asks the owner at once.' : (s.droppedDiffers ? 'does not apply: the cut connection differs from the clean end.' : 'CHECK: the cut connection looks like the clean end.')}`);
  lines.push(`Rule R2 (no PNG road): ${s.pngOk ? 'does not apply.' : 'APPLIES or S3 did not run. The lead asks the owner at once.'}`, '');

  return lines.join('\n');
}

/** Whether the extension may start the run by itself: not when this run folder already holds a results file (a window that was reloaded must not overwrite the draft; security verify E2S-19). */
export const autoRunAllowed = (outBase, exists) => !exists(`${outBase}.json`);
