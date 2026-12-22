// The room transport the two-page tests use. It runs in each page before the editor: rooms go over BroadcastChannel, so
// two pages in one browser can host and join, and nothing reaches the internet.
function channelTransport() {
  const bc = new BroadcastChannel('footrace-rooms');
  const hosted = new Map(), ends = new Map(), waiting = new Map();
  const id = () => Math.random().toString(36).slice(2) + Date.now().toString(36);
  const endpoint = (link, side, other) => {
    const e = { onMsg: null, onEnd: null, queue: [], done: false };
    e.deliver = m => { if (e.done) return; e.onMsg ? e.onMsg(m) : e.queue.push(m); };
    e.ended = () => { if (e.done) return; e.done = true; ends.delete(link + side); e.onEnd?.(); };
    e.link = {
      send: o => { if (!e.done) bc.postMessage({ k: 'data', link, to: other, data: JSON.parse(JSON.stringify(o)) }); },
      close: () => { if (e.done) return; e.ended(); bc.postMessage({ k: 'end', link, to: other }); },
      onMessage: fn => { e.onMsg = fn; for (const m of e.queue.splice(0)) fn(m); },
      onClose: fn => { e.onEnd = fn; },
    };
    ends.set(link + side, e);
    return e;
  };
  bc.onmessage = ({ data }) => {
    if (data.k === 'data' || data.k === 'end') {
      const e = ends.get(data.link + data.to);
      if (!e) return;
      if (data.k === 'data') e.deliver(data.data); else e.ended();
    } else if (data.k === 'join' && hosted.has(data.code)) {
      const hostEnd = endpoint(data.link, 'host', 'joiner');
      bc.postMessage({ k: 'accept', link: data.link });
      for (const fn of hosted.get(data.code)) fn(hostEnd.link);
    } else if (data.k === 'probe' && hosted.has(data.code)) {
      bc.postMessage({ k: 'taken', code: data.code });
    } else if (data.k === 'accept' && waiting.has(data.link)) {
      waiting.get(data.link)();
    } else if (data.k === 'taken' && waiting.has('probe' + data.code)) {
      waiting.get('probe' + data.code)(true);
    }
  };
  window.footraceTransport = {
    host: code => new Promise((ok, bad) => {
      const key = 'probe' + code;
      waiting.set(key, taken => { waiting.delete(key); if (taken) bad(Object.assign(new Error('That room code is in use.'), { code: 'taken' })); });
      bc.postMessage({ k: 'probe', code });
      setTimeout(() => { if (waiting.has(key)) { waiting.delete(key); const subs = []; hosted.set(code, subs); ok({ onPeer: fn => subs.push(fn), close: () => hosted.delete(code) }); } }, 150);
    }),
    join: code => new Promise((ok, bad) => {
      const link = id();
      const timer = setTimeout(() => { waiting.delete(link); bad(Object.assign(new Error('There is no room with that code.'), { code: 'missing' })); }, 400);
      waiting.set(link, () => { clearTimeout(timer); waiting.delete(link); ok(endpoint(link, 'joiner', 'host').link); });
      bc.postMessage({ k: 'join', code, link });
    }),
  };
}

module.exports = { channelTransport };
