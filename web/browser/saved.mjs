/** Small saves in this browser. A private window or a full disk must not stop a game, so nothing here throws.
   const progress = readSaved('my-game-v1');            // an object; {} when there is none or it is damaged
   if (!writeSaved('my-game-v1', { done })) tell('저장하지 못했습니다.');
 `store` is replaced in tests. */
const browser = () => globalThis.localStorage;

/** The saved text, or '' when there is none. */
export function readText(key, store = browser) {
  try {
    return store().getItem(key) || '';
  } catch {
    return '';
  }
}

/** The saved value. It is `fallback` when nothing is saved, when it is damaged, or when it is another kind of value. */
export function readSaved(key, fallback = {}, store = browser) {
  try {
    const value = JSON.parse(readText(key, store) || 'null');
    const same = value !== null && typeof value === typeof fallback && Array.isArray(value) === Array.isArray(fallback);
    return same ? value : fallback;
  } catch {
    return fallback;
  }
}

/** Saves text as it is and anything else as JSON. False when the browser did not keep it. */
export function writeSaved(key, value, store = browser) {
  try {
    store().setItem(key, typeof value === 'string' ? value : JSON.stringify(value));
    return true;
  } catch {
    return false;
  }
}
