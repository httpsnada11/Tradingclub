const MAX_JOIN_URL_LENGTH = 1000;

export function sanitizeCustomerJoinUrl(rawUrl: string | null | undefined): string | null {
  if (!rawUrl) return null;

  const candidate = rawUrl.trim();
  if (!candidate || candidate.length > MAX_JOIN_URL_LENGTH) return null;

  let parsed: URL;
  try {
    parsed = new URL(candidate);
  } catch {
    return null;
  }

  if (parsed.protocol !== 'https:') return null;
  if (!parsed.hostname) return null;
  if (parsed.username || parsed.password) return null;

  // Block Zoom host start URLs or host ZAK tokens on the customer UI as defense in depth.
  if (parsed.pathname.toLowerCase().startsWith('/s/')) return null;
  for (const key of parsed.searchParams.keys()) {
    if (key.toLowerCase() === 'zak') return null;
  }

  return candidate;
}
