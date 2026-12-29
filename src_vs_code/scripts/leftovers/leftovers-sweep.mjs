// The start-of-run sweep over the real temp root (§4 of the owned-temp contract; the sections are named in `owned.mjs`).
//
// Scope selects, liveness authorises, uncertainty preserves. A resource is removed only on TWO keys, both required:
//   scope        its name's owner, its record's owner and the caller's token are ONE, this repository's token is its
//                own, and the kernel owner of the folder (and of its claim) is the caller (`isMine`);
//   abandonment  the record's liveness is `gone` — no process has that pid, in a process list that hides none.
// Everything else is kept and named: `young` (the age is a SELECTOR that keeps the sweep off a resource between
// creation and claim, never an authority), `live`, `foreign host`, `unknown`, `unreadable`, `foreign-uid` (another uid owns
// it, whatever its name says), `unmarked` (an owner-form resource with no claim is nobody's the helper knows — it is
// listed, never collected, however old), `other clone` (a folder holding a `.git` FILE that this repository's own
// `git worktree list` does not show is some other clone's worktree), `legacy` and `replaced`.
//
// The lists. What a sweep may not touch it still says: `foreign:` (another owner's resource of this repository's token),
// `legacy:` (a name from before the owner segment, with the exact command a person would run) and `unmarked:`. They go in
// `result.listed` and never change anything.
//
// Removal is by identity, never by a name read earlier. A PLAIN folder: its `(dev, ino)` and its claim are re-checked, it
// is renamed atomically to the sibling `.<name>.teststodelete-quarantine-<pid>-<hex>` (same parent, so never across a file
// system; a leading `.` so no prefix match reaches it), checked again there, and only then removed — what changed in between
// is renamed back and named `replaced`. A WORKTREE is never renamed (a rename breaks its gitdir pointers): the same
// identity and lock-reason re-check, then `git worktree remove --force --force`. A quarantine a killed sweep left is
// restored under its name when that is free, and reported `quarantine-conflict` when it is taken — never over an existing
// folder. A tree's top-level links (a `node_modules` junction) are unlinked BEFORE anything is removed, so a removal can never
// follow one into its target.
//
// Windows lists and changes nothing (F16, interim). `isMine` there judges a path inside the caller's profile and never reads the owner SID, so
// the scope key is not proven. `mutate` is decided ONCE from `platform` (`sweepLeftovers`): without it every resource a POSIX sweep would act on —
// a quarantine to restore or a reservation to remove, a worktree to unlock, remove and prune, a folder to rename and remove, an orphan claim to
// delete — is reported in `result.listed` as `unverified: <path> — the owner SID is not read on Windows (F16)`, and `removed` stays empty. The gate
// is `withheld` (a verdict that says remove, or `foreign-uid`, which there is only the profile-path proxy: it is `unverified` too, never `foreign:`) and the quarantine pass; no other code path changes the disk. The Fix reads the SID and lifts the gate.
//
// The family's one implementation (F21). `identityOf`, `isOwnEmptyPlaceholder`, `removeOwnEmptyPlaceholder`, `moveExclusively` and `moveToQuarantine` are
// exported with a last `{ io = fs, platform = process.platform }` argument: a consumer's own clean-up IMPORTS them through its pinned mount and never copies
// them (a copy drifts). `io` replaces every `fs` call and `platform` the Windows branch, so a consumer's failure tests need no second implementation; the
// options object is forwarded through every call between the helpers, and the sweep's own calls pass none.
//
// The consumer's token (F22). `sweepLeftovers({ token })` collects the names of THAT repository (`token` replaces `REPO_TOKEN` for owner-form and legacy names alike), so a consumer
// that wraps the reference sweeps its own folders instead of copying the sweep to change one constant. It is validated by `owned.mjs`'s `checkToken`, the check `ownedFor` uses; this
// repository's own calls pass nothing, and the Windows list-only gate (F16) and every other check are unchanged.
//
// Order. Quarantine restores, worktrees (only those this repository lists), folders, orphaned claims. Never throws: every
// failure is an `errors` entry, and the caller decides what to print — a sweep never changes a run's exit code.

import * as crypto from "node:crypto";
import fsDefault from "node:fs";
import * as fs from "node:fs";
import * as path from "node:path";

import { git } from "./git.mjs";
import {
  REPO_TOKEN, checkToken, classifyName, gitdirOf, isAskablePid, isMine, legacyOwnerState, ownerState, parseLegacyOwner, parseOwner, processProbe, readClaimText, readOwner,
  removeLink, removeQuietly, tempRoot, thisOwner, thisOwnerToken,
} from "./owned.mjs";

