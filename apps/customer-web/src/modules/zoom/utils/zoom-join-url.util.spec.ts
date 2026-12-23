import { sanitizeZoomJoinUrl } from './zoom-join-url.util';

describe('sanitizeZoomJoinUrl', () => {
  it('allows valid HTTPS Zoom join URLs and trims whitespace', () => {
    expect(sanitizeZoomJoinUrl('https://zoom.us/j/123456789')).toBe('https://zoom.us/j/123456789');
    expect(sanitizeZoomJoinUrl('  https://us02web.zoom.us/j/987654321?pwd=abc  ')).toBe(
      'https://us02web.zoom.us/j/987654321?pwd=abc',
    );
  });

  it('rejects null, empty and blank values', () => {
    expect(sanitizeZoomJoinUrl(null)).toBeNull();
    expect(sanitizeZoomJoinUrl(undefined)).toBeNull();
    expect(sanitizeZoomJoinUrl('')).toBeNull();
    expect(sanitizeZoomJoinUrl('   ')).toBeNull();
  });

  it('rejects non-HTTPS or malformed URLs', () => {
    expect(sanitizeZoomJoinUrl('http://zoom.us/j/123456789')).toBeNull();
    expect(sanitizeZoomJoinUrl('zoom.us/j/123456789')).toBeNull();
    expect(sanitizeZoomJoinUrl('not a url')).toBeNull();
  });

  it('rejects URLs with embedded credentials', () => {
    expect(sanitizeZoomJoinUrl('https://user:pass@zoom.us/j/123')).toBeNull();
  });

  it('rejects Zoom host start URLs', () => {
    expect(sanitizeZoomJoinUrl('https://zoom.us/s/123456789')).toBeNull();
    expect(sanitizeZoomJoinUrl('https://zoom.us/S/123456789')).toBeNull();
  });

  it('rejects URLs carrying a host ZAK token', () => {
    expect(sanitizeZoomJoinUrl('https://zoom.us/j/123456789?zak=host-token')).toBeNull();
    expect(sanitizeZoomJoinUrl('https://zoom.us/j/123456789?pwd=abc&ZAK=host-token')).toBeNull();
  });

  it('rejects URLs longer than 1000 characters', () => {
    expect(sanitizeZoomJoinUrl(`https://zoom.us/j/${'9'.repeat(1000)}`)).toBeNull();
  });
});
