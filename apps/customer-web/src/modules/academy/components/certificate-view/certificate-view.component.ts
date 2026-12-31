import { ChangeDetectionStrategy, Component, effect, inject, input, untracked } from '@angular/core';
import { SkeletonComponent } from '../../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { AcademyFacade } from '../../academy.facade';
import { AcademyContentService } from '../../i18n/academy-content.service';

@Component({
  selector: 'app-academy-certificate-view',
  standalone: true,
  imports: [SkeletonComponent, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (facade.certificateState().status) {
      @case ('loading') {
        <div class="academy__skeleton-stack" aria-busy="true">
          <app-skeleton height="360px" radius="16px" />
        </div>
      }
      @case ('error') {
        <app-state-message tone="error" [title]="t('academy.error.title')" [message]="t('academy.error.message')" [actionLabel]="t('academy.error.retry')" (action)="reload()" />
      }
      @default {
        @if (facade.certificateState().data; as cert) {
          <div class="academy__certificate">
            <div class="academy__certificate-frame">
              <p class="academy__eyebrow">{{ t('academy.certificate.title') }}</p>
              <h2 class="academy__certificate-title">{{ cert.courseTitle || t('academy.certificate.title') }}</h2>
              <p class="academy__muted">{{ t('academy.certificate.awardedTo') }} {{ cert.initials }}</p>
              <p class="academy__muted">{{ t('academy.certificate.verifyNote') }}</p>
              <p class="academy__certificate-code">{{ code() }}</p>
              <p class="academy__small" style="margin-top: var(--space-3)">
                {{ t('academy.certificate.issued') }} {{ cert.issuedAtUtc.slice(0, 10) }}
              </p>
            </div>
          </div>
          <div style="display: flex; flex-wrap: wrap; justify-content: center; gap: var(--space-2); margin-top: var(--space-4)">
            <button type="button" class="academy__btn academy__btn--primary" (click)="facade.downloadCertificatePdf(code())" [disabled]="facade.pdfLoadingCode() === code()">
              {{ facade.pdfLoadingCode() === code() ? t('academy.certificate.downloading') : t('academy.certificate.downloadPdf') }}
            </button>
            <button type="button" class="academy__btn" (click)="print()">{{ t('academy.home.viewCertificate') }}</button>
            <button type="button" class="academy__btn" (click)="back()">{{ t('academy.nav.back') }}</button>
          </div>
          @if (facade.pdfError()) {
            <div class="academy__notice academy__section" role="alert">
              <p class="academy__muted">{{ t('academy.certificate.downloadError') }}</p>
              <button type="button" class="academy__btn" (click)="facade.downloadCertificatePdf(code())">{{ t('academy.error.retry') }}</button>
            </div>
          }
        }
      }
    }
  `,
})
export class AcademyCertificateViewComponent {
  readonly code = input.required<string>();

  protected readonly facade = inject(AcademyFacade);
  protected readonly content = inject(AcademyContentService);

  constructor() {
    effect(() => {
      const code = this.code();
      untracked(() => this.facade.loadCertificate(code));
    });
  }

  protected t = (key: Parameters<AcademyContentService['t']>[0], params?: Record<string, string | number>) =>
    this.content.t(key, params);

  protected reload(): void {
    this.facade.loadCertificate(this.code());
  }

  protected print(): void {
    window.print();
  }

  protected back(): void {
    this.facade.back();
  }
}