export const MIN_AGE_MS = 10 * 60_000; // rule §4: ten minutes

const OWNER_SUFFIX = ".owner";
const UNVERIFIED = "unverified"; // the reason a removal is withheld where the owner SID is not read (F16)
const QUARANTINE = /^\.(.+)\.teststodelete-quarantine-(\d+)-([0-9a-f]+)$/i;

/** One line saying what went wrong: an errno code, or the first line of the message. */
function messageOf(error) {
  return String(error?.code ?? error?.message ?? error).split(/\r?\n/)[0];
}

const same = (a, b) => path.resolve(a).toLowerCase() === path.resolve(b).toLowerCase();

/** The worktrees `git worktree list --porcelain` shows, the main one first: `{ path, locked?: string }`. */
export function listWorktrees(repo) {
  return git(repo, "worktree", "list", "--porcelain").split(/\r?\n\r?\n/).flatMap((block) => {
    const lines = block.split(/\r?\n/);
    const head = lines.find((line) => line.startsWith("worktree "));
    const lock = lines.find((line) => line === "locked" || line.startsWith("locked "));
    return head === undefined ? [] : [{ path: path.resolve(head.slice("worktree ".length)), locked: lock?.slice("locked".length).trim() }];
  });
}

/** What a name says about whose it is, for the repository of `token`: `own` (the caller's), `foreign` (another owner's), `legacy` (before the owner segment) or `other` (not this repository's business). */
function relationOf(name, owner, token) {
  const parsed = classifyName(name);
  if (parsed.form === "owner") {
    if (parsed.token !== token) return { relation: "other" };
    return parsed.owner === owner ? { relation: "own", nameOwner: parsed.owner } : { relation: "foreign", nameOwner: parsed.owner };
  }
  return parsed.form === "legacy" && parsed.token === token ? { relation: "legacy" } : { relation: "other" };
}

/** Rule §4's table for one own-scope candidate: `{ remove: true }` or `{ remove: false, reason }`. */
function decide({ owner, ageMs, minAgeMs, state, mine, nameOwner }) {
  if (ageMs < minAgeMs) return { remove: false, reason: "young" };
  if (!mine) return { remove: false, reason: "foreign-uid" };
  if (owner === null || owner === undefined) return { remove: false, reason: "unmarked" };
  if (owner.unreadable === true) return { remove: false, reason: owner.reason ?? "unreadable" };
  const seen = state(owner, nameOwner);
  if (seen === "gone") return { remove: true };
  if (seen === "live") return { remove: false, reason: "live" };
  return { remove: false, reason: owner.host.toLowerCase() === thisOwner().host.toLowerCase() ? "unknown" : "foreign host" };
}

/** Age in ms; a directory that is not there is old (prune handles its registration). */
function ageOf(target, now) {
  try {
    return now - fs.statSync(target).mtimeMs;
  } catch {
    return Number.POSITIVE_INFINITY;
  }
}

/** Is the quarantine as old as the window by BOTH stamps — its rename (ctime) and its last deletion (mtime)? What cannot be stat-ed is not old. */
function pastWindow(target, now, minAgeMs) {
  try {
    const stat = fs.lstatSync(target);
    return now - stat.ctimeMs >= minAgeMs && now - stat.mtimeMs >= minAgeMs;
  } catch {
    return false;
  }
}

/** Unlink every top-level symbolic link (a junction included) and never what it points at. */
function unlinkTopLevelLinks(dir) {
  for (const entry of fs.readdirSync(dir)) {
    const full = path.join(dir, entry);
    if (fs.lstatSync(full).isSymbolicLink()) removeLink(full);
  }
}

function hasGitFile(dir) {
  try {
    return fs.lstatSync(path.join(dir, ".git")).isFile();
  } catch {
    return false;
  }
}

/** The owner a porcelain lock line names, for a tree whose directory is already gone. */
function ownerFromLock(locked) {
  return locked === undefined ? null : parseOwner(locked);
}

// --- identity ---------------------------------------------------------------------------------------------------

/**
 * `{ dev, ino, directory }` of an entry itself (a link is not followed), or `undefined` when it is not there. `options` is the last argument of
 * the five exported helpers (`identityOf` to `moveToQuarantine`): `{ io = fs, platform = process.platform }`, the seams a consumer's failure tests use.
 */
export function identityOf(target, { io = fs } = {}) {
  try {
    const stat = io.lstatSync(target, { bigint: true });
    return { dev: stat.dev, ino: stat.ino, directory: stat.isDirectory() };
  } catch {
    return undefined;
  }
}

