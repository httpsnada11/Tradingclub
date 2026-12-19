import { ChangeDetectionStrategy, Component, ElementRef, OnDestroy, OnInit, computed, inject, viewChild } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { EventBus } from '../../../shared/events/event-bus';
import { ModuleRegistry } from '../../registry/module-registry';
import { NewsFacade } from '../hooks/news.facade';
import { NewsItemDto } from '../types/news.types';

@Component({
  selector: 'app-news-page',
  standalone: true,
  imports: [CommonModule],
  providers: [NewsFacade],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './news-page.component.html',
  styleUrl: './news-page.component.css',
})
export class NewsPageComponent implements OnInit, OnDestroy {
  protected readonly f = inject(NewsFacade);
  protected readonly i18n = inject(I18nService);
  private readonly bus = inject(EventBus);
  private readonly registry = inject(ModuleRegistry);
  private readonly router = inject(Router);

  protected readonly sentinel = viewChild<ElementRef<HTMLElement>>('sentinel');
  private observer?: IntersectionObserver;

  protected readonly tabs = computed(() => {
    const cats = this.f.categories();
    return [
      { id: 'all', label: this.i18n.t('news.tab.all') },
      ...cats.map(c => ({ id: c.id, label: this.i18n.t(c.labelKey) })),
      { id: 'saved', label: this.i18n.t('news.tab.saved') },
    ];
  });

  ngOnInit(): void {
    this.f.init();
    this.setupObserver();
  }

  ngOnDestroy(): void {
    this.f.dispose();
    this.observer?.disconnect();
  }

  protected onSearch(ev: Event): void {
    const value = (ev.target as HTMLInputElement).value;
    this.f.onSearchInput(value);
  }

  protected onTabKeydown(ev: KeyboardEvent, index: number): void {
    const tabs = this.tabs();
    let next = index;
    if (ev.key === 'ArrowRight') next = (index + 1) % tabs.length;
    else if (ev.key === 'ArrowLeft') next = (index - 1 + tabs.length) % tabs.length;
    else if (ev.key === 'Home') next = 0;
    else if (ev.key === 'End') next = tabs.length - 1;
    else return;
    ev.preventDefault();
    this.f.setTab(tabs[next].id);
    const el = (ev.currentTarget as HTMLElement).parentElement?.querySelectorAll<HTMLElement>('[role="tab"]')[next];
    el?.focus();
  }

  protected relativeTime(iso: string): string {
    const date = new Date(iso);
    const now = new Date();
    const diffMs = date.getTime() - now.getTime();
    const diffSec = Math.round(diffMs / 1000);
    const rtf = new Intl.RelativeTimeFormat(this.f.lang() === 'es' ? 'es' : 'en', { numeric: 'auto' });
    const absSec = Math.abs(diffSec);
    if (absSec < 60) return rtf.format(diffSec, 'second');
    const diffMin = Math.round(diffSec / 60);
    if (Math.abs(diffMin) < 60) return rtf.format(diffMin, 'minute');
    const diffHr = Math.round(diffMin / 60);
    if (Math.abs(diffHr) < 24) return rtf.format(diffHr, 'hour');
    const diffDay = Math.round(diffHr / 24);
    return rtf.format(diffDay, 'day');
  }

  protected fullDate(iso: string): string {
    const d = new Date(iso);
    return new Intl.DateTimeFormat(this.f.lang() === 'es' ? 'es' : 'en', {
      dateStyle: 'medium', timeStyle: 'short'
    }).format(d);
  }

  protected initial(name: string): string {
    return (name || '?').trim().charAt(0).toUpperCase();
  }

  protected trackById(_: number, item: NewsItemDto): string { return item.id; }

  protected onImgError(ev: Event): void {
    const img = ev.target as HTMLImageElement;
    const box = img.closest('.news-card__media') as HTMLElement | null;
    if (box) box.style.display = 'none';
  }

  protected analyse(): void {
    const visible = this.f.visibleItems().slice(0, 5).map(i => ({
      id: i.id, title: i.title, source: i.sourceName, url: i.url, category: i.category, tickers: i.tickers
    }));
    this.bus.publish('news.analyseRequested', { items: visible, lang: this.f.lang() });
    const route = this.registry.routeFor('trading-ai');
    if (route) this.router.navigateByUrl(route);
  }

  private setupObserver(): void {
    if (typeof IntersectionObserver === 'undefined') return;
    // defer to allow view to render
    setTimeout(() => {
      this.observer = new IntersectionObserver((entries) => {
        if (entries.some(e => e.isIntersecting)) this.f.loadMore();
      }, { rootMargin: '200px' });
      const el = this.sentinel()?.nativeElement;
      if (el) this.observer.observe(el);
    }, 0);
  }
}
