// Frame times of a Unity WebGL page, measured inside the page. cdp-play.mjs uses it for the "perf" step.
// Reads the camera height from the view-projection uniform of an orthographic Unity camera; the UI camera is skipped by its scale.
export const probe = `(() => {
  const P = window.__perf = { on: false, frames: [], cam: null, draws: 0 };
  for (const C of [window.WebGL2RenderingContext, window.WebGLRenderingContext]) { if (!C) continue; const p = C.prototype;
    const u = p.uniform4fv; p.uniform4fv = function (l, d, o, n) { if (P.on) { o = o || 0; n = n || d.length - o; const s = Math.abs(d[o + 5]); const c = this.canvas; if (n >= 16 && s > 0.08 && s < 0.3 && d[o + 15] === 1 && Math.abs(Math.abs(d[o]) * c.width / (s * c.height) - 1) < 0.01) P.cam = [d[o + 12] / d[o], -d[o + 13] / d[o + 5]]; } return u.apply(this, arguments); };
    for (const k of ['drawElements', 'drawArrays', 'drawElementsInstanced']) { const f = p[k]; if (f) p[k] = function () { P.draws++; return f.apply(this, arguments); }; } }
  const tick = t => { if (P.on) { P.frames.push([t, P.cam, P.draws]); P.draws = 0; } requestAnimationFrame(tick); }; requestAnimationFrame(tick);
})()`;
export const summary = frames => {
  const gaps = frames
      .slice(1)
      .map((f, i) => f[0] - frames[i][0])
      .sort((a, b) => a - b),
    at = q => +gaps[Math.min(gaps.length - 1, Math.floor(gaps.length * q))].toFixed(1);
  const ys = frames.filter(f => f[1]).map(f => f[1][1]),
    steps = ys.slice(1).map((y, i) => Math.abs(y - ys[i])),
    mean = steps.reduce((a, b) => a + b, 0) / (steps.length || 1);
  return {
    frames: frames.length,
    fps: +((1000 * gaps.length) / gaps.reduce((a, b) => a + b, 0)).toFixed(1),
    p50: at(0.5),
    p95: at(0.95),
    p99: at(0.99),
    max: at(1),
    over34ms: gaps.filter(g => g > 34).length,
    drawCalls: Math.round(frames.reduce((a, f) => a + f[2], 0) / frames.length),
    cameraStillPercent: Math.round((100 * steps.filter(s => s < mean * 0.1).length) / (steps.length || 1)),
    biggestStepVsMean: +(Math.max(0, ...steps) / (mean || 1)).toFixed(1),
  };
};

export const START = '__perf.frames=[];__perf.cam=null;__perf.draws=0;__perf.on=true';
/** Stops measuring and answers { canvas: [width, height], heapMB, frames }. */
export const FINISH = `(() => {
  __perf.on = false;
  const canvas = document.querySelector('canvas');
  const heapMB = Math.round((performance.memory || {}).usedJSHeapSize / 1048576);
  return { canvas: [canvas.width, canvas.height], heapMB, frames: __perf.frames };
})()`;
