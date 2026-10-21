export function safeReturnPath(value: unknown): string {
  if (typeof value !== 'string' || !value.startsWith('/') || /[\\\s\u0000-\u001f\u007f]/.test(value)) return '/';
  try {
    const base = 'https://schoolcrm.invalid';
    const url = new URL(value, base);
    const pathname = decodeURIComponent(url.pathname);
    if (url.origin !== base || pathname.startsWith('//') || pathname.includes('\\')
      || /^\/login\/?$/i.test(pathname)) return '/';
    return url.pathname + url.search + url.hash;
  } catch {
    return '/';
  }
}
