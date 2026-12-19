import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { NewsApiClient } from '../api/news-api.client';
import { NewsCategoryDto, NewsItemDto } from '../types/news.types';

type LoadStatus = 'loading' | 'ready' | 'error';

@Injectable()
export class NewsFacade {
  private readonly api = inject(NewsApiClient);
  readonly i18n = inject(I18nService);

  readonly status = signal<LoadStatus>('loading');
  readonly items = signal<NewsItemDto[]>([]);
  readonly categories = signal<NewsCategoryDto[]>([]);
  readonly nextCursor = signal<string | null>(null);
  readonly loadingMore = signal(false);
  readonly moreError = signal(false);
  readonly query = signal('');
  readonly activeTab = signal<string>('all'); // 'all' | category id | 'saved'
  readonly lang = signal<'en' | 'es'>((this.i18n.language() as any) === 'es' ? 'es' : 'en');
  readonly newCount = signal(0);
  readonly toast = signal<string | null>(null);

  private latestSeen: string | null = null;
  private searchTimer: any = null;
  private newCountTimer: any = null;

  readonly isSavedTab = computed(() => this.activeTab() === 'saved');
  readonly hasMore = computed(() => !!this.nextCursor());
  readonly visibleItems = computed(() => this.items());

  async init(startPolling = true): Promise<void> {
    this.loadCategories();
    await this.reload();
    if (startPolling) this.startNewCountPolling();
  }

  dispose(): void {
    if (this.searchTimer) clearTimeout(this.searchTimer);
    if (this.newCountTimer) clearInterval(this.newCountTimer);
  }

  loadCategories(): void {
    this.api.getCategories().subscribe({
      next: (cats) => this.categories.set(cats),
      error: () => this.categories.set([
        { id: 'forex', labelKey: 'news.category.forex' },
        { id: 'markets', labelKey: 'news.category.markets' },
        { id: 'crypto', labelKey: 'news.category.crypto' },
      ]),
    });
  }

  async reload(): Promise<void> {
    this.status.set('loading');
    this.moreError.set(false);
    try {
      const page = await this.fetchPage(null);
      this.items.set(page.items);
      this.nextCursor.set(page.nextCursor ?? null);
      this.status.set('ready');
      this.markSeen(page.items);
      this.newCount.set(0);
    } catch {
      this.status.set('error');
    }
  }

  private fetchPage(cursor: string | null) {
    const lang = this.lang();
    const q = this.query().trim() || undefined;
    if (this.isSavedTab()) {
      return firstValueFrom(this.api.getSaved({ cursor: cursor ?? undefined, limit: 20, lang, q }));
    }
    const category = this.activeTab() !== 'all' ? this.activeTab() : undefined;
    return firstValueFrom(this.api.getItems({ category, q, cursor: cursor ?? undefined, limit: 20, lang }));
  }

  async loadMore(): Promise<void> {
    const cursor = this.nextCursor();
    if (!cursor || this.loadingMore()) return;
    this.loadingMore.set(true);
    this.moreError.set(false);
    try {
      const page = await this.fetchPage(cursor);
      const seen = new Set(this.items().map(i => i.id));
      const merged = [...this.items(), ...page.items.filter(i => !seen.has(i.id))];
      this.items.set(merged);
      this.nextCursor.set(page.nextCursor ?? null);
    } catch {
      this.moreError.set(true);
    } finally {
      this.loadingMore.set(false);
    }
  }

  setTab(tab: string): void {
    if (this.activeTab() === tab) return;
    this.activeTab.set(tab);
    this.reload();
  }

  setLang(lang: 'en' | 'es'): void {
    if (this.lang() === lang) return;
    this.lang.set(lang);
    // re-render uses title field from server? we need refetch for lang-specific fallback resolution
    this.reload();
  }

  onSearchInput(value: string): void {
    this.query.set(value);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.reload(), 300);
  }

  clearSearch(): void {
    this.query.set('');
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.reload();
  }

  async toggleSave(item: NewsItemDto): Promise<void> {
    const wasSaved = item.saved;
    this.items.update(list => list.map(i => i.id === item.id ? { ...i, saved: !wasSaved } : i));
    try {
      if (wasSaved) await firstValueFrom(this.api.unsave(item.id));
      else await firstValueFrom(this.api.save(item.id));
      if (this.isSavedTab() && wasSaved) {
        this.items.update(list => list.filter(i => i.id !== item.id));
      }
    } catch {
      // rollback
      this.items.update(list => list.map(i => i.id === item.id ? { ...i, saved: wasSaved } : i));
      this.showToast(this.i18n.t('news.state.error'));
    }
  }

  async share(item: NewsItemDto): Promise<void> {
    const data = { title: item.title, url: item.url };
    const nav: any = navigator as any;
    if (nav.share) {
      try { await nav.share(data); return; } catch { /* user cancelled or unsupported */ }
    }
    try {
      await navigator.clipboard.writeText(item.url);
      this.showToast(this.i18n.t('news.share.copied'));
    } catch {
      // fallback
      const ta = document.createElement('textarea');
      ta.value = item.url; ta.style.position = 'fixed'; ta.style.opacity = '0';
      document.body.appendChild(ta); ta.select(); document.execCommand('copy'); document.body.removeChild(ta);
      this.showToast(this.i18n.t('news.share.copied'));
    }
  }

  async loadNewPosts(): Promise<void> {
    // reload feed from top and prepend semantics handled by full reload for simplicity/correctness
    await this.reload();
  }

  private markSeen(items: NewsItemDto[]): void {
    if (items.length > 0) {
      const top = items[0].publishedAtUtc;
      if (!this.latestSeen || top > this.latestSeen) this.latestSeen = top;
    }
  }

  private startNewCountPolling(): void {
    this.newCountTimer = setInterval(() => this.checkNew(), 60000);
  }

  private async checkNew(): Promise<void> {
    if (!this.latestSeen || this.isSavedTab()) return;
    try {
      const res = await firstValueFrom(this.api.getNewCount(this.latestSeen));
      this.newCount.set(res.count);
    } catch { /* ignore */ }
  }

  private showToast(msg: string): void {
    this.toast.set(msg);
    setTimeout(() => { if (this.toast() === msg) this.toast.set(null); }, 2000);
  }
}
