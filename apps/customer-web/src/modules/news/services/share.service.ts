import { Injectable } from '@angular/core';

export interface SharePayload {
  title: string;
  url: string;
}

export interface ShareMenuTarget {
  id: 'copy' | 'whatsapp' | 'telegram' | 'x' | 'linkedin' | 'facebook' | 'email';
  labelKey: string;
  href: string | null;
}

export type ShareOutcome =
  | { kind: 'native' }
  | { kind: 'dismissed' }
  | { kind: 'fallback' }
  | { kind: 'copied' }
  | { kind: 'copy-failed' }
  | { kind: 'invalid' };

@Injectable({ providedIn: 'root' })
export class ShareService {
  buildPayload(title: string, rawUrl: string): SharePayload | null {
    const url = this.cleanUrl(rawUrl);
    if (!url) return null;
    return { title: (title ?? '').trim(), url };
  }

  cleanUrl(rawUrl: string): string | null {
    const trimmed = (rawUrl ?? '').trim();
    if (!trimmed) return null;
    try {
      const parsed = new URL(trimmed);
      if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') return null;
      const params = new URLSearchParams(parsed.search);
      [...params.keys()].forEach((key) => {
        const lower = key.toLowerCase();
        if (lower.startsWith('utm_') || lower === 'fbclid' || lower === 'gclid' || lower === 'mc_cid' || lower === 'mc_eid') {
          params.delete(key);
        }
      });
      const search = params.toString();
      parsed.search = search ? `?${search}` : '';
      parsed.hash = '';
      return parsed.toString();
    } catch {
      return null;
    }
  }

  canNativeShare(payload: SharePayload): boolean {
    const nav = this.nav();
    if (!nav?.share) return false;
    try {
      return typeof nav.canShare === 'function' ? nav.canShare(payload) : true;
    } catch {
      return false;
    }
  }

  async share(payload: SharePayload): Promise<ShareOutcome> {
    if (!this.buildPayload(payload.title, payload.url)) return { kind: 'invalid' };
    if (this.canNativeShare(payload)) {
      try {
        await this.nav()!.share!(payload);
        return { kind: 'native' };
      } catch (error) {
        if (this.isAbortError(error)) return { kind: 'dismissed' };
        return { kind: 'fallback' };
      }
    }
    return { kind: 'fallback' };
  }

  async copyLink(url: string): Promise<ShareOutcome> {
    const clean = this.cleanUrl(url);
    if (!clean) return { kind: 'invalid' };
    try {
      if (this.clipboard()?.writeText) {
        await this.clipboard()!.writeText(clean);
        return { kind: 'copied' };
      }
    } catch {
      // fall through to legacy copy
    }
    return this.legacyCopy(clean) ? { kind: 'copied' } : { kind: 'copy-failed' };
  }

  menuTargets(payload: SharePayload): ShareMenuTarget[] {
    const title = encodeURIComponent(payload.title);
    const url = encodeURIComponent(payload.url);
    const text = encodeURIComponent(`${payload.title} ${payload.url}`.trim());
    return [
      { id: 'copy', labelKey: 'news.action.copyLink', href: null },
      { id: 'whatsapp', labelKey: 'news.share.whatsapp', href: `https://wa.me/?text=${text}` },
      { id: 'telegram', labelKey: 'news.share.telegram', href: `https://t.me/share/url?url=${url}&text=${title}` },
      { id: 'x', labelKey: 'news.share.x', href: `https://twitter.com/intent/tweet?text=${title}&url=${url}` },
      { id: 'linkedin', labelKey: 'news.share.linkedin', href: `https://www.linkedin.com/sharing/share-offsite/?url=${url}` },
      { id: 'facebook', labelKey: 'news.share.facebook', href: `https://www.facebook.com/sharer/sharer.php?u=${url}` },
      { id: 'email', labelKey: 'news.share.email', href: `mailto:?subject=${title}&body=${text}` },
    ];
  }

  openTarget(href: string): void {
    if (!this.isSafeTarget(href)) return;
    const win = this.windowRef();
    if (!win?.open) return;
    win.open(href, '_blank', 'noopener,noreferrer');
  }

  isSafeTarget(href: string): boolean {
    try {
      const parsed = new URL(href);
      return ['https:', 'mailto:'].includes(parsed.protocol);
    } catch {
      return false;
    }
  }

  private legacyCopy(text: string): boolean {
    const doc = this.documentRef();
    if (!doc?.body || typeof doc.createElement !== 'function') return false;
    const textarea = doc.createElement('textarea');
    textarea.value = text;
    textarea.setAttribute('readonly', '');
    textarea.style.position = 'fixed';
    textarea.style.opacity = '0';
    doc.body.appendChild(textarea);
    textarea.select();
    let copied = false;
    try {
      copied = typeof doc.execCommand === 'function' ? doc.execCommand('copy') : false;
    } catch {
      copied = false;
    } finally {
      doc.body.removeChild(textarea);
    }
    return copied;
  }

  private isAbortError(error: unknown): boolean {
    return error instanceof DOMException
      ? error.name === 'AbortError'
      : !!error && typeof error === 'object' && (error as { name?: string }).name === 'AbortError';
  }

  private nav(): (Navigator & { share?: (data: ShareData) => Promise<void>; canShare?: (data: ShareData) => boolean }) | null {
    return typeof navigator === 'undefined' ? null : (navigator as any);
  }

  private clipboard(): Clipboard | null {
    return typeof navigator === 'undefined' ? null : (navigator.clipboard ?? null);
  }

  private windowRef(): Window | null {
    return typeof window === 'undefined' ? null : window;
  }

  private documentRef(): Document | null {
    return typeof document === 'undefined' ? null : document;
  }
}
