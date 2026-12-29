import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  openAiBaseOf,
} from '../localEngines';

test('the probe url and the OpenAI base are different urls', () => {
  // The trap this function exists for, recorded in dew_flow_rag_qln: Ollama serves its own API at
  // the root and its OpenAI-compatible surface under /v1. An entry holding the probe url fails at
  // its first completion with a 404 that reads like a model problem.
  assert.equal(openAiBaseOf('http://127.0.0.1:11434'), 'http://127.0.0.1:11434/v1');
  assert.equal(openAiBaseOf('http://127.0.0.1:11434/'), 'http://127.0.0.1:11434/v1');
  assert.equal(openAiBaseOf('http://box:8000/v1'), 'http://box:8000/v1', 'already a base, left alone');
});
