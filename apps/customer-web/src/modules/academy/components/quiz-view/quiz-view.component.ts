import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { SkeletonComponent } from '../../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { AcademyFacade } from '../../academy.facade';
import { AcademyContentService } from '../../i18n/academy-content.service';

@Component({
  selector: 'app-academy-quiz-view',
  standalone: true,
  imports: [SkeletonComponent, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (facade.quizState().status) {
      @case ('loading') {
        <div class="academy__skeleton-stack" aria-busy="true">
          <app-skeleton height="120px" radius="16px" />
          <app-skeleton height="220px" radius="16px" />
        </div>
      }
      @case ('error') {
        <app-state-message tone="error" [title]="t('academy.error.title')" [message]="t('academy.error.message')" [actionLabel]="t('academy.error.retry')" (action)="reload()" />
      }
      @default {
        @if (facade.quizState().data; as quiz) {
          <div class="academy__card academy__section">
            <p class="academy__eyebrow">{{ t('academy.quiz.title') }}</p>
            <h2 class="academy__section-title">{{ quiz.title }}</h2>
            <p class="academy__small">{{ t('academy.quiz.passMark', { percent: quiz.passPercent }) }}</p>
          </div>

          @if (facade.quizResult(); as result) {
            <div class="academy__quiz-result" [class.is-passed]="result.passed" [class.is-failed]="!result.passed" role="status">
              <h3 class="academy__title">
                {{ result.passed ? t('academy.quiz.passed') : t('academy.quiz.failed') }}
              </h3>
              <p class="academy__muted">{{ t('academy.quiz.score', { score: result.scorePercent }) }}</p>
              @if (!result.passed) {
                <p class="academy__small">{{ t('academy.quiz.reviewHint') }}</p>
              }
              <div style="margin-top: var(--space-3); display: flex; flex-wrap: wrap; gap: var(--space-2)">
                <button type="button" class="academy__btn" (click)="retry()">{{ t('academy.quiz.retry') }}</button>
                @if (courseSlug()) {
                  <button type="button" class="academy__btn" (click)="backToCourse()">{{ t('academy.courses.open') }}</button>
                }
              </div>
            </div>

            <section class="academy__section">
              <h3 class="academy__section-title">{{ t('academy.quiz.reviewTitle') }}</h3>
              <ul class="academy__reviews">
                @for (question of quiz.questions; track question.id; let index = $index) {
                  <li class="academy__review">
                    <p class="academy__title" style="font-size: var(--font-md)">
                      {{ t('academy.quiz.question', { current: index + 1, total: quiz.questions.length }) }} · {{ question.text }}
                    </p>
                    <p class="academy__small">
                      {{ answerLabel(answers()[question.id], question) }}
                    </p>
                  </li>
                }
              </ul>
            </section>
          } @else {
            @if (quiz.questions.length > 0) {
              <div class="academy__card">
                @for (question of quiz.questions; track question.id; let index = $index) {
                  <fieldset class="academy__section" style="border: 0; padding: 0; margin-bottom: var(--space-5)">
                    <legend class="academy__section-title">
                      {{ t('academy.quiz.question', { current: index + 1, total: quiz.questions.length }) }}
                    </legend>
                    <p class="academy__title" style="font-size: var(--font-md)">{{ question.text }}</p>
                    <div class="academy__quiz-options">
                      @for (option of question.options; track $index; let optionIndex = $index) {
                        <button
                          type="button"
                          class="academy__choice"
                          [class.is-selected]="answers()[question.id] === optionIndex"
                          [attr.aria-pressed]="answers()[question.id] === optionIndex"
                          (click)="choose(question.id, optionIndex)"
                        >
                          <span>{{ option }}</span>
                        </button>
                      }
                    </div>
                  </fieldset>
                }

                @if (showValidation()) {
                  <p class="academy__notice" role="alert" style="margin-bottom: var(--space-3)">{{ t('academy.quiz.selectAnswer') }}</p>
                }
                @if (facade.quizError()) {
                  <p class="academy__notice" role="alert" style="margin-bottom: var(--space-3)">{{ facade.quizError() }}</p>
                }

                <button
                  type="button"
                  class="academy__btn academy__btn--primary"
                  [disabled]="facade.quizSubmitting() || !allAnswered()"
                  (click)="submit(quiz.id)"
                >
                  {{ facade.quizSubmitting() ? t('academy.quiz.submitting') : t('academy.quiz.submit') }}
                </button>
              </div>
            } @else {
              <app-state-message [title]="t('academy.empty.title')" [message]="t('academy.empty.message')" />
            }
          }
        }
      }
    }
  `,
})
export class AcademyQuizViewComponent {
  readonly quizId = input.required<string>();
  readonly courseSlug = input<string>();

  protected readonly facade = inject(AcademyFacade);
  protected readonly content = inject(AcademyContentService);
  protected readonly answers = signal<Record<string, number>>({});
  protected readonly showValidation = signal(false);

  constructor() {
    effect(() => {
      const id = this.quizId();
      untracked(() => {
        this.answers.set({});
        this.showValidation.set(false);
        this.facade.resetQuizResult();
        this.facade.loadQuiz(id);
      });
    });
  }

  protected t = (key: Parameters<AcademyContentService['t']>[0], params?: Record<string, string | number>) =>
    this.content.t(key, params);

  protected readonly allAnswered = computed(() => {
    const questions = this.facade.quizState().data?.questions ?? [];
    const current = this.answers();
    return questions.length > 0 && questions.every((question) => current[question.id] !== undefined);
  });

  protected reload(): void {
    this.facade.loadQuiz(this.quizId());
  }

  protected choose(questionId: string, optionIndex: number): void {
    this.answers.update((current) => ({ ...current, [questionId]: optionIndex }));
    this.showValidation.set(false);
  }

  protected submit(quizId: string): void {
    if (!this.allAnswered()) {
      this.showValidation.set(true);
      return;
    }
    this.facade.submitQuiz(quizId, this.answers());
  }

  protected retry(): void {
    this.answers.set({});
    this.facade.resetQuizResult();
  }

  protected backToCourse(): void {
    const slug = this.courseSlug();
    if (slug) {
      this.facade.navigate({ kind: 'course', slug });
    }
  }

  protected answerLabel(optionIndex: number | undefined, question: { options: string[] }): string {
    if (optionIndex === undefined || !question.options[optionIndex]) {
      return this.t('academy.quiz.noAnswer');
    }
    return this.t('academy.quiz.yourAnswer', { answer: question.options[optionIndex] });
  }
}
