import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { SkeletonComponent } from '../../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { AcademyFacade } from '../../academy.facade';
import { AcademyContentService } from '../../i18n/academy-content.service';

@Component({
  selector: 'app-academy-courses-view',
  standalone: true,
  imports: [SkeletonComponent, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 class="academy__section-title">{{ mine() ? t('academy.courses.myTitle') : t('academy.courses.title') }}</h2>
    <p class="academy__muted" style="margin-bottom: var(--space-4)">
      {{ mine() ? t('academy.courses.mySubtitle') : t('academy.courses.subtitle') }}
    </p>

    @switch (facade.coursesState().status) {
      @case ('loading') {
        <div class="academy__course-list" aria-busy="true">
          <app-skeleton height="260px" radius="16px" />
          <app-skeleton height="260px" radius="16px" />
        </div>
      }
      @case ('error') {
        <app-state-message tone="error" [title]="t('academy.error.title')" [message]="t('academy.error.message')" [actionLabel]="t('academy.error.retry')" (action)="facade.loadCourses()" />
      }
      @default {
        @if (courses.length > 0) {
          <div class="academy__course-list">
            @for (course of courses; track course.id) {
              <div class="academy__course-card">
                <div class="academy__cover" aria-hidden="true">{{ course.title.slice(0, 1) }}</div>
                <div class="academy__course-body">
                  <div>
                    @if (course.isCompleted) {
                      <span class="academy__badge academy__badge--success">{{ t('academy.courses.completedTag') }}</span>
                    }
                    <h3 class="academy__title">{{ course.title }}</h3>
                    <p class="academy__muted">{{ course.description }}</p>
                  </div>
                  <p class="academy__small">
                    {{ t('academy.courses.lessons', { count: course.lessonCount }) }} ·
                    {{ t('academy.home.progress', { done: course.completedLessons, total: course.lessonCount }) }}
                  </p>
                  <div class="academy__progress" role="progressbar" [attr.aria-valuenow]="course.completedLessons" [attr.aria-valuemin]="0" [attr.aria-valuemax]="course.lessonCount || 1" [attr.aria-label]="course.title">
                    <div class="academy__progress-fill" [style.width.%]="percent(course.completedLessons, course.lessonCount)"></div>
                  </div>
                  <div class="academy__course-actions">
                    <button type="button" class="academy__btn academy__btn--primary" (click)="facade.navigate({ kind: 'course', slug: course.slug })">
                      {{ t('academy.courses.open') }}
                    </button>
                  </div>
                </div>
              </div>
            }
          </div>
        } @else {
          <app-state-message [title]="t('academy.empty.title')" [message]="t('academy.empty.message')" [actionLabel]="mine() ? t('academy.nav.courses') : ''" (action)="facade.navigate({ kind: 'courses' })" />
        }
      }
    }
  `,
})
export class AcademyCoursesViewComponent {
  readonly mine = input(false);

  protected readonly facade = inject(AcademyFacade);
  protected readonly content = inject(AcademyContentService);

  protected t = (key: Parameters<AcademyContentService['t']>[0], params?: Record<string, string | number>) =>
    this.content.t(key, params);

  protected get courses() {
    const all = this.facade.coursesState().data ?? [];
    return this.mine() ? all.filter((course) => course.completedLessons > 0 || course.isCompleted) : all;
  }

  protected percent(done: number, total: number): number {
    return total > 0 ? Math.min(100, Math.round((done / total) * 100)) : 0;
  }
}
