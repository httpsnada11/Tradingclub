import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { SkeletonComponent } from '../../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { AcademyFacade } from '../../academy.facade';
import { AcademyContentService } from '../../i18n/academy-content.service';
import { AcademyCourseSummary } from '../../types/academy.types';

@Component({
  selector: 'app-academy-my-courses-view',
  standalone: true,
  imports: [SkeletonComponent, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="academy__section" aria-labelledby="academy-my-courses-title">
      <h2 id="academy-my-courses-title" class="academy__section-title">{{ t('academy.courses.myTitle') }}</h2>
      <p class="academy__muted academy__section-lead">{{ t('academy.courses.mySubtitle') }}</p>

      @switch (facade.myCoursesState().status) {
        @case ('loading') {
          <div class="academy__course-list" aria-busy="true">
            <app-skeleton height="200px" radius="16px" />
            <app-skeleton height="280px" radius="16px" />
            <app-skeleton height="280px" radius="16px" />
          </div>
        }
        @case ('error') {
          <app-state-message
            tone="error"
            [title]="t('academy.error.title')"
            [message]="t('academy.error.message')"
            [actionLabel]="t('academy.error.retry')"
            (action)="facade.loadMyCourses()"
          />
        }
        @default {
          @if (continueTarget(); as target) {
            <article class="academy__card academy__pickup">
              <div class="academy__pickup-head">
                <span class="academy__pickup-cover" aria-hidden="true">{{ target.title.slice(0, 1) }}</span>
                <div class="academy__pickup-body">
                  <p class="academy__eyebrow">{{ t('academy.myCourses.pickupTitle') }}</p>
                  <h3 class="academy__title">{{ target.title }}</h3>
                  @if (target.nextLesson; as next) {
                    <p class="academy__muted">{{ t('academy.myCourses.nextLesson', { title: next.title }) }}</p>
                  }
                  <span
                    class="academy__progress"
                    role="progressbar"
                    [attr.aria-valuenow]="target.progressPercent"
                    [attr.aria-valuemin]="0"
                    [attr.aria-valuemax]="100"
                    [attr.aria-label]="target.title"
                  >
                    <span class="academy__progress-fill" [style.width.%]="target.progressPercent"></span>
                  </span>
                </div>
              </div>
              <button type="button" class="academy__btn academy__btn--primary" (click)="openCourse(target)">
                {{ t('academy.home.continue') }}
              </button>
            </article>
          }

          @if (facade.inProgressCourses().length > 0) {
            <h3 class="academy__section-title academy__subsection-title">
              {{ t('academy.myCourses.inProgress', { count: facade.inProgressCourses().length }) }}
            </h3>
            <div class="academy__course-list">
              @for (course of facade.inProgressCourses(); track course.id) {
                <article class="academy__course-card">
                  <span class="academy__cover" aria-hidden="true">{{ course.title.slice(0, 1) }}</span>
                  <div class="academy__course-body">
                    <span class="academy__badge">{{ levelLabel(course.level) }}</span>
                    <h3 class="academy__title">{{ course.title }}</h3>
                    @if (course.nextLesson; as next) {
                      <p class="academy__muted">{{ t('academy.myCourses.nextLesson', { title: next.title }) }}</p>
                    }
                    <span class="academy__progress-label academy__small">
                      {{ t('academy.home.progress', { done: course.completedLessons, total: course.lessonCount }) }}
                    </span>
                    <span
                      class="academy__progress"
                      role="progressbar"
                      [attr.aria-valuenow]="course.progressPercent"
                      [attr.aria-valuemin]="0"
                      [attr.aria-valuemax]="100"
                      [attr.aria-label]="course.title"
                    >
                      <span class="academy__progress-fill" [style.width.%]="course.progressPercent"></span>
                    </span>
                    <div class="academy__course-actions">
                      <button type="button" class="academy__btn academy__btn--primary" (click)="openCourse(course)">
                        {{ course.progressPercent > 0 ? t('academy.home.continue') : t('academy.myCourses.start') }}
                      </button>
                    </div>
                  </div>
                </article>
              }
            </div>
          }

          @if (!continueTarget() && facade.inProgressCourses().length === 0) {
            <app-state-message
              [title]="t('academy.myCourses.emptyTitle')"
              [message]="t('academy.myCourses.emptyMessage')"
              [actionLabel]="t('academy.myCourses.browseCourses')"
              (action)="facade.navigate({ kind: 'courses' })"
            />
          }
        }
      }
    </section>
  `,
})
export class AcademyMyCoursesViewComponent {
  protected readonly facade = inject(AcademyFacade);
  protected readonly content = inject(AcademyContentService);

  protected t = (key: Parameters<AcademyContentService['t']>[0], params?: Record<string, string | number>) =>
    this.content.t(key, params);

  protected continueTarget(): AcademyCourseSummary | null {
    return this.facade.continueTarget();
  }

  protected levelLabel(level: AcademyCourseSummary['level']): string {
    switch (level) {
      case 'intermediate':
        return this.t('academy.courses.level.intermediate');
      case 'advanced':
        return this.t('academy.courses.level.advanced');
      default:
        return this.t('academy.courses.level.beginner');
    }
  }

  protected openCourse(course: AcademyCourseSummary): void {
    if (course.nextLesson) {
      this.facade.navigate({ kind: 'lesson', lessonId: course.nextLesson.id, courseSlug: course.slug });
      return;
    }
    this.facade.navigate({ kind: 'course', slug: course.slug });
  }
}
