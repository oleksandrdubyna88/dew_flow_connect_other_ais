/**
 * Loaded before any module of the product when the help's pictures are drawn (`help-pictures.mjs`, issue #1275): this
 * PC's own name, user, home folder and clock are replaced by made-up ones. An empty environment is not enough, because
 * `os.hostname()` and `os.userInfo()` ask the system.
 */
import os from 'node:os';
import { syncBuiltinESMExports } from 'node:module';
import { NOW, PERSON } from './help-data.mjs';

os.hostname = () => PERSON.host;
os.homedir = () => PERSON.home;
os.userInfo = () => ({ username: PERSON.user, homedir: PERSON.home, uid: 1000, gid: 1000, shell: '/bin/bash' });
syncBuiltinESMExports();

const Real = Date;
globalThis.Date = class extends Real {
  constructor(...given) { super(...(given.length === 0 ? [NOW] : given)); }
  static now() { return NOW; }
};
