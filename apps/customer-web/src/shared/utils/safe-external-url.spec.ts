import { buildSafeExternalUrl, isAllowedExternalUrl } from './safe-external-url';

describe('safe-external-url', () => {
  it('builds a URL with exactly the given params', () => {
    const url = buildSafeExternalUrl({
      baseUrl: 'https://example.test/base?old=1#frag',
      allowedHosts: ['example.test'],
      params: { a: '1', b: 'two words' },
    });

    expect(url).toBe('https://example.test/base?a=1&b=two+words');
    const parsed = new URL(url!);
    expect(Array.from(parsed.searchParams.keys())).toEqual(['a', 'b']);
    expect(parsed.hash).toBe('');
  });

  it('rejects non-https, other hosts, userinfo, javascript, data, and empty', () => {
    const hosts = ['example.test'];
    expect(buildSafeExternalUrl({ baseUrl: 'http://example.test', allowedHosts: hosts, params: {} })).toBeNull();
    expect(buildSafeExternalUrl({ baseUrl: 'https://evil.test', allowedHosts: hosts, params: {} })).toBeNull();
    expect(buildSafeExternalUrl({ baseUrl: 'https://user@example.test', allowedHosts: hosts, params: {} })).toBeNull();
    expect(buildSafeExternalUrl({ baseUrl: 'https://example.test@evil.test', allowedHosts: hosts, params: {} })).toBeNull();
    expect(buildSafeExternalUrl({ baseUrl: 'javascript:alert(1)', allowedHosts: hosts, params: {} })).toBeNull();
    expect(buildSafeExternalUrl({ baseUrl: 'data:text/html,hi', allowedHosts: hosts, params: {} })).toBeNull();
    expect(buildSafeExternalUrl({ baseUrl: '', allowedHosts: hosts, params: {} })).toBeNull();
  });

  it('validates a final URL against the allowlist', () => {
    expect(isAllowedExternalUrl(new URL('https://example.test/path'), ['example.test'])).toBeTrue();
    expect(isAllowedExternalUrl(new URL('https://other.test/path'), ['example.test'])).toBeFalse();
  });
});
