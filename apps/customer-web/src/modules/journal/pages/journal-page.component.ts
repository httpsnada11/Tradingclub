import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { SkeletonComponent } from '../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../shared/ui/state-message/state-message.component';
import { EntriesPanelComponent } from '../components/entries-panel/entries-panel.component';
import { PerformanceSummaryComponent } from '../components/performance-summary/performance-summary.component';
import { TagsManagerComponent } from '../components/tags-manager/tags-manager.component';
import { TradesPanelComponent } from '../components/trades-panel/trades-panel.component';
import { JournalFacade } from '../journal.facade';
import { JournalTab } from '../types/journal.types';

interface TabItem {
  id: JournalTab;
  labelKey: string;
}

@Component({
  selector: 'app-journal-page',
  standalone: true,
  imports: [SkeletonComponent, StateMessageComponent, PerformanceSummaryComponent, TradesPanelComponent, EntriesPanelComponent, TagsManagerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="journal-page">
      <header class="journal-header">
        <div>
          <h1>{{ i18n.t('module.journal.name') }}</h1>
          <p class="journal-subtitle">{{ i18n.t('module.journal.description') }}</p>
        </div>
      </header>

      <nav class="journal-tabs" role="tablist" [attr.aria-label]="i18n.t('module.journal.name')" (keydown)="onTabKeydown($event)">
        @for (tab of tabs; track tab.id) {
          <button
            type="button"
            role="tab"
            class="journal-tab"
            [class.active]="facade.activeTab() === tab.id"
            [attr.aria-selected]="facade.activeTab() === tab.id"
            [attr.id]="'journal-tab-' + tab.id"
            [attr.aria-controls]="'journal-panel-' + tab.id"
            (click)="selectTab(tab.id)"
          >
            {{ i18n.t(tab.labelKey) }}
          </button>
        }
      </nav>

      @if (facade.error(); as errorMessage) {
        <div class="journal-error">
          <app-state-message
            tone="error"
            [title]="i18n.t('module.journal.name')"
            [message]="errorMessage"
            [actionLabel]="i18n.t('journal.retry')"
            (action)="reloadActiveTab()"
          />
        </div>
      }

      @if (facade.loading()) {
        <div class="journal-loading" aria-live="polite">
          <app-skeleton height="88px" />
          <app-skeleton height="200px" />
        </div>
      } @else {
        <div
          class="journal-panel"
          role="tabpanel"
          [attr.id]="'journal-panel-' + facade.activeTab()"
          [attr.aria-labelledby]="'journal-tab-' + facade.activeTab()"
        >
          @switch (facade.activeTab()) {
            @case ('overview') {
              <app-performance-summary />
            }
            @case ('entries') {
              <app-entries-panel />
            }
            @case ('trades') {
              <app-trades-panel />
            }
            @case ('tags') {
              <app-tags-manager />
            }
          }
        </div>
      }
    </section>
  `,
  styles: `
    .journal-page {
      display: flex;
      flex-direction: column;
      gap: 1rem;
      padding: 1.5rem;
      max-width: 1200px;
      margin: 0 auto;
    }

    .journal-header h1 {
      margin: 0;
      font-size: 1.5rem;
      font-weight: 600;
      color: var(--color-text, inherit);
    }

    .journal-subtitle {
      margin: 0.25rem 0 0;
      color: var(--color-text-muted, inherit);
      opacity: 0.8;
      font-size: 0.9375rem;
    }

    .journal-tabs {
      display: flex;
      gap: 0.5rem;
      border-bottom: 1px solid var(--color-border, rgba(128, 128, 128, 0.25));
      overflow-x: auto;
      padding-bottom: 0.25rem;
    }

    .journal-tab {
      background: transparent;
      border: none;
      border-bottom: 2px solid transparent;
      padding: 0.5rem 0.875rem;
      font: inherit;
      font-weight: 500;
      color: var(--color-text-muted, inherit);
      cursor: pointer;
      white-space: nowrap;
    }

    .journal-tab.active {
      color: var(--color-primary, inherit);
      border-bottom-color: var(--color-primary, currentColor);
    }

    .journal-tab:focus-visible {
      outline: 2px solid var(--color-primary, currentColor);
      outline-offset: 2px;
      border-radius: 4px;
    }

    .journal-loading {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
    }

    .journal-panel {
      padding: 1.25rem;
      border: 1px solid var(--color-border, rgba(128, 128, 128, 0.25));
      border-radius: 8px;
      background: var(--color-surface, transparent);
    }

    .journal-placeholder {
      margin: 0;
      color: var(--color-text-muted, inherit);
    }

    @media (max-width: 640px) {
      .journal-page {
        padding: 1rem;
      }
      .journal-tab {
        min-height: 44px;
      }
    }

    @media (prefers-reduced-motion: reduce) {
      * {
        transition-duration: 0.01ms !important;
        animation-duration: 0.01ms !important;
      }
    }
  `,
})
export class JournalPageComponent implements OnInit {
  readonly facade = inject(JournalFacade);
  readonly i18n = inject(I18nService);

  readonly tabs: TabItem[] = [
    { id: 'overview', labelKey: 'journal.tab.overview' },
    { id: 'entries', labelKey: 'journal.tab.entries' },
    { id: 'trades', labelKey: 'journal.tab.trades' },
    { id: 'tags', labelKey: 'journal.tab.tags' },
  ];

  ngOnInit(): void {
    void this.facade.loadOverview();
  }

  selectTab(tab: JournalTab): void {
    this.facade.setTab(tab);
    if (tab === 'trades' && this.facade.trades().length === 0) {
      void this.facade.loadTrades();
    } else if (tab === 'entries') {
      if (this.facade.entries().length === 0) {
        void this.facade.loadEntries();
      }
      if (this.facade.trades().length === 0) {
        void this.facade.loadTrades();
      }
      if (this.facade.tags().length === 0) {
        void this.facade.loadTags();
      }
    } else if (tab === 'tags' && this.facade.tags().length === 0) {
      void this.facade.loadTags();
    }
  }

  onTabKeydown(event: KeyboardEvent): void {
    const idx = this.tabs.findIndex((t) => t.id === this.facade.activeTab());
    if (idx < 0) {
      return;
    }
    let nextIdx = -1;
    if (event.key === 'ArrowRight') {
      nextIdx = (idx + 1) % this.tabs.length;
    } else if (event.key === 'ArrowLeft') {
      nextIdx = (idx - 1 + this.tabs.length) % this.tabs.length;
    }
    if (nextIdx >= 0) {
      event.preventDefault();
      this.selectTab(this.tabs[nextIdx].id);
      const nextBtn = document.getElementById(`journal-tab-${this.tabs[nextIdx].id}`);
      nextBtn?.focus();
    }
  }

  reloadActiveTab(): void {
    switch (this.facade.activeTab()) {
      case 'overview':
        void this.facade.loadOverview();
        break;
      case 'entries':
        void this.facade.loadEntries();
        break;
      case 'trades':
        void this.facade.loadTrades();
        break;
      case 'tags':
        void this.facade.loadTags();
        break;
    }
  }
}
