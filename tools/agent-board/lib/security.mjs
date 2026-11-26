// The board can drive a real terminal, so it is locked down to this machine and to whoever
// holds the access key that the launcher opens in the browser.
import crypto from 'node:crypto';

export function createAccessKey() {
  return crypto.randomBytes(24).toString('hex');
}

/** Rejects requests whose Host header is not this server (defends against DNS rebinding). */
export function isAllowedHost(hostHeader, port) {
  return hostHeader === `127.0.0.1:${port}` || hostHeader === `localhost:${port}`;
}

/** WebSocket connections must come from the board page itself. */
export function isAllowedOrigin(origin, port) {
  return origin === `http://127.0.0.1:${port}` || origin === `http://localhost:${port}`;
}

export function isValidKey(candidate, accessKey) {
  if (typeof candidate !== 'string' || candidate.length !== accessKey.length) {
    return false;
  }
  return crypto.timingSafeEqual(Buffer.from(candidate), Buffer.from(accessKey));
}
