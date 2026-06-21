// Runs the Khronos glTF-Validator over a single .gltf/.glb file and prints a compact JSON
// summary to stdout: { numErrors, numWarnings, numInfos, numHints, messages }.
//
// This is a dev/CI tool only (Node + the pure-JS Khronos validator). It is NOT a runtime or
// library dependency of OriginalCircuit.Mech.GLTF and does not violate the zero-native invariant.
//
// Usage:  node validate.mjs <path-to-gltf-or-glb>
// Exit:   0 always (the caller inspects numErrors); 2 only on usage/IO failure.

import { readFile } from 'node:fs/promises';
import { dirname, resolve } from 'node:path';
import validator from 'gltf-validator';

const file = process.argv[2];
if (!file) {
  process.stderr.write('usage: node validate.mjs <path-to-gltf-or-glb>\n');
  process.exit(2);
}

try {
  const bytes = await readFile(file);
  const baseDir = dirname(resolve(file));

  const report = await validator.validateBytes(new Uint8Array(bytes), {
    uri: file,
    // Resolve external resources (e.g. a .gltf's sibling .bin) relative to the file.
    externalResourceFunction: (uri) =>
      readFile(resolve(baseDir, decodeURIComponent(uri))).then((b) => new Uint8Array(b)),
  });

  const issues = report.issues;
  process.stdout.write(
    JSON.stringify({
      numErrors: issues.numErrors,
      numWarnings: issues.numWarnings,
      numInfos: issues.numInfos,
      numHints: issues.numHints,
      messages: issues.messages,
    }),
  );
} catch (err) {
  process.stderr.write(`validator failure: ${err && err.message ? err.message : String(err)}\n`);
  process.exit(2);
}
