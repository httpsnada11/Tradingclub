import { ShareService } from './share.service';

describe('ShareService', () => {
  let service: ShareService;
  const originalShare = (navigator as any).share;
  const originalCanShare = (navigator as any).canShare;
  const originalClipboard = (navigator as any).clipboard;

  beforeEach(() => {
    service = new ShareService();
  });

  afterEach(() => {
    (navigator as any).share = originalShare;
    (navigator as any).canShare = originalCanShare;
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: originalClipboard });
  });

  it('cleans tracking params and fragments from http(s) URLs only', () => {
    expect(service.cleanUrl('https://example.com/a?utm_source=x&fbclid=1&id=2#frag')).toBe('https://example.com/a?id=2');
    expect(service.cleanUrl('http://example.com/a?gclid=1')).toBe('http://example.com/a');
    expect(service.cleanUrl('javascript:alert(1)')).toBeNull();
    expect(service.cleanUrl('ftp://example.com/a')).toBeNull();
  });

  it('uses native share with title and url only', async () => {
    const share = jasmine.createSpy('share').and.resolveTo(undefined);
    const canShare = jasmine.createSpy('canShare').and.returnValue(true);
    (navigator as any).share = share;
    (navigator as any).canShare = canShare;

    const result = await service.share({ title: 'Headline', url: 'https://example.com/a?id=2' });

    expect(result).toEqual({ kind: 'native' });
    expect(canShare).toHaveBeenCalledWith({ title: 'Headline', url: 'https://example.com/a?id=2' });
    expect(share).toHaveBeenCalledWith({ title: 'Headline', url: 'https://example.com/a?id=2' });
    expect(share.calls.mostRecent().args[0].text).toBeUndefined();
  });

  it('falls back when canShare is false', async () => {
    (navigator as any).share = jasmine.createSpy('share');
    (navigator as any).canShare = jasmine.createSpy('canShare').and.returnValue(false);

    const result = await service.share({ title: 'Headline', url: 'https://example.com/a' });

    expect(result).toEqual({ kind: 'fallback' });
    expect((navigator as any).share).not.toHaveBeenCalled();
  });

  it('silently ignores AbortError', async () => {
    (navigator as any).share = jasmine.createSpy('share').and.rejectWith(new DOMException('cancel', 'AbortError'));
    (navigator as any).canShare = jasmine.createSpy('canShare').and.returnValue(true);

    const result = await service.share({ title: 'Headline', url: 'https://example.com/a' });

    expect(result).toEqual({ kind: 'dismissed' });
  });

  it('falls back on non-abort native share errors', async () => {
    (navigator as any).share = jasmine.createSpy('share').and.rejectWith(new Error('boom'));
    (navigator as any).canShare = jasmine.createSpy('canShare').and.returnValue(true);

    const result = await service.share({ title: 'Headline', url: 'https://example.com/a' });

    expect(result).toEqual({ kind: 'fallback' });
  });

  it('builds encoded target URLs', () => {
    const title = 'A&B? # "quote" \uD83D\uDE00';
    const targets = service.menuTargets({
      title,
      url: 'https://example.com/a?id=2&x=1',
    });
    const byId = Object.fromEntries(targets.map((t) => [t.id, t.href]));
    const encodedTitle = encodeURIComponent(title);
    const encodedUrl = encodeURIComponent('https://example.com/a?id=2&x=1');
    const encodedText = encodeURIComponent(`${title} https://example.com/a?id=2&x=1`);

    expect(byId['whatsapp']).toBe(`https://wa.me/?text=${encodedText}`);
    expect(byId['telegram']).toBe(`https://t.me/share/url?url=${encodedUrl}&text=${encodedTitle}`);
    expect(byId['x']).toBe(`https://twitter.com/intent/tweet?text=${encodedTitle}&url=${encodedUrl}`);
    expect(byId['linkedin']).toBe(`https://www.linkedin.com/sharing/share-offsite/?url=${encodedUrl}`);
    expect(byId['facebook']).toBe(`https://www.facebook.com/sharer/sharer.php?u=${encodedUrl}`);
    expect(byId['email']).toBe(`mailto:?subject=${encodedTitle}&body=${encodedText}`);
    expect(byId['copy']).toBeNull();
  });

  it('copies with clipboard and falls back to execCommand', async () => {
    const writeText = jasmine.createSpy('writeText').and.resolveTo(undefined);
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText } });
    await expectAsync(service.copyLink('https://example.com/a?utm_source=x')).toBeResolvedTo({ kind: 'copied' });
    expect(writeText).toHaveBeenCalledWith('https://example.com/a');

    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText: jasmine.createSpy().and.rejectWith(new Error('nope')) } });
    spyOn(document, 'execCommand').and.returnValue(true);
    await expectAsync(service.copyLink('https://example.com/a')).toBeResolvedTo({ kind: 'copied' });

    (document.execCommand as jasmine.Spy).and.returnValue(false);
    await expectAsync(service.copyLink('https://example.com/a')).toBeResolvedTo({ kind: 'copy-failed' });
  });
});