const sameIdentity = (a, b) => a !== undefined && b !== undefined && a.dev === b.dev && a.ino === b.ino && a.directory === b.directory;

/** The text of a folder's claim or a worktree's lock reason now, or `null` (none) — what "the claim is still the one I judged" compares. */
const UNREADABLE = "\0unreadable"; // what a claim that is no regular file, is another uid's, or cannot be read compares as

function claimTextOf(target, kind, mine = isMine) {
  const read = kind === "worktree"
    ? readClaimText(path.join(gitdirOf(target) || path.join(target, ".no-gitdir"), "locked"), mine, { checkOwner: process.platform !== "win32" })
    : readClaimText(`${target}${OWNER_SUFFIX}`, mine); // the ONE safe read: lstat, regular file, the caller's, at most 513 bytes — never a FIFO, never a stranger's claim
  if (typeof read === "string") return read;
  return read === null ? null : UNREADABLE;
}

/** What identifies a candidate at the moment BEFORE it is judged: its device and inode, then its claim text. */
function capture(target, kind, mine = isMine) {
  const identity = identityOf(target);
  return { identity, claim: claimTextOf(target, kind, mine), mine };
}

/** Is what is at `target` still what was judged? */
function unchanged(target, kind, captured) {
  return sameIdentity(identityOf(target), captured.identity) && claimTextOf(target, kind, captured.mine) === captured.claim;
}

function quarantineName(dir) {
  return path.join(path.dirname(dir), `.${path.basename(dir)}.teststodelete-quarantine-${process.pid}-${crypto.randomBytes(4).toString("hex")}`);
}

// What rename(2) answers when the name is occupied: a directory with content (ENOTEMPTY, EEXIST), or a file where our directory was (ENOTDIR).
// EISDIR is NOT here: it means the SOURCE became a file while the destination is a directory — the folder changed, the name was not taken.
const TAKEN_CODES = new Set(["ENOTEMPTY", "EEXIST", "ENOTDIR"]);
const QUARANTINE_DRAWS = 5; // the names a quarantine move draws before it gives up and keeps the folder

/**
 * Does a failed rename say the name is TAKEN? On POSIX only the occupied-name codes. On Windows libuv answers EPERM (ERROR_ACCESS_DENIED) or EACCES
 * for a rename onto an existing directory, so those two count — and only while something is at the target (`thereAtTarget`). Anything else (the
 * source gone, an I/O error) is not "taken": it is thrown.
 */
export function isTakenRename(error, thereAtTarget, platform = process.platform) {
  if (TAKEN_CODES.has(error?.code)) return true;
  return platform === "win32" && (error?.code === "EPERM" || error?.code === "EACCES") && thereAtTarget;
}

/** Is `placeholder` still the directory this move reserved: a directory, not a link, the reserved `(dev, ino)`, and empty? */
export function isOwnEmptyPlaceholder(placeholder, reserved, options = {}) {
  const { io = fs } = options;
  const now = identityOf(placeholder, options); // lstat: a link is its own entry, never a directory
  if (!sameIdentity(now, reserved) || !now.directory) return false;
  try {
    return io.readdirSync(placeholder).length === 0;
  } catch {
    return false;
  }
}

/** Remove the reserved placeholder only while it is still ours and empty (`rmdir`, never recursive): a name taken over in between is never touched. */
export function removeOwnEmptyPlaceholder(placeholder, reserved, options = {}) {
  const { io = fs } = options;
  try {
    if (isOwnEmptyPlaceholder(placeholder, reserved, options)) io.rmdirSync(placeholder);
  } catch { /* gone, or not empty: leave it */ }
}

/**
 * Rename `from` to `to` ONLY if nothing is at `to`: `true` when it moved, `false` when the name is taken (nothing at `to` was touched and
 * `from` stays), any other failure throws. POSIX: Node has no `renameat2(RENAME_NOREPLACE)`, and `rename(2)` replaces an EMPTY directory, so the name is
 * reserved with an exclusive `mkdir` and the rename lands on our own empty placeholder. The placeholder's identity is checked again immediately
 * before the rename (a directory, not a link, the reserved `(dev, ino)`, empty). The window that remains between that check and `rename(2)` is
 * ACCEPTED: only the same user can put something at the name inside it (a different user cannot touch our placeholder in a sticky temp root), and
 * the same user is not the threat this sweep guards against. A rename refused with ENOTEMPTY / EEXIST / ENOTDIR is the name taken after all
 * (EISDIR is the source that changed: it is thrown). When the rename fails the placeholder is removed — only while it is still our empty
 * directory with the reserved identity. `hooks.afterReserve(to, from)` and `hooks.beforeRename(to, from)` are the test seams between the
 * reservation and the pre-check, and between the pre-check and the rename. `options` (`{ io, platform }`) is forwarded to every helper it calls; `platform: "win32"` on a POSIX machine needs an `io` of its own and throws, before any rename, with the real `fs`.
 */
