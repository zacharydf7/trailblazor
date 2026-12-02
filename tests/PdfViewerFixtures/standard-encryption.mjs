// Encrypts a PDF the way the standard security handler expects, for the fixtures and the docs' samples.
import { createHash } from "node:crypto";

/**
 * The standard security handler with 128-bit RC4 (revision 3), following algorithms 1, 2, 3 and 5 of ISO 32000-1. Only
 * streams are encrypted here, so an encrypted fixture can't have strings in its dictionaries.
 */
export function standardEncryption(ownerPassword, userPassword) {
  const padding = Buffer.from("28BF4E5E4E758A4164004E56FFFA01082E2E00B6D0683E802F0CA9FE6453697A", "hex");
  const pad = (password) => Buffer.concat([Buffer.from(password, "latin1"), padding]).subarray(0, 32);
  const md5 = (...parts) => createHash("md5").update(Buffer.concat(parts)).digest();
  const md5Repeated = (data) => Array.from({ length: 50 }).reduce((digest) => md5(digest), data);
  // Twenty passes, each with the key XORed with the pass number.
  const rc4Repeated = (key, data) =>
    Array.from({ length: 20 }).reduce((result, _, pass) => rc4(key.map((byte) => byte ^ pass), result), data);
  const id = Buffer.from("0123456789ABCDEF0123456789ABCDEF", "hex");
  const permissions = Buffer.from([0xfc, 0xff, 0xff, 0xff]);

  const owner = rc4Repeated(md5Repeated(md5(pad(ownerPassword))), pad(userPassword));
  const key = md5Repeated(md5(pad(userPassword), owner, permissions, id));
  const user = Buffer.concat([rc4Repeated(key, md5(padding, id)), Buffer.alloc(16)]);
  const hex = (bytes) => `<${bytes.toString("hex")}>`;
  return {
    id: hex(id),
    dictionary: `<< /Filter /Standard /V 2 /R 3 /Length 128 /O ${hex(owner)} /U ${hex(user)} /P -4 >>`,
    encrypt(objectNumber, content) {
      const number = Buffer.from([objectNumber & 0xff, (objectNumber >> 8) & 0xff, (objectNumber >> 16) & 0xff, 0, 0]);
      return rc4(md5(key, number), Buffer.from(content, "latin1")).toString("latin1");
    },
  };
}

function rc4(key, data) {
  const state = Uint8Array.from({ length: 256 }, (_, index) => index);
  for (let i = 0, j = 0; i < 256; i++) {
    j = (j + state[i] + key[i % key.length]) & 0xff;
    [state[i], state[j]] = [state[j], state[i]];
  }
  const output = Buffer.alloc(data.length);
  for (let index = 0, i = 0, j = 0; index < data.length; index++) {
    i = (i + 1) & 0xff;
    j = (j + state[i]) & 0xff;
    [state[i], state[j]] = [state[j], state[i]];
    output[index] = data[index] ^ state[(state[i] + state[j]) & 0xff];
  }
  return output;
}
