// Format checks only; the server remains authoritative. URL parsing performs no network I/O.
export function validIp(value: string | null | undefined): boolean {
  const ip = value?.trim();
  if (!ip) return true;
  if (ip.includes(':')) {
    if (!/^[0-9a-f:.]+$/i.test(ip)) return false;
    try { return new URL(`http://[${ip}]/`).hostname.startsWith('['); } catch { return false; }
  }
  return /^(?:\d{1,3}\.){3}\d{1,3}$/.test(ip) && ip.split('.').every(part => Number(part) <= 255 && (part.length === 1 || part[0] !== '0'));
}
