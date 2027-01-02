/**
 * The owner's rule for the pictures of the help: made-up data only (issue #1275). What this finds in a page, a data file
 * or a drawing stops the picture. It cannot know a real name it was never told, so a person and two models look at every
 * picture as well.
 */
import { isIPv6 } from 'node:net';
import os from 'node:os';

/** The made-up world of `help-data.mjs`: nobody and nothing else may be named. */
const PEOPLE = ['alex', 'sam', 'kim'];
const DOMAINS = /(^|\.)example\.(com|org|net)$/i;
/** Hosts that a page of the product names itself, as an address anybody may open. */
const PUBLIC = new Set(['ollama.com', 'localhost']);

const RULES = [
  ['a home folder', /(?:\/home\/|\/Users\/|[A-Za-z]:\\+Users\\+|%2Fhome%2F)([\w.-]+)/gi, (found) => !PEOPLE.includes(found[1].toLowerCase())],
  ['a mail address', /[\w.+-]+@([\w-]+(?:\.[\w-]+)+)/g, (found) => !DOMAINS.test(found[1])],
  ['an address on the net', /\b(?:https?|ssh|wss?|git):\/\/(?:[^/@\s"'<>]*@)?([\w.-]+)/gi, (found) => !DOMAINS.test(found[1]) && !PUBLIC.has(found[1].toLowerCase())],
  ['a name or password in an address', /\b[a-z][\w+.-]*:\/\/[^/@\s"'<>]*:[^/@\s"'<>]+@/gi, () => true],
  ['an IPv6 address', /(?<![\w:.])[0-9a-f]*:[0-9a-f]*:[0-9a-f:.]*(?![\w:])/gi, (found) => found[0].length > 2 && isIPv6(found[0]) && found[0] !== '::1' && !/^2001:db8:/i.test(found[0])],
  ['a private name of a host', /\b[\w-]+\.(?:local|lan|internal|corp)\b/gi, () => true],
  ['an IP address', /\b(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})\b/g, (found) => !isForDocuments(found[0])],
  ['something shaped like a key', /\b(?:sk|pk|ghp|gho|github_pat|xox[bap]|AKIA|AIza)[-_A-Za-z0-9]{16,}/g, () => true],
  ['a long secret', /\b(?=[A-Za-z0-9+/_-]*\d)(?=[A-Za-z0-9+/_-]*[A-Z])(?=[A-Za-z0-9+/_-]*[a-z])[A-Za-z0-9+_-]{40,}\b/g, () => true],
];

const isForDocuments = (ip) => /^(192\.0\.2|198\.51\.100|203\.0\.113|127\.0\.0)\./.test(ip);

/** What names this PC: read from the system and from the environment of whoever starts the script. */
export function namesOfThisPc(env = process.env) {
  // In WSL the user of Windows is known from the folders of Windows in the PATH alone.
  const windows = [...(env.PATH ?? '').matchAll(/[\\/]Users[\\/]([^\\/:;]+)/gi)].map((found) => found[1]);
  const given = [...windows, os.hostname(), os.hostname().split('.')[0], os.userInfo().username, os.homedir(), env.COMPUTERNAME, env.USERDOMAIN, env.USERNAME, env.WSL_DISTRO_NAME, ...(env.COAI_HELP_FORBID ?? '').split(',')];

  return [...new Set(given.map((name) => (name ?? '').trim()).filter((name) => name.length > 2 && !PEOPLE.includes(name.toLowerCase())))];
}

/** Every real-looking thing in `text`, by its rule and place and never by its words: what was found may be a secret. An empty list lets the picture through. */
export function leaksIn(text, names) {
  const plain = text.replaceAll('&amp;', '&').replaceAll('&#39;', "'").replaceAll('&quot;', '"');
  const said = names.filter((name) => plain.toLowerCase().includes(name.toLowerCase())).map((name) => `a name of this PC (${name.length} letters)`);
  for (const [what, pattern, isReal] of RULES) {
    for (const found of plain.matchAll(pattern)) { if (isReal(found)) { said.push(`${what}, ${found[0].length} letters at ${found.index}`); } }
  }

  return [...new Set(said)];
}