export function moveExclusively(from, to, hooks = {}, options = {}) {
  const { io = fs, platform = process.platform } = options;
  if (platform === "win32") {
    // [code gate 0] The Windows branch renames directly and relies on the OS refusing an occupied name. On POSIX rename(2) REPLACES an empty directory, so
    // `platform: "win32"` is a test seam for an `io` of the caller's own, never a way to run this branch on the real fs of a POSIX machine.
    if (process.platform !== "win32" && (io === fs || io === fsDefault)) {
      throw new Error(`moveExclusively: platform "win32" cannot be used with the real fs on ${process.platform}: rename(2) would replace an empty directory — pass an io of your own`);
    }
    try {
      io.renameSync(from, to); // a directory rename onto an existing one fails here, so the move is exclusive by itself — unmeasured on Windows, which F9 settles
    } catch (error) {
      if (isTakenRename(error, identityOf(to, options) !== undefined, platform)) return false;
      throw error;
    }
    return true;
  }
  try {
    io.mkdirSync(to, { mode: 0o700 }); // exclusive: an existing folder, file or link under the name refuses
  } catch (error) {
    if (error?.code === "EEXIST") return false;
    throw error;
  }
  const reserved = identityOf(to, options);
  try {
    hooks.afterReserve?.(to, from);
    if (!isOwnEmptyPlaceholder(to, reserved, options)) return false; // not ours any more: never renamed onto, never removed
    hooks.beforeRename?.(to, from);
    io.renameSync(from, to);
    return true;
  } catch (error) {
    removeOwnEmptyPlaceholder(to, reserved, options);
    if (TAKEN_CODES.has(error?.code)) return false;
    throw error;
  }
}

/** Put a quarantined folder back under `original` only if that name is FREE; `false` when it is taken (or cannot be had): the quarantine stays, listed. */
function restoreOnto(quarantined, original, hooks = {}) {
  try {
    return moveExclusively(quarantined, original, hooks);
  } catch {
    return false;
  }
}

/** Move `dir` to a quarantine name that was free: a taken name draws a new suffix, at most `QUARANTINE_DRAWS` times; then the folder is kept (one error). Returns the name. */
export function moveToQuarantine(dir, hooks, options = {}) {
  for (let draw = 0; draw < QUARANTINE_DRAWS; draw += 1) {
    const quarantine = quarantineName(dir);
    if (moveExclusively(dir, quarantine, hooks, options)) return quarantine;
  }
  throw new Error(`cannot move ${dir} into quarantine: no free name in ${QUARANTINE_DRAWS} draws — the folder is kept`);
}

/**
 * Remove a plain folder by identity: re-check `(dev, ino)` and its claim, rename it away atomically, check it again where it
 * is, remove it, then its claim. A change in between renames it back (onto its own name, only if still free) and says `replaced`.
 * `{ removed: true }` or `{ removed: false, reason }`.
 */
function removeFolderByIdentity(dir, captured, hooks) {
  hooks.afterVerdict?.(dir);
  if (!unchanged(dir, "folder", captured)) return { removed: false, reason: "replaced" };
  const quarantine = moveToQuarantine(dir, hooks);
  hooks.afterRename?.(dir, quarantine);
  if (!sameIdentity(identityOf(quarantine), captured.identity) || claimTextOf(dir, "folder", captured.mine) !== captured.claim) {
    if (!restoreOnto(quarantine, dir, hooks)) return { removed: false, reason: "quarantine-conflict", path: quarantine };
    return { removed: false, reason: "replaced" };
  }
  unlinkTopLevelLinks(quarantine);
  if (!removeQuietly(quarantine)) throw new Error("it could not be removed");
  fs.rmSync(`${dir}${OWNER_SUFFIX}`, { force: true });
  return { removed: true };
}

function removeWorktree(repo, worktree, captured, hooks) {
  hooks.afterVerdict?.(worktree);
  if (fs.existsSync(worktree) && !unchanged(worktree, "worktree", captured)) return { removed: false, reason: "replaced" };
  if (fs.existsSync(worktree)) unlinkTopLevelLinks(worktree);
  try {
    git(repo, "worktree", "unlock", worktree);
  } catch { /* not locked is not news */ }
  let failure;
  try {
    git(repo, "worktree", "remove", "--force", "--force", worktree); // never a rename: it would break the gitdir pointers
  } catch (error) {
    failure = error;
  }
  if (fs.existsSync(worktree)) removeQuietly(worktree); // git leaves a directory that held a junction
  if (fs.existsSync(worktree)) throw new Error(`could not remove it${failure === undefined ? "" : ` (${messageOf(failure)})`}`);
  return { removed: true };
}

