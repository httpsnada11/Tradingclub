import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AcademyApiClient } from '../../api/academy-api.client';
import { CertificateDetail, ContentLanguage } from '../../types/academy.types';

type VerifyStatus = 'loading' | 'ready' | 'not-found' | 'error';

const COPY = {
  en: {
    title: 'Certificate verification',
    loading: 'Checking certificate…',
    error: 'We could not verify this certificate right now.',
    retry: 'Retry',
    notFound: 'Certificate not found',
    notFoundHint: 'Check the code and try again.',
    course: 'Course',
    issued: 'Issued on',
    learner: 'Learner',
    back: 'Back to Tradingclub',
  },
  es: {
    title: 'Verificación de certificado',
    loading: 'Comprobando certificado…',
    error: 'No pudimos verificar este certificado ahora mismo.',
    retry: 'Reintentar',
    notFound: 'Certificado no encontrado',
    notFoundHint: 'Revisa el código e inténtalo de nuevo.',
    course: 'Curso',
    issued: 'Emitido el',
    learner: 'Estudiante',
    back: 'Volver a Tradingclub',
  },
} as const;

@Component({
  selector: 'app-academy-certificate-verify',
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="verify">
      <article class="verify__card">
        <header class="verify__head">
          <p class="verify__brand">TRADINGCLUB</p>
          <div class="verify__lang" role="group" aria-label="Language">
            <button type="button" [class.is-active]="language() === 'en'" [attr.aria-pressed]="language() === 'en'" (click)="setLanguage('en')">EN</button>
            <button type="button" [class.is-active]="language() === 'es'" [attr.aria-pressed]="language() === 'es'" (click)="setLanguage('es')">ES</button>
          </div>
        </header>
        <h1>{{ copy().title }}</h1>

        @switch (status()) {
          @case ('loading') {
            <p role="status" aria-live="polite">{{ copy().loading }}</p>
          }
          @case ('ready') {
            @if (certificate(); as cert) {
              <dl class="verify__details">
                <div><dt>{{ copy().course }}</dt><dd>{{ cert.courseTitle }}</dd></div>
                <div><dt>{{ copy().issued }}</dt><dd>{{ cert.issuedAtUtc.slice(0, 10) }}</dd></div>
                <div><dt>{{ copy().learner }}</dt><dd>{{ cert.initials }}</dd></div>
              </dl>
            }
          }
          @case ('not-found') {
            <h2>{{ copy().notFound }}</h2>
            <p class="verify__muted">{{ copy().notFoundHint }}</p>
          }
          @default {
            <p role="alert">{{ copy().error }}</p>
            <button type="button" class="verify__btn" (click)="load(code())">{{ copy().retry }}</button>
          }
        }

        <a class="verify__back" routerLink="/login">{{ copy().back }}</a>
      </article>
    </main>
  `,
  styles: [
    `
      .verify {
        min-height: 100vh;
        display: flex;
        align-items: center;
        justify-content: center;
        padding: var(--space-5, 1.25rem);
        background: var(--bg-primary);
        color: var(--text-primary);
      }
      .verify__card {
        width: min(560px, 100%);
        display: flex;
        flex-direction: column;
        gap: 1rem;
        padding: clamp(1.25rem, 4vw, 2.5rem);
        border: 1px solid var(--border-subtle);
        border-radius: var(--radius-lg, 1rem);
        background: var(--bg-surface);
        box-shadow: 0 20px 60px color-mix(in srgb, var(--text-primary) 8%, transparent);
      }
      .verify__head {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 1rem;
      }
      .verify__brand {
        margin: 0;
        color: var(--accent);
        font-weight: 700;
        letter-spacing: 0.08em;
      }
      .verify__lang {
        display: inline-flex;
        border: 1px solid var(--border-subtle);
        border-radius: 999px;
        overflow: hidden;
      }
      .verify__lang button {
        min-width: 42px;
        min-height: 34px;
        border: 0;
        background: transparent;
        color: var(--text-secondary);
        font: inherit;
        cursor: pointer;
      }
      .verify__lang button.is-active {
        background: color-mix(in srgb, var(--accent) 16%, var(--bg-elevated));
        color: var(--text-primary);
        font-weight: 600;
      }
      .verify__lang button:focus-visible,
      .verify__btn:focus-visible,
      .verify__back:focus-visible {
        outline: 2px solid var(--accent);
        outline-offset: 2px;
      }
      h1 {
        margin: 0;
        font-size: 1.5rem;
        line-height: 1.2;
      }
      h2 {
        margin: 0;
      }
      .verify__details {
        display: grid;
        gap: 0.75rem;
        margin: 0;
      }
      .verify__details div {
        display: grid;
        gap: 0.2rem;
        padding: 0.75rem;
        border: 1px solid var(--border-subtle);
        border-radius: var(--radius-md, 0.75rem);
        background: var(--bg-elevated);
      }
      .verify__details dt {
        color: var(--text-muted);
        font-size: 0.8rem;
        text-transform: uppercase;
        letter-spacing: 0.04em;
      }
      .verify__details dd {
        margin: 0;
        font-weight: 600;
      }
      .verify__muted {
        color: var(--text-secondary);
      }
      .verify__btn {
        align-self: flex-start;
        min-height: 44px;
        padding: 0.5rem 1rem;
        border: 1px solid var(--accent);
        border-radius: 0.5rem;
        background: color-mix(in srgb, var(--accent) 16%, var(--bg-surface));
        color: var(--text-primary);
        font: inherit;
        cursor: pointer;
      }
      .verify__back {
        color: var(--text-secondary);
        font-size: 0.9rem;
      }
    `,
  ],
})
export class AcademyCertificateVerifyComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(AcademyApiClient);

  protected readonly language = signal<ContentLanguage>('en');
  protected readonly status = signal<VerifyStatus>('loading');
  protected readonly certificate = signal<CertificateDetail | null>(null);
  protected readonly code = signal('');

  ngOnInit(): void {
    this.route.paramMap.subscribe((params) => {
      const code = params.get('code') ?? '';
      this.code.set(code);
      this.load(code);
    });
  }

  protected copy() {
    return COPY[this.language()];
  }

  protected setLanguage(language: ContentLanguage): void {
    this.language.set(language);
  }

  protected load(code: string): void {
    if (!code) {
      this.status.set('not-found');
      return;
    }
    this.status.set('loading');
    this.api.getCertificateByCode(code).subscribe({
      next: (certificate) => {
        this.certificate.set(certificate);
        this.status.set('ready');
      },
      error: (error: HttpErrorResponse) => {
        this.certificate.set(null);
        this.status.set(error.status === 404 ? 'not-found' : 'error');
      },
    });
  }
}
