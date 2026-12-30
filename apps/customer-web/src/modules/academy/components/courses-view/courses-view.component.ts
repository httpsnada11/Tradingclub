import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { SkeletonComponent } from '../../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { AcademyFacade } from '../../academy.facade';
import { AcademyContentService } from '../../i18n/academy-content.service';
import { ContentLanguage, CourseFilterLevel } from '../../types/academy.types';

@Component({
  selector: 'app-academy-courses-view',
  standalone: true,
  imports: [SkeletonComponent, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="academy__section" aria-labelledby="academy-courses-title">
      <h2 id="academy-courses-title" class="academy__section-title">{{ t('academy.courses.title') }}</h2>
      <p class="academy__muted academy__section-lead">{{ t('academy.courses.subtitle') }}</p>

      <div class="academy__filters">
        <label class="academy__field">
          <span class="academy__label">{{ t('academy.courses.searchLabel') }}</span>
          <input
            class="academy__input"
            type="search"
            [value]="facade.filters().q"
            [attr.placeholder]="t('academy.courses.searchPlaceholder')"
            [attr.aria-label]="t('academy.courses.searchLabel')"
            (input)="onSearch($event)"
          />
        </label>
        <label class="academy__field academy__field--select">
          <span class="academy__label">{{ t('academy.courses.languageLabel') }}</span>
          <select
            class="academy__select"
            [value]="facade.filters().language"
            [attr.aria-label]="t('academy.courses.languageLabel')"
            (change)="onLanguage($event)"
          >
            <option value="all">{{ t('academy.courses.language.all') }}</option>
            <option value="en">{{ t('academy.language.en') }}</option>
            <option value="es">{{ t('academy.language.es') }}</option>
          </select>
        </label>
      </div>

      <div class="academy__chips" role="group" [attr.aria-label]="t('academy.courses.levelLabel')">
        @for (level of levels; track level) {
          <button
            type="button"
            class="academy__tab"
            [class.is-active]="facade.filters().level === level"
            [attr.aria-pressed]="facade.filters().level === level"
            (click)="facade.setLevel(level)"
          >{{ levelLabel(level) }}</button>
        }
      </div>

      @switch (facade.coursesState().status) {
        @case ('loading') {
          <div class="academy__course-list" aria-busy="true">
            <app-skeleton height="280px" radius="16px" />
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
            (action)="facade.loadCourses(true)"
          />
        }
        @default {
          @if (facade.filteredCourses().length > 0) {
            <p class="academy__small academy__result-count" aria-live="polite">
              {{ t('academy.courses.resultCount', { count: facade.filteredCourses().length }) }}
            </p>
            <div class="academy__course-list">
              @for (course of facade.filteredCourses(); track course.id) {
                <button
                  type="button"
                  class="academy__course-card academy__course-card--interactive"
                  [attr.aria-label]="course.title"
                  (click)="open(course.slug)"
                >
                  <span class="academy__cover" aria-hidden="true">{{ course.title.slice(0, 1) }}</span>
                  <span class="academy__course-body">
                    <span class="academy__course-head">
                      @if (course.isCompleted) {
                        <span class="academy__badge academy__badge--success">{{ t('academy.courses.completedTag') }}</span>
                      } @else {
                        <span class="academy__badge">{{ levelLabel(course.level) }}</span>
                      }
                      <span class="academy__title">{{ course.title }}</span>
                      <span class="academy__muted academy__clamp-2">{{ course.description }}</span>
                    </span>

                    <span class="academy__small">
                      {{ t('academy.courses.lessons', { count: course.lessonCount }) }} ·
                      {{ t('academy.courses.minutes', { count: course.totalDurationMinutes }) }} ·
                      {{ languageCodes(course.availableLanguages) }}
                    </span>

                    @if (course.isCompleted) {
                      <span class="academy__course-done">{{ t('academy.courses.completedTag') }}</span>
                    } @else {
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
                    }
                  </span>
                </button>
              }
            </div>
          } @else if (hasFilters()) {
            <app-state-message
              [title]="t('academy.courses.emptyFiltersTitle')"
              [message]="t('academy.courses.emptyFiltersMessage')"
              [actionLabel]="t('academy.courses.clearFilters')"
              (action)="facade.clearFilters()"
            />
          } @else {
            <app-state-message [title]="t('academy.empty.title')" [message]="t('academy.empty.message')" />
          }
        }
      }
    </section>
  `,
})
export class AcademyCoursesViewComponent {
  protected readonly facade = inject(AcademyFacade);
  protected readonly content = inject(AcademyContentService);

  protected readonly levels: CourseFilterLevel[] = ['all', 'beginner', 'intermediate', 'advanced'];

  protected t = (key: Parameters<AcademyContentService['t']>[0], params?: Record<string, string | number>) =>
    this.content.t(key, params);

  protected levelLabel(level: CourseFilterLevel): string {
    switch (level) {
      case 'beginner':
        return this.t('academy.courses.level.beginner');
      case 'intermediate':
        return this.t('academy.courses.level.intermediate');
      case 'advanced':
        return this.t('academy.courses.level.advanced');
      default:
        return this.t('academy.courses.level.all');
    }
  }

  protected languageCodes(languages: ContentLanguage[]): string {
    return languages.map((language) => language.toUpperCase()).join(' · ');
  }

  protected hasFilters(): boolean {
    const filters = this.facade.filters();
    return filters.q.trim().length > 0 || filters.level !== 'all' || filters.language !== 'all';
  }

  protected onSearch(event: Event): void {
    this.facade.setSearch((event.target as HTMLInputElement).value);
  }

  protected onLanguage(event: Event): void {
    this.facade.setLanguageFilter((event.target as HTMLSelectElement).value as 'all' | ContentLanguage);
  }

  protected open(slug: string): void {
    this.facade.navigate({ kind: 'course', slug });
  }
}
