import { sanitizeCustomerJoinUrl } from './event-join-url.util';

describe('sanitizeCustomerJoinUrl', () => {
  it('allows valid HTTPS Zoom join URLs', () => {
    expect(sanitizeCustomerJoinUrl('https://zoom.us/j/123456789')).toBe(
      'https://zoom.us/j/123456789'
    );
    expect(sanitizeCustomerJoinUrl('  https://us02web.zoom.us/j/987654321?pwd=abc  ')).toBe(
      'https://us02web.zoom.us/j/987654321?pwd=abc'
    );
  });

  it('rejects missing, non-HTTPS, malformed, and host URLs', () => {
    expect(sanitizeCustomerJoinUrl(null)).toBeNull();
    expect(sanitizeCustomerJoinUrl('')).toBeNull();
    expect(sanitizeCustomerJoinUrl('http://zoom.us/j/123456789')).toBeNull();
    expect(sanitizeCustomerJoinUrl('javascript:alert(1)')).toBeNull();
    expect(sanitizeCustomerJoinUrl('data:text/html,<script>alert(1)</script>')).toBeNull();
    expect(sanitizeCustomerJoinUrl('not-a-url')).toBeNull();
    expect(sanitizeCustomerJoinUrl('https://user:pass@zoom.us/j/123')).toBeNull();
    expect(sanitizeCustomerJoinUrl('https://zoom.us/s/123456789')).toBeNull();
    expect(sanitizeCustomerJoinUrl('https://zoom.us/j/123456789?zak=host-token')).toBeNull();
    expect(sanitizeCustomerJoinUrl('https://zoom.us/j/' + '9'.repeat(1000))).toBeNull();
  });
});