// --- the lists --------------------------------------------------------------------------------------------------

/** The command a person would run to remove a legacy resource by hand, for this platform. */
function legacyCommand(kind, target) {
  if (kind === "worktree") return `git worktree remove --force --force ${shellQuote(target)}`;
  if (kind === "claim") return process.platform === "win32" ? `Remove-Item -Force ${shellQuote(target)}` : `rm -f -- ${shellQuote(target)}`; // an orphan claim: the target IS the claim file
  if (process.platform === "win32") return `Remove-Item -Recurse -Force ${shellQuote(target)}, ${shellQuote(`${target}${OWNER_SUFFIX}`)}`;
  return `rm -rf -- ${shellQuote(target)} ${shellQuote(`${target}${OWNER_SUFFIX}`)}`;
}

function shellQuote(text) {
  return process.platform === "win32" ? `'${text.replaceAll("'", "''")}'` : `'${text.replaceAll("'", "'\\''")}'`;
}

/** The sweep's reporting: a preserved entry, and (for what is not the caller's to remove) one listed line. */
function reporter(result) {
  const lines = {
    foreign: (kind, target, owner) => result.listed.push(`foreign: ${kind} ${path.basename(target)} — owner ${owner}`),
    legacy: (kind, target) => result.listed.push(`legacy: ${kind} ${path.basename(target)} — remove with: ${legacyCommand(kind, target)}`),
    unmarked: (kind, target) => result.listed.push(`unmarked: ${kind} ${path.basename(target)}`),
    unverified: (target) => result.listed.push(`unverified: ${target} — the owner SID is not read on Windows (F16)`),
  };
  return {
    ...lines,
    keep: (target, reason) => result.preserved.push({ path: target, reason }),
    explain(kind, target, reason, nameOwner) {
      this.keep(target, reason);
      if (reason === "unmarked") lines.unmarked(kind, target);
      if (reason === "foreign-uid") lines.foreign(kind, target, nameOwner);
    },
  };
}

// --- the passes -------------------------------------------------------------------------------------------------

/** The legacy verdict of a folder or worktree: the old-grammar record and its liveness, kernel owner first. */
function decideLegacy({ kind, target, locked, ageMs, minAgeMs, probe, mine, platform }) {
  if (ageMs < minAgeMs) return { remove: false, reason: "young" };
  if (!mine(target)) return { remove: false, reason: "legacy" };
  const text = kind === "worktree" ? (claimTextOf(target, "worktree", mine) ?? locked ?? null) : claimTextOf(target, "folder", mine);
  if (text === null || text === UNREADABLE) return { remove: false, reason: "legacy" };
  const old = parseLegacyOwner(text);
  if (old.unreadable === true) return { remove: false, reason: "legacy" };
  return legacyOwnerState(old, probe, { platform }) === "gone" ? { remove: true } : { remove: false, reason: "legacy" };
}

/**
 * THE gate of F16, for a sweep that may not change the disk (`context.mutate` is false). A verdict that says remove becomes `unverified`; so does
 * `foreign-uid`, which on Windows is only the profile-path proxy of `isMine` (a shared TEMP outside the profile): neither key is read there, so
 * nobody is called foreign by it. Every other verdict stands.
 */
function withheld(context, verdict) {
  if (context.mutate) return verdict;
  return verdict.remove || verdict.reason === "foreign-uid" ? { remove: false, reason: UNVERIFIED } : verdict;
}

function judge(context, entry) {
  return withheld(context, verdictOf(context, entry));
}

function verdictOf(context, entry) {
  const { now, minAgeMs, state, mine } = context;
  const { target, kind, relation, nameOwner } = entry;
  if (relation === "legacy") {
    return decideLegacy({ kind, target, locked: entry.locked, ageMs: ageOf(target, now), minAgeMs, probe: context.probe, mine, platform: context.platform });
  }
  const owner = fs.existsSync(target) ? readOwner(target, kind, { mine }) : ownerFromLock(entry.locked);
  return decide({ owner, ageMs: ageOf(target, now), minAgeMs, state, mine: mine(target), nameOwner });
}

