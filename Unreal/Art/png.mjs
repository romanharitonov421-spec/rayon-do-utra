import { deflateSync, crc32 } from 'node:zlib';
import { writeFileSync } from 'node:fs';

function uint(n) {
  const b = Buffer.alloc(4);
  b.writeUInt32BE(n);
  return b;
}

function chunk(name, data) {
  const body = Buffer.concat([Buffer.from(name), data]);
  return Buffer.concat([uint(data.length), body, uint(crc32(body))]);
}

// Lossless, unpremultiplied RGBA. No colour profile on normal/roughness maps.
export function png(path, width, height, rgba) {
  if (rgba.length !== 4 * width * height) throw Error(path);
  const bytes = 4 * width;
  const rows = Buffer.alloc((1 + bytes) * height);
  for (let y = 0; y < height; y++) {
    rows.set(rgba.subarray(bytes * y, bytes * (y + 1)), 1 + (bytes + 1) * y);
  }
  writeFileSync(path, Buffer.concat([
    Buffer.from([137,80,78,71,13,10,26,10]),
    chunk('IHDR', Buffer.concat([uint(width), uint(height), Buffer.from([8,6,0,0,0])])),
    chunk('IDAT', deflateSync(rows)),
    chunk('IEND', Buffer.alloc(0))
  ]));
}
