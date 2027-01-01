// Compresses the files of a web application as far as possible, next to the files themselves:
//   node scripts/compress-web.mjs publish/site/wwwroot
// That takes too long for a server to do while somebody waits.
import { readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { brotliCompressSync, constants } from 'node:zlib';

const folder = process.argv[2];
if (!folder) {
  throw new Error('Say which folder to compress.');
}

let before = 0;
let after = 0;
for (const entry of readdirSync(folder, { recursive: true, withFileTypes: true })) {
  // Photos and fonts are compressed already.
  if (!entry.isFile() || !/\.(js|css|svg)$/.test(entry.name)) {
    continue;
  }

  const file = join(entry.parentPath, entry.name);
  const content = readFileSync(file);
  const compressed = brotliCompressSync(content, {
    params: {
      [constants.BROTLI_PARAM_MODE]: constants.BROTLI_MODE_TEXT,
      [constants.BROTLI_PARAM_QUALITY]: constants.BROTLI_MAX_QUALITY,
      [constants.BROTLI_PARAM_SIZE_HINT]: content.length,
    },
  });
  if (compressed.length < content.length) {
    writeFileSync(`${file}.br`, compressed);
    before += content.length;
    after += compressed.length;
  }
}
console.log(`Compressed ${Math.round(before / 1024)} kB to ${Math.round(after / 1024)} kB.`);
