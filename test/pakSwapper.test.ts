import test from 'node:test';
import assert from 'node:assert/strict';
import { parseUtocHeader } from '../server/pakSwapper.ts';

test('parseUtocHeader decodes FIoStoreTocHeader fields accurately', () => {
  const buf = Buffer.alloc(144);
  Buffer.from('-==--==--==--==-', 'ascii').copy(buf, 0);
  buf.writeUInt8(7, 0x10); // Version = 7
  buf.writeUInt32LE(144, 0x14); // TocHeaderSize
  buf.writeUInt32LE(512, 0x18); // EntryCount
  buf.writeUInt32LE(1024, 0x1c); // CompressedBlockEntryCount
  buf.writeUInt32LE(2, 0x24); // CompressionMethodNameCount
  buf.writeUInt32LE(8192, 0x30); // DirectoryIndexSize
  buf.writeUInt32LE(0x2501b9a5, 0x40);
  buf.writeUInt8(0x0a, 0x50); // Encrypted (0x02) + Indexed (0x08)

  const info = parseUtocHeader(buf, 'pakchunk1014-WindowsClient.utoc', 65536);
  assert.equal(info.version, 7);
  assert.equal(info.headerSize, 144);
  assert.equal(info.entryCount, 512);
  assert.equal(info.compressedBlockEntryCount, 1024);
  assert.equal(info.compressionMethodNameCount, 2);
  assert.equal(info.directoryIndexSize, 8192);
  assert.equal(info.encrypted, true);
  assert.equal(info.signed, false);
  assert.equal(info.indexed, true);
  assert.equal(info.hasDynamicKey, true);
});

test('parseUtocHeader rejects non-utoc magic bytes', () => {
  const buf = Buffer.alloc(144);
  assert.throws(() => parseUtocHeader(buf, 'bad.utoc', 144), /сигнатура/);
});