function record(context, entry, verdict) {
  const { report } = context;
  if (verdict.remove) return;
  if (verdict.reason === UNVERIFIED) {
    report.keep(entry.target, UNVERIFIED);
    report.unverified(entry.target);
    return;
  }
  if (entry.relation === "legacy") {
    report.keep(entry.target, verdict.reason);
    if (verdict.reason === "legacy") report.legacy(entry.kind, entry.target);
    return;
  }
  report.explain(entry.kind, entry.target, verdict.reason, entry.nameOwner);
}

function sweepWorktrees(context, listing) {
  const { repo, result } = context;
  let acted = false;
  for (const listed of listing.slice(1)) { // the first block is the main worktree, never a candidate
    const related = relationOf(path.basename(listed.path), context.owner, context.token);
    if (related.relation === "other") continue;
    if (related.relation === "foreign") {
      context.report.foreign("worktree", listed.path, related.nameOwner);
      continue;
    }
    const entry = { ...related, kind: "worktree", target: listed.path, locked: listed.locked };
    const captured = capture(listed.path, "worktree", context.mine); // identity first, BEFORE the claim is read and the verdict made
    context.hooks.afterCapture?.(listed.path);
    const verdict = judge(context, entry);
    if (!verdict.remove) {
      record(context, entry, verdict);
      continue;
    }
    acted = true;
    try {
      const done = removeWorktree(repo, listed.path, captured, context.hooks);
      if (done.removed) result.removed.push(listed.path);
      else context.report.keep(listed.path, done.reason);
    } catch (error) {
      result.errors.push(`worktree ${listed.path}: ${messageOf(error)}`);
    }
  }
  if (acted) {
    try {
      git(repo, "worktree", "prune");
    } catch (error) {
      result.errors.push(`worktree prune: ${messageOf(error)}`);
    }
  }
}

function sweepFolders(context, listedPaths) {
  const { tmp, result } = context;
  for (const dirent of fs.readdirSync(tmp, { withFileTypes: true })) {
    const dir = path.join(tmp, dirent.name);
    const related = relationOf(dirent.name, context.owner, context.token);
    if (!dirent.isDirectory() || related.relation === "other" || listedPaths.some((listed) => same(listed, dir))) continue;
    if (related.relation === "foreign") {
      context.report.foreign("folder", dir, related.nameOwner);
      continue;
    }
    if (hasGitFile(dir)) { // a linked worktree this repository does not list
      context.report.keep(dir, "other clone");
      continue;
    }
    const entry = { ...related, kind: "folder", target: dir };
    const captured = capture(dir, "folder", context.mine); // identity first, BEFORE the claim is read and the verdict made
    context.hooks.afterCapture?.(dir);
    const verdict = judge(context, entry);
    if (!verdict.remove) {
      record(context, entry, verdict);
      continue;
    }
    removeFolder(context, dir, result, captured);
  }
}

function removeFolder(context, dir, result, captured) {
  try {
    const done = removeFolderByIdentity(dir, captured, context.hooks);
    if (done.removed) result.removed.push(dir);
    else context.report.keep(done.path ?? dir, done.reason);
  } catch (error) {
    result.errors.push(`folder ${dir}: ${messageOf(error)}`);
  }
}

/** The names that sit in a quarantine, from a listing of the temp root: the `<name>` of each `.<name>.teststodelete-quarantine-<pid>-<hex>`, and of every quarantine this report keeps as a conflict. */
function quarantinedNames(names, preserved) {
  const originals = new Set();
  const conflicts = preserved.filter((entry) => entry.reason === "quarantine-conflict").map((entry) => path.basename(entry.path));
  for (const name of [...names, ...conflicts]) {
    const found = QUARANTINE.exec(name);
    if (found !== null) originals.add(found[1]);
  }
  return originals;
}

/** `tmp`'s modification and change times in ns, or `undefined` when it cannot be read. A rename into or out of the root moves both. */
function stampOf(tmp) {
  try {
    const stat = fs.statSync(tmp, { bigint: true });
    return `${stat.mtimeNs}:${stat.ctimeNs}`;
  } catch {
    return undefined;
  }
}

/**
 * The quarantine names of the temp root, listed once and read again only when the root's mtime or ctime moved since that listing (the stamp is
 * taken BEFORE the listing, so a change after it always differs). An unreadable stamp or listing says "quarantined" for every name (fail
 * closed: the claim stays). Limit, accepted: a change inside the file system's timestamp tick that follows the stamp is not seen.
 */
