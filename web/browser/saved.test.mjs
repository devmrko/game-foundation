import test from 'node:test';
import assert from 'node:assert/strict';
import { readSaved, readText, writeSaved } from './saved.mjs';

const memory = (kept = {}) => {
  const store = { getItem: k => kept[k] ?? null, setItem: (k, v) => void (kept[k] = v) };
  return () => store;
};
const refused = () => {
  throw new Error('storage is off');
};

test('a value comes back as it was saved', () => {
  const store = memory();
  assert.equal(writeSaved('a', { done: ['x'] }, store), true);
  assert.deepEqual(readSaved('a', {}, store), { done: ['x'] });
  writeSaved('b', '{"raw":1}', store);
  assert.equal(readText('b', store), '{"raw":1}');
});

test('missing, damaged and wrong kinds of saves give the fallback', () => {
  const store = memory({ cut: '{"a":', list: '[1]', none: 'null', word: '"x"' });
  for (const key of ['absent', 'cut', 'list', 'none', 'word']) assert.deepEqual(readSaved(key, {}, store), {});
  assert.deepEqual(readSaved('list', [], store), [1]);
});

test('a browser without storage does not stop the game', () => {
  assert.deepEqual(readSaved('a', {}, refused), {});
  assert.equal(readText('a', refused), '');
  assert.equal(writeSaved('a', 1, refused), false);
});
