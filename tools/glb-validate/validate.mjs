// Khronos glTF validator over every .glb in a folder: node validate.mjs <dir>
import fs from 'node:fs'; import path from 'node:path'; import validator from 'gltf-validator';
const dir = path.resolve(process.argv[2] ?? '../../out/gallery');
let bad = 0, n = 0;
for (const f of fs.readdirSync(dir).filter(f => f.endsWith('.glb'))) {
  const r = await validator.validateBytes(new Uint8Array(fs.readFileSync(path.join(dir, f))), { uri: f, externalResourceFunction: async uri => new Uint8Array(fs.readFileSync(path.join(dir, decodeURIComponent(uri)))) });
  n++;
  if (r.issues.numErrors || r.issues.numWarnings) { bad++; r.issues.messages = r.issues.messages.filter(m => m.severity < 2); console.log(f, `errors ${r.issues.numErrors} warnings ${r.issues.numWarnings}`, r.issues.messages.slice(0, 3).map(m => m.message)); }
}
console.log(`${n} files, ${bad} with issues`); process.exit(bad ? 1 : 0);
