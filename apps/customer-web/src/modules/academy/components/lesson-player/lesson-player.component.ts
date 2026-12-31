import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  HostListener,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { SkeletonComponent } from '../../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { AcademyFacade } from '../../academy.facade';
import { AcademyContentService } from '../../i18n/academy-content.service';

const REPORT_THROTTLE_MS = 10000;
const URL_REFRESH_WINDOW_MS = 45000;

@Component({
  selector: 'app-academy-lesson-player',
  standalone: true,
  imports: [SkeletonComponent, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (facade.lessonState().status) {
      @case ('loading') {
        <div class="academy__skeleton-stack" aria-busy="true">
          <app-skeleton height="320px" radius="16px" />
          <app-skeleton height="80px" radius="12px" />
        </div>
      }
      @case ('error') {
        <app-state-message tone="error" [title]="t('academy.error.title')" [message]="t('academy.error.message')" [actionLabel]="t('academy.error.retry')" (action)="reload()" />
      }
      @default {
        @if (facade.lessonState().data; as lesson) {
          <div class="academy__player-layout">
            <div class="academy__player-main">
              @if (showNoVideoPanel(lesson.videoAvailable)) {
                <div class="academy__video-panel" data-testid="no-video-state">
                  <h2 class="academy__video-panel-title">{{ t('academy.player.videoComingSoon') }}</h2>
                  <p class="academy__muted">{{ t('academy.player.videoComingSoonHint') }}</p>
                  @if (!lesson.isCompleted) {
                    <button type="button" class="academy__btn academy__btn--primary" (click)="markComplete(lesson.id)">
                      {{ t('academy.player.markComplete') }}
                    </button>
                  }
                </div>
              } @else if (facade.videoState().status === 'unavailable') {
                <div class="academy__video-panel academy__video-panel--error" role="alert">
                  <h2 class="academy__video-panel-title">{{ t('academy.player.unavailableTitle') }}</h2>
                  <p class="academy__muted">{{ t('academy.player.unavailableMessage') }}</p>
                  <button type="button" class="academy__btn" (click)="retryVideo(lesson.id)">{{ t('academy.player.retry') }}</button>
                </div>
              } @else if (facade.videoState().status !== 'ready' || !facade.videoState().url) {
                <div class="academy__video-panel" aria-busy="true">
                  <p class="academy__video-panel-title">{{ t('academy.player.loading') }}</p>
                  <app-skeleton height="12px" width="60%" />
                </div>
              } @else {
                <video
                  #player
                  class="academy__video"
                  [src]="facade.videoState().url"
                  controls
                  playsinline
                  preload="metadata"
                  [attr.aria-label]="t('academy.player.videoAria')"
                  (loadedmetadata)="onLoadedMetadata(lesson.id)"
                  (timeupdate)="onTimeUpdate(lesson.id)"
                  (pause)="onPause(lesson.id)"
                  (ended)="onEnded(lesson.id)"
                  (error)="onVideoError(lesson.id)"
                ></video>
              }

              <div class="academy__card">
                <div class="academy__continue-top">
                  <div class="academy__continue-body">
                    <p class="academy__eyebrow">{{ t('academy.player.lessonList') }}</p>
                    <h2 class="academy__title">{{ lesson.title }}</h2>
                    @if (lesson.description) {
                      <p class="academy__muted">{{ lesson.description }}</p>
                    }
                    @if (lesson.isCompleted) {
                      <span class="academy__badge academy__badge--success">{{ t('academy.player.completed') }}</span>
                    }
                    @if (facade.progressError()) {
                      <p class="academy__notice" role="alert">{{ facade.progressError() }}</p>
                    } @else if (showSavedNotice()) {
                      <p class="academy__small">{{ t('academy.player.progressSaved') }}</p>
                    }
                  </div>
                </div>
                <div class="academy__player-nav" style="margin-top: var(--space-3)">
                  <button type="button" class="academy__btn" [disabled]="!previousLesson()" (click)="openLesson(previousLesson()!.id)">
                    {{ t('academy.player.previous') }}
                  </button>
                  <button type="button" class="academy__btn" [disabled]="!nextLesson()" (click)="openLesson(nextLesson()!.id)">
                    {{ t('academy.player.next') }}
                  </button>
                </div>
              </div>
            </div>

            <aside class="academy__card academy__sidebar" [attr.aria-label]="t('academy.player.lessonList')">
              <h3 class="academy__section-title">{{ t('academy.player.lessonList') }}</h3>
              <ol class="academy__lessons">
                @for (item of courseLessons(); track item.id; let index = $index) {
                  <li>
                    <button
                      type="button"
                      class="academy__lesson-btn"
                      [disabled]="!facade.isLessonAvailable(currentCourse(), index) && item.id !== lesson.id"
                      [attr.aria-current]="item.id === lesson.id ? 'true' : null"
                      (click)="openLesson(item.id)"
                    >
                      <span class="academy__lesson-index" [class.is-done]="item.isCompleted">
                        {{ item.isCompleted ? '✓' : index + 1 }}
                      </span>
                      <span class="academy__lesson-body">
                        <span class="academy__title" style="font-size: var(--font-md)">{{ item.title }}</span>
                        <span class="academy__small">{{ durationLabel(item.durationSeconds) }}</span>
                      </span>
                    </button>
                  </li>
                }
              </ol>
            </aside>
          </div>
        }
      }
    }
  `,
})
export class AcademyLessonPlayerComponent {
  readonly lessonId = input.required<string>();
  readonly courseSlug = input<string>();

  protected readonly facade = inject(AcademyFacade);
  protected readonly content = inject(AcademyContentService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly videoEl = viewChild<ElementRef<HTMLVideoElement>>('player');

  private readonly refreshing = signal(false);
  private readonly savedAt = signal<number | null>(null);
  private lastReportAt = 0;
  private lastFailedUrl: string | null = null;
  private pendingResumeSeconds: number | null = null;

  constructor() {
    effect(() => {
      const id = this.lessonId();
      untracked(() => {
        this.lastReportAt = 0;
        this.lastFailedUrl = null;
        this.pendingResumeSeconds = null;
        this.refreshing.set(false);
        this.facade.loadLesson(id);
      });
    });

    this.destroyRef.onDestroy(() => {
      const lessonId = this.lessonId();
      this.facade.flushProgress(lessonId);
    });
  }

  protected t = (key: Parameters<AcademyContentService['t']>[0], params?: Record<string, string | number>) =>
    this.content.t(key, params);

  protected readonly currentCourse = computed(() => {
    const slug = this.courseSlug() ?? this.facade.lessonState().data?.courseSlug;
    const course = this.facade.courseState().data;
    return course && slug && course.slug === slug ? course : null;
  });

  protected readonly courseLessons = computed(() => this.currentCourse()?.lessons ?? []);

  protected readonly previousLesson = computed(() => {
    const lessons = this.courseLessons();
    const index = lessons.findIndex((item) => item.id === this.lessonId());
    return index > 0 ? lessons[index - 1] : null;
  });

  protected readonly nextLesson = computed(() => {
    const lessons = this.courseLessons();
    const index = lessons.findIndex((item) => item.id === this.lessonId());
    return index >= 0 && index < lessons.length - 1 ? lessons[index + 1] : null;
  });

  @HostListener('document:pagehide')
  protected onPageHide(): void {
    this.facade.flushProgress(this.lessonId());
  }

  protected reload(): void {
    this.facade.loadLesson(this.lessonId());
  }

  protected retryVideo(lessonId: string): void {
    this.lastFailedUrl = null;
    this.facade.refreshVideoUrl(lessonId);
  }

  protected showNoVideoPanel(lessonVideoAvailable: boolean): boolean {
    const video = this.facade.videoState();
    return (
      !lessonVideoAvailable ||
      (video.status === 'ready' && video.lessonId === this.lessonId() && video.url === null)
    );
  }

  protected showSavedNotice(): boolean {
    const at = this.savedAt();
    return at !== null && Date.now() - at < 4000;
  }

  protected onLoadedMetadata(lessonId: string): void {
    const el = this.videoEl()?.nativeElement;
    if (!el) {
      return;
    }
    const resumeTo =
      this.pendingResumeSeconds ?? this.facade.lessonState().data?.positionSeconds ?? 0;
    this.pendingResumeSeconds = null;
    if (resumeTo > 0 && resumeTo < el.duration - 1) {
      el.currentTime = resumeTo;
    }
    this.lastReportAt = Date.now();
  }

  protected onTimeUpdate(lessonId: string): void {
    const el = this.videoEl()?.nativeElement;
    if (!el) {
      return;
    }
    const now = Date.now();
    if (now - this.lastReportAt >= REPORT_THROTTLE_MS) {
      this.lastReportAt = now;
      this.facade.reportProgress(lessonId, el.currentTime, { completed: false });
      this.savedAt.set(now);
    }
    const video = this.facade.videoState();
    if (
      !this.refreshing() &&
      video.status === 'ready' &&
      video.url &&
      video.expiresAtMs !== null &&
      video.expiresAtMs <= now + URL_REFRESH_WINDOW_MS
    ) {
      this.refreshing.set(true);
      this.pendingResumeSeconds = el.currentTime;
      this.facade.flushProgress(lessonId);
      this.facade.refreshVideoUrl(lessonId);
      setTimeout(() => this.refreshing.set(false), 3000);
    }
  }

  protected onPause(lessonId: string): void {
    const el = this.videoEl()?.nativeElement;
    if (el && el.currentTime > 0) {
      this.facade.reportProgress(lessonId, el.currentTime, { completed: false });
      this.facade.flushProgress(lessonId);
      this.savedAt.set(Date.now());
    }
  }

  protected onEnded(lessonId: string): void {
    const el = this.videoEl()?.nativeElement;
    this.facade.reportProgress(lessonId, el?.currentTime ?? 0, { completed: true, force: true });
    this.savedAt.set(Date.now());
  }

  protected onVideoError(lessonId: string): void {
    const url = this.facade.videoState().url;
    if (url && url !== this.lastFailedUrl) {
      this.lastFailedUrl = url;
      this.facade.refreshVideoUrl(lessonId);
      return;
    }
    this.facade.markVideoUnavailable(lessonId);
  }

  protected markComplete(lessonId: string): void {
    const position = this.facade.lessonState().data?.positionSeconds ?? 0;
    this.facade.saveProgress(lessonId, { positionSeconds: position, completed: true }, true);
    this.savedAt.set(Date.now());
  }

  protected openLesson(lessonId: string): void {
    const slug = this.courseSlug() ?? this.facade.lessonState().data?.courseSlug;
    this.facade.navigate({ kind: 'lesson', lessonId, ...(slug ? { courseSlug: slug } : {}) });
  }

  protected durationLabel(seconds: number): string {
    if (seconds <= 0) {
      return '';
    }
    if (seconds < 60) {
      return this.t('academy.duration.seconds', { count: seconds });
    }
    return this.t('academy.duration.minutes', { count: Math.max(1, Math.round(seconds / 60)) });
  }
}
