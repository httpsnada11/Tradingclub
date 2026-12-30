import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { FirstStepsApiClient, FirstStepsSummaryDto, OnboardingStepDto } from '../api/first-steps-api.client';

@Component({
  selector: 'app-first-steps-page',
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="fs-wrap">
      <header class="fs-header">
        <div>
          <h1>{{ i18n.t('module.first-steps.name') }}</h1>
          <p class="fs-subtitle">{{ i18n.t('module.first-steps.description') }}</p>
        </div>

        @if (summary(); as s) {
          <div class="fs-progress-box" aria-live="polite">
            <span class="fs-progress-text">
              {{ s.completedCount }} / {{ s.totalCount }} {{ i18n.t('firstSteps.progressLabel') }} ({{ s.progressPercent }}%)
            </span>
            <div class="fs-progress-track">
              <div class="fs-progress-fill" [style.width.%]="s.progressPercent"></div>
            </div>
          </div>
        }
      </header>

      @if (loading()) {
        <div class="fs-state">{{ i18n.t('firstSteps.loading') }}</div>
      } @else if (error()) {
        <div class="fs-state fs-error">
          <p>{{ error() }}</p>
          <button type="button" class="fs-btn fs-btn-primary" (click)="load()">
            {{ i18n.t('firstSteps.retry') }}
          </button>
        </div>
      } @else if (summary(); as s) {
        @if (actionError()) {
          <div class="fs-state fs-error" role="alert">{{ actionError() }}</div>
        }
        <ol class="fs-list">
          @for (step of s.steps; track step.id) {
            <li class="fs-card" [class.fs-done]="step.completed">
              <div class="fs-check" [attr.aria-label]="step.completed ? 'Completed' : 'Pending'">
                {{ step.completed ? '✓' : step.order }}
              </div>
              <div class="fs-body">
                <div class="fs-title-row">
                  <h2>{{ step.title }}</h2>
                  @if (step.isAutoTracked) {
                    <span class="fs-badge">{{ i18n.t('firstSteps.autoBadge') }}</span>
                  }
                  @if (step.completed) {
                    <span class="fs-badge fs-badge-done">{{ i18n.t('firstSteps.doneBadge') }}</span>
                  }
                </div>
                <p>{{ step.description }}</p>
              </div>
              <div class="fs-actions">
                <a class="fs-btn" [routerLink]="step.route">{{ i18n.t('firstSteps.open') }}</a>
                @if (!step.isAutoTracked && !step.completed) {
                  <button
                    type="button"
                    class="fs-btn fs-btn-primary"
                    [disabled]="busyStepId() === step.id"
                    (click)="markDone(step)"
                  >
                    {{ i18n.t('firstSteps.markDone') }}
                  </button>
                }
              </div>
            </li>
          }
        </ol>
      }
    </section>
  `,
  styles: [
    `
      :host { display: block; padding: var(--space-6) var(--space-4); }
      .fs-wrap { max-width: 860px; margin: 0 auto; display: flex; flex-direction: column; gap: var(--space-5); }
      .fs-header { display: flex; flex-wrap: wrap; justify-content: space-between; gap: var(--space-4); align-items: flex-end; }
      h1 { margin: 0 0 var(--space-2); font-size: var(--font-2xl); }
      .fs-subtitle { margin: 0; color: var(--text-secondary); }
      .fs-progress-box { min-width: 240px; display: flex; flex-direction: column; gap: var(--space-2); }
      .fs-progress-text { font-size: var(--font-sm); color: var(--text-secondary); font-weight: 600; }
      .fs-progress-track { height: 8px; background: var(--bg-elevated); border-radius: 999px; overflow: hidden; border: 1px solid var(--border-subtle); }
      .fs-progress-fill { height: 100%; background: var(--success); transition: width 0.25s ease; }
      .fs-state { padding: var(--space-5); border-radius: var(--radius-lg); background: var(--bg-surface); border: 1px solid var(--border-subtle); color: var(--text-secondary); text-align: center; }
      .fs-error { color: var(--danger); }
      .fs-list { list-style: none; padding: 0; margin: 0; display: flex; flex-direction: column; gap: var(--space-3); }
      .fs-card { display: grid; grid-template-columns: auto 1fr auto; gap: var(--space-4); align-items: center; padding: var(--space-4); background: var(--bg-surface); border: 1px solid var(--border-subtle); border-radius: var(--radius-lg); }
      .fs-done { opacity: 0.85; border-color: color-mix(in srgb, var(--success) 45%, var(--border-subtle)); }
      .fs-check { width: 32px; height: 32px; border-radius: 999px; display: inline-flex; align-items: center; justify-content: center; font-weight: 700; font-size: var(--font-sm); border: 1px solid var(--border-subtle); background: var(--bg-elevated); color: var(--text-primary); }
      .fs-done .fs-check { background: var(--success); color: var(--bg-primary); border-color: var(--success); }
      .fs-title-row { display: flex; flex-wrap: wrap; align-items: center; gap: var(--space-2); margin-bottom: 4px; }
      h2 { margin: 0; font-size: var(--font-md); }
      .fs-body p { margin: 0; font-size: var(--font-sm); color: var(--text-secondary); }
      .fs-badge { font-size: 11px; padding: 2px 8px; border-radius: 999px; border: 1px solid var(--border-subtle); color: var(--text-muted); text-transform: uppercase; letter-spacing: 0.04em; }
      .fs-badge-done { color: var(--success); border-color: color-mix(in srgb, var(--success) 45%, transparent); }
      .fs-actions { display: flex; gap: var(--space-2); align-items: center; }
      .fs-btn { display: inline-flex; align-items: center; justify-content: center; padding: 8px 12px; border-radius: var(--radius-md); border: 1px solid var(--border-subtle); background: var(--bg-elevated); color: var(--text-primary); text-decoration: none; font-size: var(--font-sm); cursor: pointer; }
      .fs-btn-primary { background: var(--accent); border-color: var(--accent); color: var(--bg-primary); }
      .fs-btn-primary:hover:not(:disabled) { background: var(--accent-hover); }
      .fs-btn:disabled { opacity: 0.6; cursor: not-allowed; }
      @media (max-width: 640px) {
        .fs-card { grid-template-columns: auto 1fr; }
        .fs-actions { grid-column: 1 / -1; justify-content: flex-end; }
      }
    `,
  ],
})
export class FirstStepsPageComponent implements OnInit {
  protected readonly i18n = inject(I18nService);
  private readonly api = inject(FirstStepsApiClient);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);
  protected readonly summary = signal<FirstStepsSummaryDto | null>(null);
  protected readonly busyStepId = signal<string | null>(null);

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.actionError.set(null);
    this.api.getSummary().subscribe({
      next: (data) => {
        this.summary.set(data);
        this.loading.set(false);
      },
      error: () => {
        this.error.set(this.i18n.t('firstSteps.error'));
        this.loading.set(false);
      },
    });
  }

  protected markDone(step: OnboardingStepDto): void {
    if (step.isAutoTracked || step.completed || this.busyStepId() !== null) {
      return;
    }

    this.actionError.set(null);
    this.busyStepId.set(step.id);
    this.api.acknowledge(step.id).subscribe({
      next: (updated) => {
        this.summary.set(updated);
        this.busyStepId.set(null);
      },
      error: () => {
        this.actionError.set(this.i18n.t('firstSteps.actionError'));
        this.busyStepId.set(null);
      },
    });
  }
}
