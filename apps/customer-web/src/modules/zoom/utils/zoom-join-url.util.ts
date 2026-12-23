const MAX_JOIN_URL_LENGTH = 1000;

export function sanitizeZoomJoinUrl(rawUrl: string | null | undefined): string | null {
  if (!rawUrl) {
    return null;
  }

  const candidate = rawUrl.trim();
  if (!candidate || candidate.length > MAX_JOIN_URL_LENGTH) {
    return null;
  }

  let url: URL;
  try {
    url = new URL(candidate);
  } catch {
    return null;
  }

  if (url.protocol !== 'https:' || !url.hostname) {
    return null;
  }

  if (url.username || url.password) {
    return null;
  }

  if (url.pathname.toLowerCase().startsWith('/s/')) {
    return null;
  }

  const hasZakToken = Array.from(url.searchParams.keys()).some(
    (key) => key.toLowerCase() === 'zak',
  );
  if (hasZakToken) {
    return null;
  }

  return candidate;
}
