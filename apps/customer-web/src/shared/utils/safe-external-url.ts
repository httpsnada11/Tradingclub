export interface SafeExternalUrlOptions {
  baseUrl: string;
  allowedHosts: readonly string[];
  params: Record<string, string>;
}

export function buildSafeExternalUrl(options: SafeExternalUrlOptions): string | null {
  let url: URL;
  try {
    url = new URL(options.baseUrl);
  } catch {
    return null;
  }

  url.search = '';
  url.hash = '';

  for (const [key, value] of Object.entries(options.params)) {
    url.searchParams.set(key, value);
  }

  if (!isAllowedExternalUrl(url, options.allowedHosts)) return null;
  return url.toString();
}

export function isAllowedExternalUrl(url: URL, allowedHosts: readonly string[]): boolean {
  if (url.protocol !== 'https:') return false;
  if (url.username || url.password) return false;

  const hostname = url.hostname.toLowerCase();
  return allowedHosts.some((allowed) => allowed.toLowerCase() === hostname);
}
