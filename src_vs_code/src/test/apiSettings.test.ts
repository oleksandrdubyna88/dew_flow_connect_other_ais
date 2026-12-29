import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import {
  API_SETTINGS_SINCE,
} from '../apiSettings';
import { serverSettingsJson } from '../serverSettingsFile';
import { DEFAULTS } from '../settingsShape';
import { DEFAULT_VENDORS, Vendor, vendorsFrom } from '../vendors';

const QWEN_ROW: Vendor = {
  id: 'qwen', runtime: 'api', model: 'qwen3.8-max', enabled: true, plan: true, code: true,
  baseUrl: 'https://dashscope.example/v1', executablePath: '', pricePerMillionIn: 0, pricePerMillionOut: 0, dialect: 'dashscope',
};

function rowsOf(json: string): readonly Record<string, unknown>[] {
  return JSON.parse(json) as Record<string, unknown>[];
}

test('the settings file the server reads carries them the same way', () => {
  const stored = vendorsFrom([...DEFAULT_VENDORS, { ...QWEN_ROW, effort: 'low' }]);
  const file = JSON.parse(serverSettingsJson(DEFAULTS, stored, 'test', API_SETTINGS_SINCE)) as { COAI_VENDORS?: string };

  assert.equal(rowsOf(file.COAI_VENDORS ?? '[]').find((row) => row['id'] === 'qwen')?.['effort'], 'low');
});
