// Builds the static website: node tools/site.mjs <folder>
import { createHash } from 'node:crypto';
import { access, cp, mkdir, readdir, readFile, rm, stat, writeFile } from 'node:fs/promises';
import { dirname, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(fileURLToPath(new URL('..', import.meta.url)));
const editor = join(root, 'editor');
const target = process.argv[2] && resolve(process.argv[2]);
const exists = p => access(p).then(() => true, () => false);

function fail(message) {
  console.error(message);
  process.exit(1);
}

if (!target) fail('Usage: node tools/site.mjs <folder>');
if (root === target || root.startsWith(target.endsWith(sep) ? target : target + sep)) fail('That folder contains this project.');

// An empty folder, or an earlier build (it has .nojekyll and index.html) whose contents are replaced. Nothing else is touched.
if (await exists(target)) {
  if (!(await stat(target)).isDirectory()) fail(`${target} is not a folder.`);
  const names = await readdir(target);
  if (names.length) {
    const earlier = await exists(join(target, '.nojekyll')) && await exists(join(target, 'index.html'));
    if (!earlier) fail(`${target} is not empty and is not an earlier build. Choose an empty folder.`);
    for (const name of names) await rm(join(target, name), { recursive: true });
  }
}

await mkdir(target, { recursive: true });
await cp(join(editor, 'index.html'), join(target, 'index.html'));
for (const name of await readdir(editor)) if (/\.(js|css)$/.test(name)) await cp(join(editor, name), join(target, name));
await mkdir(join(target, 'models'));
for (const name of await readdir(join(editor, 'models'))) if (name.endsWith('.glb')) await cp(join(editor, 'models', name), join(target, 'models', name));
await cp(join(root, 'core/Runtime/Resources/sections.txt'), join(target, 'sections.txt'));
await cp(join(root, 'art/sounds'), join(target, 'sounds'), { recursive: true });
await mkdir(join(target, 'icons'));
await cp(join(root, 'art/icons/upgrades'), join(target, 'icons/upgrades'), { recursive: true });
await writeFile(join(target, '.nojekyll'), '');

// The build: a short hash of every file copied. Rooms only join the same build, and the page's own files get ?v=<build>.
// (The other modules are imported by name, so the browser may still hold an older copy of them; the build check catches that.)
async function walk(dir, base = dir) {
  const out = [];
  for (const entry of await readdir(dir, { withFileTypes: true })) {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) out.push(...await walk(path, base));
    else out.push(relative(base, path).split(sep).join('/'));
  }
  return out;
}
const hash = createHash('sha256');
for (const file of (await walk(target)).filter(f => f !== 'build.js' && f !== '.nojekyll').sort()) {
  hash.update(`${file}\0`).update(await readFile(join(target, file))).update('\0');
}
const build = hash.digest('hex').slice(0, 12);
await writeFile(join(target, 'build.js'), `export const BUILD = '${build}';\n`);
await writeFile(join(target, 'index.html'), (await readFile(join(target, 'index.html'), 'utf8')).replace(/(src|href)="(app\.js|match\.css)"/g, `$1="$2?v=${build}"`));

// Every local file the pages name must be there. Packages and web addresses are left alone.
const missing = [];
async function checkRef(from, ref, relativeOnly) {
  const clean = ref.split(/[?#]/)[0];
  if (!clean || /^([a-z][a-z0-9+.-]*:|\/\/)/i.test(ref)) return;
  if (relativeOnly && !/^(\.|\/)/.test(clean)) return;
  const path = clean.startsWith('/') ? join(target, clean) : join(dirname(from), clean);
  if (!(await exists(path))) missing.push(`${relative(target, from)} -> ${ref}`);
}
const page = join(target, 'index.html');
for (const [, ref] of (await readFile(page, 'utf8')).matchAll(/\b(?:src|href)\s*=\s*["']([^"']+)["']/g)) await checkRef(page, ref, false);
for (const name of await readdir(target)) {
  if (!name.endsWith('.js')) continue;
  const file = join(target, name);
  for (const [, ref] of (await readFile(file, 'utf8')).matchAll(/\b(?:from|import)\s*\(?\s*['"]([^'"]+)['"]/g)) await checkRef(file, ref, true);
}

async function tally(dir) {
  let count = 0, bytes = 0;
  for (const entry of await readdir(dir, { withFileTypes: true })) {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) {
      const sub = await tally(path);
      count += sub.count;
      bytes += sub.bytes;
    } else {
      count++;
      bytes += (await stat(path)).size;
    }
  }
  return { count, bytes };
}
const { count, bytes } = await tally(target);
console.log(`Built ${target}: ${count} files, ${(bytes / 1048576).toFixed(2)} MB, build ${build}`);
if (missing.length) fail(`Missing local files:\n  ${missing.join('\n  ')}`);
