import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { AcademyFacade } from '../academy.facade';
import { AcademyContentService } from '../i18n/academy-content.service';
import { AcademyCertificateViewComponent } from '../components/certificate-view/certificate-view.component';
import { AcademyCourseViewComponent } from '../components/course-view/course-view.component';
import { AcademyCoursesViewComponent } from '../components/courses-view/courses-view.component';
import { AcademyHomeViewComponent } from '../components/home-view/home-view.component';
import { AcademyLessonPlayerComponent } from '../components/lesson-player/lesson-player.component';
import { AcademyMyCoursesViewComponent } from '../components/my-courses-view/my-courses-view.component';
import { AcademyQuizViewComponent } from '../components/quiz-view/quiz-view.component';
import { ContentLanguage } from '../types/academy.types';

@Component({
  selector: 'app-academy-page',
  standalone: true,
  imports: [
    AcademyHomeViewComponent,
    AcademyCoursesViewComponent,
    AcademyMyCoursesViewComponent,
    AcademyCourseViewComponent,
    AcademyLessonPlayerComponent,
    AcademyQuizViewComponent,
    AcademyCertificateViewComponent,
  ],
  providers: [AcademyContentService, AcademyFacade],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="academy">
      <header class="academy__header">
        <div class="academy__header-actions">
          @if (facade.canGoBack()) {
            <button type="button" class="academy__btn" [attr.aria-label]="t('academy.nav.back')" (click)="facade.back()">
              ← {{ t('academy.nav.back') }}
            </button>
          }
          <h1 class="academy__heading">{{ t('academy.title') }}</h1>
        </div>
        <div class="academy__lang" role="group" [attr.aria-label]="t('academy.lang.aria')">
          <button
            type="button"
            class="academy__lang-btn"
            [class.is-active]="facade.language() === 'en'"
            [attr.aria-pressed]="facade.language() === 'en'"
            (click)="facade.setLanguage('en')"
          >EN</button>
          <button
            type="button"
            class="academy__lang-btn"
            [class.is-active]="facade.language() === 'es'"
            [attr.aria-pressed]="facade.language() === 'es'"
            (click)="facade.setLanguage('es')"
          >ES</button>
        </div>
      </header>

      <nav class="academy__tabs" aria-label="{{ t('academy.title') }}">
        <button type="button" class="academy__tab" [class.is-active]="isTopTab('home')" (click)="facade.navigate({ kind: 'home' })">
          {{ t('academy.nav.home') }}
        </button>
        <button type="button" class="academy__tab" [class.is-active]="isTopTab('courses')" (click)="facade.navigate({ kind: 'courses' })">
          {{ t('academy.nav.courses') }}
        </button>
        <button type="button" class="academy__tab" [class.is-active]="isTopTab('my-courses')" (click)="facade.navigate({ kind: 'my-courses' })">
          {{ t('academy.nav.myCourses') }}
        </button>
      </nav>

      @switch (view().kind) {
        @case ('home') {
          <app-academy-home-view />
        }
        @case ('courses') {
          <app-academy-courses-view />
        }
        @case ('my-courses') {
          <app-academy-my-courses-view />
        }
        @case ('course') {
          <app-academy-course-view [slug]="courseSlug()" />
        }
        @case ('lesson') {
          <app-academy-lesson-player [lessonId]="lessonId()" [courseSlug]="contextSlug()" />
        }
        @case ('quiz') {
          <app-academy-quiz-view [quizId]="quizId()" [courseSlug]="contextSlug()" />
        }
        @case ('certificate') {
          <app-academy-certificate-view [code]="certificateCode()" />
        }
      }
    </main>
  `,
})
export class AcademyPageComponent {
  protected readonly facade = inject(AcademyFacade);
  protected readonly content = inject(AcademyContentService);

  protected readonly view = this.facade.view;
  protected readonly courseSlug = computed(() => {
    const current = this.view();
    return current.kind === 'course' ? current.slug : '';
  });
  protected readonly lessonId = computed(() => {
    const current = this.view();
    return current.kind === 'lesson' ? current.lessonId : '';
  });
  protected readonly quizId = computed(() => {
    const current = this.view();
    return current.kind === 'quiz' ? current.quizId : '';
  });
  protected readonly certificateCode = computed(() => {
    const current = this.view();
    return current.kind === 'certificate' ? current.code : '';
  });
  protected readonly contextSlug = computed(() => {
    const current = this.view();
    if (current.kind === 'lesson' || current.kind === 'quiz') {
      return current.courseSlug ?? '';
    }
    return '';
  });

  constructor() {
    this.facade.init();
  }

  protected t = (key: Parameters<AcademyContentService['t']>[0], params?: Record<string, string | number>) =>
    this.content.t(key, params);

  protected isTopTab(kind: 'home' | 'courses' | 'my-courses'): boolean {
    return this.view().kind === kind;
  }

  protected setLanguage(language: ContentLanguage): void {
    this.facade.setLanguage(language);
  }
}
