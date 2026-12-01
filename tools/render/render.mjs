// Contact sheet of generated plants: node render.mjs <dir> [--out sheet.png] [--cols 6] [--tile 320] [--match oak] [--lod 0]
//   [--scale true]   true-scale lineup instead of fit-to-tile       [--view 35]   camera yaw in degrees
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';
const require = createRequire(import.meta.url);
const { chromium } = require('playwright');
const here = path.dirname(fileURLToPath(import.meta.url));

const args = process.argv.slice(2);
const dir = path.resolve(args.find(a => !a.startsWith('--')) ?? '../../out/gallery');
const opt = (k, d) => { const i = args.indexOf('--' + k); return i >= 0 && args[i + 1] && !args[i + 1].startsWith('--') ? args[i + 1] : d; };
const out = path.resolve(opt('out', path.join(dir, 'contact_sheet.png')));
const cols = +opt('cols', 6), tile = +opt('tile', 320), lod = +opt('lod', 0), match = opt('match', ''), view = +opt('view', 35);
const trueScale = opt('scale', '') === 'true';
const suffix = lod === 0 ? '.glb' : `.lod${lod}.glb`;
let files = fs.readdirSync(dir).filter(f => f.endsWith(suffix) && !f.endsWith('.collision.glb') && (lod !== 0 ? true : !/\.lod\d\.glb$/.test(f))).filter(f => f.includes(match)).sort();
if (!files.length) { console.error('no glb files in', dir); process.exit(1); }

const mime = { '.js': 'text/javascript', '.glb': 'model/gltf-binary', '.html': 'text/html' };
const server = http.createServer((req, res) => {
  const u = decodeURIComponent(req.url.split('?')[0]);
  let p;
  if (u.startsWith('/three/')) p = path.join(here, 'node_modules/three', u.slice(7));
  else if (u.startsWith('/glb/')) p = path.join(dir, u.slice(5));
  else p = null;
  if (u === '/') { res.setHeader('content-type', 'text/html'); return res.end(page); }
  if (!p || !fs.existsSync(p)) { res.statusCode = 404; return res.end(); }
  res.setHeader('content-type', mime[path.extname(p)] ?? 'application/octet-stream');
  fs.createReadStream(p).pipe(res);
});
const page = `<!doctype html><meta charset=utf-8><style>html,body{margin:0;background:#cfe3f0}canvas{display:block}.l{position:absolute;font:12px sans-serif;color:#223;text-shadow:0 0 3px #fff,0 0 3px #fff;padding:3px}</style>
<script type="importmap">{"imports":{"three":"/three/build/three.module.js","three/addons/":"/three/examples/jsm/"}}</script><body><script type=module>
import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
const files = ${JSON.stringify(files)}, cols = ${cols}, tile = ${tile}, trueScale = ${trueScale}, yaw = ${view} * Math.PI / 180;
const rows = Math.ceil(files.length / cols);
const W = cols * tile, H = rows * tile;
const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
renderer.setPixelRatio(1); renderer.setSize(W, H); renderer.setScissorTest(true);
renderer.outputColorSpace = THREE.SRGBColorSpace;
document.body.appendChild(renderer.domElement);
const loader = new GLTFLoader();
const loads = await Promise.all(files.map(f => loader.loadAsync('/glb/' + f)));
let maxH = 0; const boxes = loads.map(g => { const b = new THREE.Box3().setFromObject(g.scene); maxH = Math.max(maxH, b.max.y - b.min.y); return b; });
renderer.setClearColor(0xcfe3f0);
const info = [];
loads.forEach((g, i) => {
  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0xcfe3f0);
  scene.add(new THREE.HemisphereLight(0xdfeeff, 0x6b5a45, 1.15));
  const sun = new THREE.DirectionalLight(0xfff1dc, 2.4); sun.position.set(-3, 6, 4); scene.add(sun);
  const ground = new THREE.Mesh(new THREE.CircleGeometry(60, 48), new THREE.MeshStandardMaterial({ color: files[i].match(/kelp|seagrass/) ? 0xc9b98a : files[i].match(/lily|lotus|cattail|reeds/) ? 0x4f7f9a : 0x7a8f5a, roughness: 1 }));
  ground.rotation.x = -Math.PI / 2; ground.position.y = files[i].match(/kelp|seagrass/) ? -0.0 : -0.005; scene.add(ground);
  g.scene.traverse(o => { if (o.name.startsWith('marker') || o.name === 'markers') o.visible = false; });
  scene.add(g.scene);
  const b = boxes[i]; const size = b.getSize(new THREE.Vector3()); const c = b.getCenter(new THREE.Vector3());
  const ext = trueScale ? Math.max(maxH, 1) : Math.max(size.y, Math.max(size.x, size.z) * 0.85, 0.05);
  const cam = new THREE.PerspectiveCamera(30, 1, 0.01, 500);
  const dist = ext * 2.3 + 0.5;
  const tgt = new THREE.Vector3(0, trueScale ? ext * 0.45 : c.y, 0);
  cam.position.set(Math.sin(yaw) * dist, tgt.y + ext * 0.22, Math.cos(yaw) * dist); cam.lookAt(tgt);
  const x = (i % cols) * tile, y = (rows - 1 - Math.floor(i / cols)) * tile;
  renderer.setViewport(x, y, tile, tile); renderer.setScissor(x, y, tile, tile); renderer.render(scene, cam);
  const l = document.createElement('div'); l.className = 'l'; l.style.left = x + 'px'; l.style.top = (Math.floor(i / cols) * tile) + 'px';
  l.textContent = files[i].replace(/\\.(lod\\d\\.)?glb$/, '') + '  ' + size.y.toFixed(2) + 'm'; document.body.appendChild(l);
});
window.__done = true;
</script>`;
await new Promise(r => server.listen(0, r));
const port = server.address().port;
const browser = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--no-sandbox'] });
const pg = await browser.newPage({ viewport: { width: cols * tile, height: Math.ceil(files.length / cols) * tile } });
pg.on('console', m => { if (m.type() === 'error') console.error('page:', m.text()); });
pg.on('pageerror', e => console.error('pageerror:', e.message));
await pg.goto(`http://localhost:${port}/`);
await pg.waitForFunction('window.__done === true', null, { timeout: 120000 });
fs.mkdirSync(path.dirname(out), { recursive: true });
await pg.screenshot({ path: out });
await browser.close(); server.close();
console.log('wrote', out, `(${files.length} plants)`);
