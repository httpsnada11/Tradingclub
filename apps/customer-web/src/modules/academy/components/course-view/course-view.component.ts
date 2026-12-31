import { ChangeDetectionStrategy, Component, effect, inject, input, untracked } from '@angular/core';
import { SkeletonComponent } from '../../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { AcademyFacade } from '../../academy.facade';
import { AcademyContentService } from '../../i18n/academy-content.service';

@Component({
  selector: 'app-academy-course-view',
  standalone: true,
  imports: [SkeletonComponent, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (facade.courseState().status) {
      @case ('loading') {
        <div class="academy__skeleton-stack" aria-busy="true">
          <app-skeleton height="180px" radius="16px" />
          <app-skeleton height="240px" radius="16px" />
        </div>
      }
      @case ('error') {
        <app-state-message tone="error" [title]="t('academy.error.title')" [message]="t('academy.error.message')" [actionLabel]="t('academy.error.retry')" (action)="reload()" />
      }
      @default {
        @if (facade.courseState().data; as course) {
          <div class="academy__card academy__section">
            <div class="academy__cover" aria-hidden="true">{{ course.title.slice(0, 1) }}</div>
            <h2 class="academy__section-title" style="margin-top: var(--space-3)">{{ course.title }}</h2>
            <p class="academy__muted">{{ course.description }}</p>
            <p class="academy__small">
              {{ t('academy.home.progress', { done: course.completedLessons, total: course.lessonCount }) }}
            </p>
            <div class="academy__progress" role="progressbar" [attr.aria-valuenow]="course.completedLessons" [attr.aria-valuemin]="0" [attr.aria-valuemax]="course.lessonCount || 1" [attr.aria-label]="course.title">
              <div class="academy__progress-fill" [style.width.%]="percent(course.completedLessons, course.lessonCount)"></div>
            </div>
          </div>

          <section class="academy__section">
            <h2 class="academy__section-title">{{ t('academy.course.lessons') }}</h2>
            @if (course.lessons.length > 0) {
              <ol class="academy__lessons">
                @for (lesson of course.lessons; track lesson.id; let index = $index) {
                  <li>
                    <button
                      type="button"
                      class="academy__lesson-btn"
                      [disabled]="!facade.isLessonAvailable(course, index)"
                      (click)="openLesson(lesson.id, course.slug)"
                    >
                      <span class="academy__lesson-index" [class.is-done]="lesson.isCompleted">
                        {{ lesson.isCompleted ? '✓' : index + 1 }}
                      </span>
                      <span class="academy__lesson-body">
                        <span class="academy__title" style="font-size: var(--font-md)">{{ lesson.title }}</span>
                        <span class="academy__small">
                          {{ durationLabel(lesson.durationSeconds) }} ·
                          {{ lesson.isCompleted ? t('academy.course.completed') : facade.isLessonAvailable(course, index) ? t('academy.course.available') : t('academy.course.locked') }}
                        </span>
                      </span>
                    </button>
                  </li>
                }
              </ol>
            } @else {
              <app-state-message [title]="t('academy.empty.title')" [message]="t('academy.empty.message')" />
            }
          </section>

          @if (course.quizzes.length > 0) {
            <section class="academy__section">
              <h2 class="academy__section-title">{{ t('academy.course.quizzes') }}</h2>
              <div class="academy__missions">
                @for (quiz of course.quizzes; track quiz.id) {
                  <div class="academy__mission">
                    <div class="academy__mission-body">
                      <h3 class="academy__title">{{ quiz.title }}</h3>
                      <p class="academy__small">{{ t('academy.course.quizPass', { percent: quiz.passPercent }) }}</p>
                    </div>
                    <button type="button" class="academy__btn academy__btn--primary" (click)="openQuiz(quiz.id, course.slug)">
                      {{ t('academy.course.startQuiz') }}
                    </button>
                  </div>
                }
              </div>
            </section>
          }
        }
      }
    }
  `,
})
export class AcademyCourseViewComponent {
  readonly slug = input.required<string>();

  protected readonly facade = inject(AcademyFacade);
  protected readonly content = inject(AcademyContentService);

  constructor() {
    effect(() => {
      const slug = this.slug();
      untracked(() => this.facade.loadCourse(slug));
    });
  }

  protected t = (key: Parameters<AcademyContentService['t']>[0], params?: Record<string, string | number>) =>
    this.content.t(key, params);

  protected reload(): void {
    this.facade.loadCourse(this.slug());
  }

  protected openLesson(lessonId: string, courseSlug: string): void {
    this.facade.navigate({ kind: 'lesson', lessonId, courseSlug });
  }

  protected openQuiz(quizId: string, courseSlug: string): void {
    this.facade.navigate({ kind: 'quiz', quizId, courseSlug });
  }

  protected percent(done: number, total: number): number {
    return total > 0 ? Math.min(100, Math.round((done / total) * 100)) : 0;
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
