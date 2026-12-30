import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { I18nService } from '../../../shared/i18n/i18n.service';
import { FirstStepsApiClient, FirstStepsSummaryDto } from '../api/first-steps-api.client';
import { firstStepsTranslations } from '../i18n/first-steps.translations';
import { FirstStepsPageComponent } from './first-steps-page.component';

describe('FirstStepsPageComponent', () => {
  const sampleSummary: FirstStepsSummaryDto = {
    completedCount: 1,
    totalCount: 2,
    progressPercent: 50,
    steps: [
      {
        id: 'verify_email',
        order: 1,
        title: 'Verify your email address',
        description: 'Confirm your email.',
        route: '/dashboard',
        isAutoTracked: true,
        completed: true,
        completedAtUtc: '2026-12-29T00:00:00Z',
      },
      {
        id: 'review_calendar',
        order: 2,
        title: 'Check today economic calendar',
        description: 'Review high-impact releases.',
        route: '/calendar',
        isAutoTracked: false,
        completed: false,
        completedAtUtc: null,
      },
    ],
  };

  let apiSpy: jasmine.SpyObj<FirstStepsApiClient>;

  beforeEach(async () => {
    apiSpy = jasmine.createSpyObj<FirstStepsApiClient>('FirstStepsApiClient', ['getSummary', 'acknowledge']);

    await TestBed.configureTestingModule({
      imports: [FirstStepsPageComponent],
      providers: [
        provideRouter([]),
        { provide: FirstStepsApiClient, useValue: apiSpy },
      ],
    }).compileComponents();

    TestBed.inject(I18nService).register(firstStepsTranslations);
  });

  it('renders live onboarding progress and steps from API', () => {
    apiSpy.getSummary.and.returnValue(of(sampleSummary));

    const fixture = TestBed.createComponent(FirstStepsPageComponent);
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('1 / 2');
    expect(text).toContain('50%');
    expect(text).toContain('Verify your email address');
    expect(text).toContain('Check today economic calendar');
    expect(text).toContain('Auto-tracked');
    expect(text).toContain('Mark done');
  });

  it('acknowledges a manual step and updates progress percentage', () => {
    apiSpy.getSummary.and.returnValue(of(sampleSummary));
    apiSpy.acknowledge.and.returnValue(
      of({
        completedCount: 2,
        totalCount: 2,
        progressPercent: 100,
        steps: sampleSummary.steps.map((s) => ({ ...s, completed: true })),
      }),
    );

    const fixture = TestBed.createComponent(FirstStepsPageComponent);
    fixture.detectChanges();

    const markBtn = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button')).find(
      (btn) => btn.textContent?.includes('Mark done'),
    );
    expect(markBtn).toBeDefined();
    markBtn!.click();
    fixture.detectChanges();

    expect(apiSpy.acknowledge).toHaveBeenCalledWith('review_calendar');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('2 / 2');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('100%');
  });

  it('shows error state and retries cleanly when loading fails', () => {
    apiSpy.getSummary.and.returnValue(throwError(() => new Error('network error')));

    const fixture = TestBed.createComponent(FirstStepsPageComponent);
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Could not load your onboarding progress.');

    apiSpy.getSummary.and.returnValue(of(sampleSummary));
    const retryBtn = el.querySelector('button');
    retryBtn?.click();
    fixture.detectChanges();

    expect(apiSpy.getSummary).toHaveBeenCalledTimes(2);
    expect(el.textContent).toContain('1 / 2');
  });

  it('keeps checklist visible and shows inline alert when acknowledging fails', () => {
    apiSpy.getSummary.and.returnValue(of(sampleSummary));
    apiSpy.acknowledge.and.returnValue(throwError(() => new Error('ack failed')));

    const fixture = TestBed.createComponent(FirstStepsPageComponent);
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const markBtn = Array.from(el.querySelectorAll('button')).find((btn) =>
      btn.textContent?.includes('Mark done'),
    );
    markBtn!.click();
    fixture.detectChanges();

    expect(el.querySelector('[role="alert"]')?.textContent).toContain(
      'Could not save that step. Please try again.',
    );
    expect(el.textContent).toContain('Check today economic calendar');
  });
});
