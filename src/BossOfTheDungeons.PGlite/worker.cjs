'use strict';

// Private duplex pipe, one request at a time. Only the .NET adapter supplies
// SQL. User data is bound separately; JS never parses game documents.
const fs = require('node:fs');
const { once } = require('node:events');
const { createServer } = require('node:net');
const { join } = require('node:path');
const { PGlite } = require('./index.cjs');

// Only a name reservation. No queries or data go through this handle.
// The parent can die before PostgreSQL finishes closing. Bind the directory's
// identity until shutdown, even if it is renamed or reached through a symlink.
// Windows named pipes and Linux abstract sockets vanish on process death.
async function claim(directory) {
  const { dev, ino } = fs.statSync(directory, { bigint: true });
  const prefix = process.platform === 'win32' ? '\\\\.\\pipe\\' : '\0';
  const lock = createServer(socket => socket.destroy());
  lock.listen({ path: prefix + 'botd-pglite-' + dev + '-' + ino, exclusive: true });
  await once(lock, 'listening');
  return lock;
}

function asset(name) {
  return fs.readFileSync(join(__dirname, name));
}

// A pipe read can split either the header or a multibyte character. Bound the
// allocation before reading the frame. Only EOF between frames is a clean close.
const maxFrame = 16 * 1024 * 1024;
async function* requests() {
  const decoder = new TextDecoder('utf-8', { fatal: true });
  const header = Buffer.alloc(4);
  let frame = header;
  let received = 0;
  let sequence = 0;
  for await (const chunk of process.stdin) {
    let offset = 0;
    while (offset < chunk.length) {
      const length = Math.min(chunk.length - offset, frame.length - received);
      chunk.copy(frame, received, offset, offset + length);
      offset += length;
      received += length;
      if (received !== frame.length) continue;
      received = 0;
      if (frame === header) {
        const size = header.readUInt32LE();
        if (size < 1 || size > maxFrame) throw new RangeError();
        frame = Buffer.allocUnsafe(size);
        continue;
      }
      const request = JSON.parse(decoder.decode(frame));
      frame = header;
      if (request.Id !== ++sequence || typeof request.Sql !== 'string' ||
          typeof request.Script !== 'boolean' || !Array.isArray(request.Parameters) ||
          request.Parameters.some(p => p !== null && typeof p !== 'string') ||
          (request.Script && request.Parameters.length)) throw new TypeError();
      yield request;
    }
  }
  if (received || frame !== header) throw new RangeError();
}

async function reply(response) {
  // Reject an oversized result using SQLSTATE program_limit_exceeded.
  let encoded = response.Value?.length > maxFrame ? null : JSON.stringify(response);
  if (!encoded || Buffer.byteLength(encoded) > maxFrame)
    encoded = JSON.stringify({ ...response, Value: null, Error: '54000' });
  const prefix = Buffer.alloc(4);
  prefix.writeUInt32LE(Buffer.byteLength(encoded));
  process.stdout.write(prefix);
  if (!process.stdout.write(encoded)) await once(process.stdout, 'drain');
}

async function serve(directory) {
  const database = await PGlite.create(directory, {
    // Resolve only files extracted from this build. A # or % in a temp path
    // must not change asset resolution through an implicit file URL.
    pgliteWasmModule: await WebAssembly.compile(asset('pglite.wasm')),
    initdbWasmModule: await WebAssembly.compile(asset('initdb.wasm')),
    fsBundle: new Blob([asset('pglite.data')]),
    startParams: [...PGlite.defaultStartParams.filter(option => option !== '-F'),
      '-c', 'wal_sync_method=fsync'],
    relaxedDurability: false
  });

  // PGlite 0.6.4 uses Emscripten NODEFS. fd_sync dispatches to an optional
  // stream operation that NODEFS does not supply. Bridge it explicitly and
  // count successful WAL flushes, not just the value of the fsync setting.
  let walFlushes = 0;
  const { NODEFS, FS } = database.Module;
  NODEFS.stream_ops.fsync = stream => NODEFS.tryFSOperation(() => {
    if (process.platform === 'win32' && FS.isDir(stream.node.mode)) return 0;
    fs.fsyncSync(stream.nfd);
    if (stream.path.includes('/pg_wal/')) walFlushes++;
    return 0;
  });

  // The host may have died after sending a request. Finish the transaction
  // and let the finally block close PostgreSQL even if the reply pipe broke.
  process.stdout.on('error', () => {
    process.exitCode = 1;
    process.stdin.destroy();
  });
  try {
    for await (const { Id, Sql, Parameters, Script } of requests()) {
      const response = { Id, Value: null, Error: null, WalFlushes: 0 };
      try {
        if (Script) {
          await database.exec(Sql);
        } else {
          const result = await database.query(Sql, Parameters, { rowMode: 'array' });
          const value = result.rows[0]?.[0];
          response.Value = value == null ? null : String(value);
        }
      } catch (error) {
        // Do not leak player data, SQL, file paths or environment in diagnostics.
        response.Error = /^[A-Z0-9]{5}$/.test(error?.code) ? error.code : 'ERROR';
      }
      response.WalFlushes = walFlushes;
      await reply(response);
    }
  } finally {
    await database.close();
  }
}

async function main() {
  // The host handles Ctrl+C and closes stdin as part of normal shutdown.
  process.on('SIGINT', () => {});
  const directory = process.argv[2];
  const lock = await claim(directory);
  try {
    await serve(directory);
  } finally {
    lock.close();
  }
}

main().catch(() => { process.exitCode = 1; });