function quarantineLook(tmp, preserved, entries, stamped) {
  let stamp = stamped; // taken by the caller BEFORE it listed the root
  let names = quarantinedNames(entries.map((entry) => entry.name), preserved);
  let failed = false;
  return {
    has(name) {
      const now = stampOf(tmp);
      if (failed || now === undefined || now !== stamp) {
        stamp = now;
        try {
          names = quarantinedNames(fs.readdirSync(tmp), preserved);
          failed = false;
        } catch {
          failed = true;
          return true;
        }
      }
      return names.has(name) || preserved.some((entry) => entry.reason === "quarantine-conflict" && QUARANTINE.exec(path.basename(entry.path))?.[1] === name);
    },
  };
}

/** Is `folderPath` there (the entry itself, a link not followed)? Anything but ENOENT counts as there. */
function isThere(folderPath) {
  try {
    fs.lstatSync(folderPath);
    return true;
  } catch (error) {
    return error?.code !== "ENOENT";
  }
}

/**
 * A claim whose folder is not at its name. That is an orphan only when no quarantine holds the folder: a LIVE sweep (another process) that has
 * moved it aside leaves no folder at the name for that moment, and the claim it still needs must stay — the snapshot of this pass says so, and a
 * fresh look immediately before the deletion says so again: the folder is still absent AND no quarantine of the name exists (the root is listed
 * again only when its stamps moved). The window that remains between that look and `rmSync` is ACCEPTED: only the same user can use it.
 */
function sweepOrphanClaims(context) {
  const { tmp, now, minAgeMs, state, result, mine } = context;
  const stamped = stampOf(tmp); // BEFORE the listing: whatever changes the root after this differs from the stamp
  const entries = fs.readdirSync(tmp, { withFileTypes: true });
  const look = quarantineLook(tmp, result.preserved, entries, stamped);
  for (const dirent of entries) {
    if (!dirent.isFile() || !dirent.name.endsWith(OWNER_SUFFIX)) continue;
    const claim = path.join(tmp, dirent.name);
    const folderPath = claim.slice(0, -OWNER_SUFFIX.length);
    const related = relationOf(path.basename(folderPath), context.owner, context.token);
    if (related.relation === "other" || fs.existsSync(folderPath) || ageOf(claim, now) < minAgeMs) continue;
    if (related.relation === "foreign") {
      context.report.foreign("claim", claim, related.nameOwner);
      continue;
    }
    if (look.has(path.basename(folderPath))) continue; // its folder sits in a quarantine: not an orphan, nothing is listed
    // A claim with no folder is what a helper that claims FIRST leaves when it dies between the claim and the create. It is a
    // claim like any other: its owner decides — gone removes it; live, foreign, unknown and unreadable keep it.
    const verdict = withheld(context, related.relation === "legacy"
      ? decideLegacy({ kind: "claim", target: folderPath, ageMs: Infinity, minAgeMs, probe: context.probe, mine: () => mine(claim), platform: context.platform })
      : decide({ owner: readOwner(folderPath, "folder", { mine }), ageMs: Infinity, minAgeMs, state, mine: mine(claim), nameOwner: related.nameOwner }));
    if (!verdict.remove) {
      record(context, { ...related, kind: "claim", target: claim }, verdict);
      continue;
    }
    try {
      context.hooks.beforeClaimRemoval?.(claim);
      if (isThere(folderPath) || look.has(path.basename(folderPath))) continue; // the folder came back, or a quarantine appeared, since the verdict: the claim stays
      fs.rmSync(claim, { force: true }); // the root's stamp moves: the next claim reads the directory again (orphans are rare, and a change of another process must not hide in our own)
      result.removed.push(claim);
    } catch (error) {
      result.errors.push(`claim ${claim}: ${messageOf(error)}`);
    }
  }
}

/**
 * Remove the reservation of a sweep killed between its `mkdir` and its rename: an EMPTY quarantine whose original name EXISTS (the folder it was
 * to receive is still there, so the quarantine can only be the placeholder). With the original absent an empty quarantine may be a moved empty
 * folder, and it is restored instead. It is looked at again right before the `rmdir`: the same `(dev, ino)` as when it was listed, a directory,
 * not a link, and empty. `true` when removed.
 */
function removeEmptyReservation(quarantined, original, listedAs, hooks) {
  if (identityOf(original) === undefined) return false;
  hooks.beforeReservationRemoval?.(quarantined);
  const now = identityOf(quarantined);
  if (!sameIdentity(now, listedAs) || !now.directory) return false;
  try {
    if (fs.readdirSync(quarantined).length !== 0) return false;
    fs.rmdirSync(quarantined); // refuses content too
    return true;
  } catch {
    return false;
  }
}

