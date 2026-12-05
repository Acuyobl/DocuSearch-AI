const crypto = require("node:crypto");

function base32Decode(input) {
  const alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
  const clean = input.replace(/=+$/, "").toUpperCase();
  let bits = "";
  for (const char of clean) {
    const value = alphabet.indexOf(char);
    if (value < 0) throw new Error("Secreto TOTP inválido");
    bits += value.toString(2).padStart(5, "0");
  }
  const bytes = [];
  for (let index = 0; index + 8 <= bits.length; index += 8) bytes.push(parseInt(bits.slice(index, index + 8), 2));
  return Buffer.from(bytes);
}

function totp(secret, now = Date.now()) {
  const counter = Math.floor(now / 30_000);
  const buffer = Buffer.alloc(8);
  buffer.writeBigUInt64BE(BigInt(counter));
  const digest = crypto.createHmac("sha1", base32Decode(secret)).update(buffer).digest();
  const offset = digest[digest.length - 1] & 0x0f;
  return String((digest.readUInt32BE(offset) & 0x7fffffff) % 1_000_000).padStart(6, "0");
}

// El servidor rechaza reutilizar el mismo step TOTP. El arnés comparte
// estado entre specs del mismo worker para esperar la siguiente ventana.
const usedSteps = globalThis.__docusearchTotpSteps ||= new Map();

async function login(page, { email = process.env.E2E_EMAIL, secret = process.env.E2E_TOTP_SECRET } = {}) {
  if (!email || !secret) throw new Error("Configura E2E_EMAIL y E2E_TOTP_SECRET.");
  const current = Math.floor(Date.now() / 30_000);
  if (usedSteps.get(secret) === current) {
    await page.waitForTimeout(30_000 - (Date.now() % 30_000) + 800);
  }
  const step = Math.floor(Date.now() / 30_000);
  usedSteps.set(secret, step);
  await page.goto("/login");
  await page.fill("#email", email);
  await page.fill("#code", totp(secret));
  await page.click('button[type="submit"]');
  await page.waitForURL((url) => !url.pathname.startsWith("/login"), { timeout: 30_000 });
}

module.exports = { totp, login };
