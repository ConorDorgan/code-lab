// Runs the editor on your own computer: node editor/serve.mjs, then open http://localhost:4321
import { createServer } from 'node:http';
import { readFile } from 'node:fs/promises';
import { extname, join, normalize, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = fileURLToPath(new URL('.', import.meta.url));
const port = Number(process.env.PORT) || 4321;
const types = { '.html': 'text/html', '.js': 'text/javascript', '.txt': 'text/plain', '.glb': 'model/gltf-binary', '.wav': 'audio/wav', '.css': 'text/css', '.png': 'image/png' };
createServer(async (req, res) => {
  const path = decodeURIComponent(new URL(req.url, 'http://x').pathname);
  const file = path === '/sections.txt' ? join(here, '../core/Runtime/Resources/sections.txt')
    : /^\/(sounds|icons)\//.test(path) ? join(here, '../art', normalize(path))
    : join(here, normalize(path === '/' ? '/index.html' : path));
  try {
    if (![here, normalize(join(here, '../art/sounds') + sep), normalize(join(here, '../art/icons') + sep), normalize(join(here, '../core/Runtime/Resources') + sep)].some(d => file.startsWith(d))) throw 0;
    const body = await readFile(file);
    res.writeHead(200, { 'content-type': types[extname(file)] || 'application/octet-stream' }).end(body);
  } catch { res.writeHead(404).end('Not found'); }
}).listen(port, '127.0.0.1', () => console.log(`http://localhost:${port}`));