/** A quarantine a killed sweep left: put it back under its name when the name is free and its renamer is gone; report it when the name is taken. */
function restoreQuarantines(context) {
  const { tmp, result, mine } = context;
  for (const dirent of fs.readdirSync(tmp, { withFileTypes: true })) {
    const found = QUARANTINE.exec(dirent.name);
    if (found === null || !dirent.isDirectory() || relationOf(found[1], context.owner, context.token).relation === "other") continue;
    const quarantined = path.join(tmp, dirent.name);
    const listedAs = identityOf(quarantined);
    if (!mine(quarantined) || !isAskablePid(found[2], context.platform)) continue; // another uid's, or a pid that is no process: the probe is never asked
    if (context.probe(Number(found[2]))?.state !== "dead") continue; // its renamer may still be working
    if (!pastWindow(quarantined, context.now, context.minAgeMs)) continue; // a renamer in another pid namespace has a pid this process cannot see: it is "dead" here and may be mid-delete
    if (!context.mutate) { // a restore or a reservation removal would change the disk: listed, as a POSIX sweep would act (F16)
      context.report.keep(quarantined, UNVERIFIED);
      context.report.unverified(quarantined);
      continue;
    }
    const original = path.join(tmp, found[1]);
    if (removeEmptyReservation(quarantined, original, listedAs, context.hooks)) { // a placeholder a killed sweep reserved and never renamed onto: nothing to put back
      result.listed.push(`notice: removed the empty reservation ${dirent.name} a killed sweep left`);
      continue;
    }
    if (restoreOnto(quarantined, original, context.hooks)) result.listed.push(`notice: restored ${found[1]} from a quarantine a killed sweep left`);
    else context.report.keep(quarantined, "quarantine-conflict");
  }
}

/** Run one step; a failure of the step is one `errors` entry and the next step still runs. */
function step(result, label, run) {
  try {
    return run();
  } catch (error) {
    result.errors.push(`${label}: ${messageOf(error)}`);
    return undefined;
  }
}

/**
 * Collect what a killed run left behind. `repo` is the repository whose worktrees this sweep may remove; `tmp` the
 * temp root; `probe` the liveness query (a seam for tests), asked at most once per pid; `mine` the kernel-owner question
 * (a seam: a second uid cannot be had in a test); `hooks.afterCapture` / `hooks.afterVerdict` / `hooks.afterRename` / `hooks.afterReserve(placeholder, source)` / `hooks.beforeRename(placeholder, source)` (both run on the quarantine move AND on a restore, where the arguments are `(original, quarantined)`) / `hooks.beforeReservationRemoval(quarantine)` / `hooks.beforeClaimRemoval` (seams: a change between the
 * capture, the verdict and the removal). Never throws. `result.listed` holds the `foreign:` / `legacy:` / `unmarked:` lines.
 * `platform` (a seam) decides `mutate` once: on `win32` the sweep changes nothing and lists `unverified:` lines instead (F16).
 * `token` (F22) is the repository whose names this sweep collects: the default is this repository's `REPO_TOKEN`; a consumer that wraps the reference passes its own row of the
 * rule's `## Tokens` table, and it replaces `REPO_TOKEN` in the name relation for owner-form and legacy names alike. It is judged by the same `checkToken` as `ownedFor`: an invalid one
 * throws a TypeError BEFORE anything is read — the one throw of this function, since no sweep of the wrong names is better than a quiet one.
 */
export function sweepLeftovers({ repo, tmp = tempRoot(), now = Date.now(), minAgeMs = MIN_AGE_MS, probe = processProbe, mine = isMine, hooks = {}, platform = process.platform, token = REPO_TOKEN } = {}) {
  checkToken(token); // BEFORE anything is read: a wrong token is a programming error, and a sweep must never judge names by it
  const result = { removed: [], preserved: [], listed: [], errors: [] };
  const asked = new Map();
  const cached = (pid) => {
    if (!asked.has(pid)) asked.set(pid, probe(pid));
    return asked.get(pid);
  };
  const owner = thisOwnerToken();
  const state = (record, nameOwner) => ownerState(record, cached, { nameOwner, callerOwner: owner, kernelMine: true });
  const context = { repo, tmp, token, now, minAgeMs, result, owner, mine, hooks, platform, mutate: platform !== "win32", probe: cached, state, report: reporter(result) };
  step(result, "quarantines", () => restoreQuarantines(context));
  const listing = step(result, "worktree list", () => listWorktrees(repo));
  if (listing !== undefined) step(result, "worktrees", () => sweepWorktrees(context, listing));
  step(result, "folders", () => sweepFolders(context, (listing ?? []).map((entry) => entry.path)));
  step(result, "claims", () => sweepOrphanClaims(context));
  return result;
}
