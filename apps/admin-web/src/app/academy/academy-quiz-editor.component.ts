import { ChangeDetectionStrategy, Component, DestroyRef, HostListener, OnInit, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AcademyQuizFacade } from './academy-quiz.facade';
import {
  AcademyQuestionOption,
  AdminAcademyQuestion,
  AdminAcademyQuizDetail,
  UpsertQuestionRequest,
  UpsertQuizRequest,
  ValidationErrors,
} from './academy.types';

interface QuizForm {
  titleEn: string;
  titleEs: string;
  passPercent: number;
  isPublished: boolean;
  courseId: string | null;
  lessonId: string | null;
}

interface QuestionForm {
  textEn: string;
  textEs: string;
  options: AcademyQuestionOption[];
  correctOptionIndex: number;
  explanationEn: string;
  explanationEs: string;
  sortOrder: number;
}

const emptyQuestion = (sortOrder = 0): QuestionForm => ({
  textEn: '',
  textEs: '',
  options: [
    { en: '', es: '' },
    { en: '', es: '' },
  ],
  correctOptionIndex: 0,
  explanationEn: '',
  explanationEs: '',
  sortOrder,
});

@Component({
  selector: 'app-admin-academy-quiz-editor',
  standalone: true,
  imports: [FormsModule, RouterLink],
  providers: [AcademyQuizFacade],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="academy-admin">
      <div class="academy-admin__head">
        <div>
          <p class="muted"><a routerLink="/academy">← Academy courses</a></p>
          <h1>{{ isNew() ? 'New quiz' : 'Quiz editor' }}</h1>
          <p class="subtitle">Create questions and choose the correct answer for each one.</p>
        </div>
      </div>

      @if (facade.error()) {
        <div class="academy-admin__alert" role="alert">{{ facade.error() }}</div>
      }

      @if (!isNew() && facade.quizState().status === 'loading') {
        <div class="card" role="status" aria-live="polite">Loading quiz...</div>
      }
      @if (!isNew() && facade.quizState().status === 'error') {
        <div class="card academy-admin__form" role="alert">
          <p>{{ facade.quizState().error }}</p>
          <button type="button" class="academy-admin__btn" (click)="facade.loadQuiz(quizId())">Retry</button>
        </div>
      }

      <form class="card academy-admin__form" (ngSubmit)="saveQuiz()" novalidate>
        <h2>Quiz details</h2>
        <div class="academy-admin__grid">
          <label class="academy-admin__field">
            <span>Title (EN)</span>
            <input name="quizTitleEn" [(ngModel)]="form.titleEn" [attr.aria-invalid]="!!fieldError('titleEn')" />
            @if (fieldError('titleEn'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
          </label>
          <label class="academy-admin__field">
            <span>Title (ES)</span>
            <input name="quizTitleEs" [(ngModel)]="form.titleEs" />
          </label>
          <label class="academy-admin__field">
            <span>Pass percent</span>
            <input type="number" name="passPercent" min="1" max="100" [(ngModel)]="form.passPercent" />
            @if (fieldError('passPercent'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
          </label>
          <label class="academy-admin__check">
            <input type="checkbox" name="quizPublished" [(ngModel)]="form.isPublished" />
            <span>Published</span>
          </label>
          <p class="muted academy-admin__wide">
            Scope: {{ form.lessonId ? 'Lesson ' + form.lessonId : form.courseId ? 'Course ' + form.courseId : 'Not selected' }}
          </p>
          @if (fieldError('scope'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
        </div>
        <div class="academy-admin__actions">
          <button type="submit" class="academy-admin__btn academy-admin__btn--primary" [disabled]="facade.saving()">
            {{ facade.saving() ? 'Saving...' : 'Save quiz' }}
          </button>
        </div>
      </form>

      @if (!isNew()) {
        <section class="academy-admin__section">
          <div class="academy-admin__section-head">
            <h2>Questions</h2>
            <button type="button" class="academy-admin__btn" (click)="startAddQuestion()">Add question</button>
          </div>

          @if (questionFormOpen()) {
            <form class="card academy-admin__form" (ngSubmit)="saveQuestion()" novalidate>
              <h3>{{ editingQuestionId() ? 'Edit question' : 'New question' }}</h3>
              <div class="academy-admin__grid">
                <label class="academy-admin__field academy-admin__wide">
                  <span>Question (EN)</span>
                  <textarea name="questionTextEn" rows="2" [(ngModel)]="questionForm.textEn" [attr.aria-invalid]="!!questionError('textEn')"></textarea>
                  @if (questionError('textEn'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
                </label>
                <label class="academy-admin__field academy-admin__wide">
                  <span>Question (ES)</span>
                  <textarea name="questionTextEs" rows="2" [(ngModel)]="questionForm.textEs"></textarea>
                </label>

                <div class="academy-admin__wide academy-admin__options">
                  <span class="academy-admin__label">Options</span>
                  @for (option of questionForm.options; track $index; let i = $index) {
                    <div class="academy-admin__option-row">
                      <span class="badge">{{ i + 1 }}</span>
                      <input [name]="'optionEn' + i" placeholder="English" [(ngModel)]="questionForm.options[i].en" />
                      <input [name]="'optionEs' + i" placeholder="Spanish" [(ngModel)]="questionForm.options[i].es" />
                      <button type="button" class="academy-admin__btn academy-admin__btn--small academy-admin__btn--danger" (click)="removeOption(i)" [disabled]="questionForm.options.length <= 2">Remove</button>
                    </div>
                  }
                  <button type="button" class="academy-admin__btn academy-admin__btn--small" (click)="addOption()">Add option</button>
                  @if (questionError('options'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
                  @if (questionError('optionsEn'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
                </div>

                <label class="academy-admin__field">
                  <span>Correct answer</span>
                  <select name="correctOption" [(ngModel)]="questionForm.correctOptionIndex">
                    @for (option of questionForm.options; track $index; let i = $index) {
                      <option [ngValue]="i">Option {{ i + 1 }}{{ option.en ? ': ' + option.en : '' }}</option>
                    }
                  </select>
                  @if (questionError('correctOptionIndex'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
                </label>
                <label class="academy-admin__field">
                  <span>Sort order</span>
                  <input type="number" name="questionSortOrder" min="0" [(ngModel)]="questionForm.sortOrder" />
                </label>
                <label class="academy-admin__field">
                  <span>Explanation (EN)</span>
                  <textarea name="explanationEn" rows="2" [(ngModel)]="questionForm.explanationEn"></textarea>
                </label>
                <label class="academy-admin__field">
                  <span>Explanation (ES)</span>
                  <textarea name="explanationEs" rows="2" [(ngModel)]="questionForm.explanationEs"></textarea>
                </label>
              </div>
              <div class="academy-admin__actions">
                <button type="submit" class="academy-admin__btn academy-admin__btn--primary">Save question</button>
                <button type="button" class="academy-admin__btn" (click)="questionFormOpen.set(false)">Cancel</button>
              </div>
            </form>
          }

          @if (questions().length === 0) {
            <div class="card">No questions yet.</div>
          } @else {
            <div class="academy-admin__lesson-list">
              @for (question of questions(); track question.id; let index = $index) {
                <article class="card academy-admin__question">
                  <div>
                    <strong>{{ question.sortOrder }}. {{ question.textEn }}</strong>
                    <p class="muted">{{ optionSummary(question) }} · correct: option {{ question.correctOptionIndex + 1 }}</p>
                  </div>
                  <div class="academy-admin__actions">
                    <button type="button" class="academy-admin__btn academy-admin__btn--small" (click)="moveQuestion(question.id, -1)" [disabled]="index === 0" aria-label="Move question up">↑</button>
                    <button type="button" class="academy-admin__btn academy-admin__btn--small" (click)="moveQuestion(question.id, 1)" [disabled]="index === questions().length - 1" aria-label="Move question down">↓</button>
                    <button type="button" class="academy-admin__btn academy-admin__btn--small" (click)="startEditQuestion(question)">Edit</button>
                    <button type="button" class="academy-admin__btn academy-admin__btn--small academy-admin__btn--danger" (click)="deleteQuestion(question)">Delete</button>
                  </div>
                </article>
              }
            </div>
          }
        </section>
      }
    </div>
  `,
  styles: [
    `
      .academy-admin { display: flex; flex-direction: column; gap: 1rem; }
      .academy-admin__head h1 { margin: 0; }
      .academy-admin__form { display: flex; flex-direction: column; gap: 1rem; }
      .academy-admin__grid { display: grid; grid-template-columns: 1fr; gap: 1rem; }
      .academy-admin__field { display: flex; flex-direction: column; gap: 0.35rem; min-width: 0; }
      .academy-admin__field input, .academy-admin__field select, .academy-admin__field textarea, .academy-admin__option-row input { width: 100%; padding: 0.55rem 0.65rem; border: 1px solid var(--border-subtle); border-radius: 0.45rem; background: var(--bg-surface); color: var(--text-primary); font: inherit; box-sizing: border-box; }
      .academy-admin__field input[aria-invalid='true'], .academy-admin__field textarea[aria-invalid='true'] { border-color: var(--danger); }
      .academy-admin__field-error { color: var(--danger); }
      .academy-admin__check { display: inline-flex; align-items: center; gap: 0.5rem; min-height: 2.5rem; }
      .academy-admin__actions, .academy-admin__section-head, .academy-admin__question, .academy-admin__option-row { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.5rem; }
      .academy-admin__btn { display: inline-flex; align-items: center; justify-content: center; min-height: 2.5rem; padding: 0.45rem 0.85rem; border: 1px solid var(--border-subtle); border-radius: 0.5rem; background: var(--bg-surface); color: var(--text-primary); font: inherit; text-decoration: none; cursor: pointer; }
      .academy-admin__btn--primary { border-color: var(--accent); background: color-mix(in srgb, var(--accent) 16%, var(--bg-surface)); font-weight: 600; }
      .academy-admin__btn--small { min-height: 2rem; padding: 0.25rem 0.6rem; font-size: 0.85rem; }
      .academy-admin__btn--danger { border-color: var(--danger); color: var(--danger); }
      .academy-admin__alert { padding: 0.75rem 1rem; border: 1px solid var(--danger); border-radius: 0.5rem; color: var(--danger); background: color-mix(in srgb, var(--danger) 10%, transparent); }
      .academy-admin__section { display: flex; flex-direction: column; gap: 0.75rem; }
      .academy-admin__lesson-list { display: flex; flex-direction: column; gap: 0.75rem; }
      .academy-admin__options { display: flex; flex-direction: column; gap: 0.5rem; }
      .academy-admin__option-row { justify-content: flex-start; }
      .academy-admin__option-row input { flex: 1 1 220px; }
      .academy-admin__label { font-weight: 600; }
      @media (min-width: 720px) { .academy-admin__grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } .academy-admin__wide { grid-column: 1 / -1; } }
    `,
  ],
})
export class AcademyQuizEditorComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly facade = inject(AcademyQuizFacade);

  protected form: QuizForm = { titleEn: '', titleEs: '', passPercent: 70, isPublished: false, courseId: null, lessonId: null };
  protected questionForm: QuestionForm = emptyQuestion();
  protected errors: ValidationErrors = {};
  protected questionErrors: ValidationErrors = {};
  protected readonly quizId = signal('new');
  protected readonly isNew = signal(true);
  protected readonly questionFormOpen = signal(false);
  protected readonly editingQuestionId = signal<string | null>(null);
  private loadedQuizId: string | null = null;
  private savedFormJson = JSON.stringify(this.form);

  constructor() {
    effect(() => {
      const quiz = this.facade.quizState().data;
      if (quiz && quiz.id !== this.loadedQuizId) {
        this.loadedQuizId = quiz.id;
        this.applyQuiz(quiz);
      }
    });
  }

  ngOnInit(): void {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params: ParamMap) => {
      const id = params.get('id') ?? 'new';
      this.quizId.set(id);
      this.isNew.set(id === 'new');
      this.loadedQuizId = null;
      this.errors = {};
      if (id === 'new') {
        this.form = {
          titleEn: '',
          titleEs: '',
          passPercent: 70,
          isPublished: false,
          courseId: this.route.snapshot.queryParamMap.get('courseId'),
          lessonId: this.route.snapshot.queryParamMap.get('lessonId'),
        };
        this.savedFormJson = JSON.stringify(this.form);
      } else {
        this.facade.loadQuiz(id);
      }
    });
  }

  @HostListener('window:beforeunload', ['$event'])
  beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  hasUnsavedChanges(): boolean {
    return JSON.stringify(this.form) !== this.savedFormJson || this.questionFormOpen();
  }

  protected questions(): AdminAcademyQuestion[] {
    return [...(this.facade.quizState().data?.questions ?? [])].sort((a, b) => a.sortOrder - b.sortOrder);
  }

  protected fieldError(field: string): string | null {
    return this.errors[field] ?? null;
  }

  protected questionError(field: string): string | null {
    return this.questionErrors[field] ?? null;
  }

  protected optionSummary(question: AdminAcademyQuestion): string {
    const options = this.facade.normalizeOptions(question.options);
    return options.map((option) => option.en || option.es).join(' / ');
  }

  async saveQuiz(): Promise<void> {
    const body: UpsertQuizRequest = {
      titleEn: this.form.titleEn,
      titleEs: this.form.titleEs,
      passPercent: Number(this.form.passPercent),
      isPublished: this.form.isPublished,
      courseId: this.form.courseId,
      lessonId: this.form.lessonId,
    };
    this.errors = this.facade.validateQuiz(body);
    if (Object.keys(this.errors).length > 0) return;
    const saved = JSON.parse(this.savedFormJson) as QuizForm;
    if (saved.isPublished && !this.form.isPublished && !window.confirm('Unpublish this quiz? Learners will no longer see it.')) return;
    const id = await this.facade.saveQuizMeta(this.isNew() ? null : this.quizId(), body);
    if (!id) return;
    this.savedFormJson = JSON.stringify(this.form);
    if (this.isNew()) await this.router.navigate(['/academy/quizzes', id], { replaceUrl: true });
    else this.facade.loadQuiz(id);
  }

  startAddQuestion(): void {
    this.editingQuestionId.set(null);
    this.questionForm = emptyQuestion((this.questions().at(-1)?.sortOrder ?? 0) + 1);
    this.questionErrors = {};
    this.questionFormOpen.set(true);
  }

  startEditQuestion(question: AdminAcademyQuestion): void {
    this.editingQuestionId.set(question.id);
    this.questionForm = {
      textEn: question.textEn,
      textEs: question.textEs,
      options: this.facade.normalizeOptions(question.options).map((option) => ({ ...option })),
      correctOptionIndex: question.correctOptionIndex,
      explanationEn: question.explanationEn ?? '',
      explanationEs: question.explanationEs ?? '',
      sortOrder: question.sortOrder,
    };
    if (this.questionForm.options.length < 2) this.questionForm.options = [{ en: '', es: '' }, { en: '', es: '' }];
    this.questionErrors = {};
    this.questionFormOpen.set(true);
  }

  async saveQuestion(): Promise<void> {
    const body: UpsertQuestionRequest = {
      textEn: this.questionForm.textEn,
      textEs: this.questionForm.textEs,
      options: this.questionForm.options.map((option) => ({ en: option.en.trim(), es: option.es.trim() })),
      correctOptionIndex: Number(this.questionForm.correctOptionIndex),
      explanationEn: this.questionForm.explanationEn || null,
      explanationEs: this.questionForm.explanationEs || null,
      sortOrder: Number(this.questionForm.sortOrder),
    };
    this.questionErrors = this.facade.validateQuestion(body);
    if (Object.keys(this.questionErrors).length > 0) return;
    if (await this.facade.saveQuestion(this.quizId(), this.editingQuestionId(), body)) {
      this.questionFormOpen.set(false);
    }
  }

  addOption(): void {
    this.questionForm.options.push({ en: '', es: '' });
  }

  removeOption(index: number): void {
    if (this.questionForm.options.length <= 2) return;
    this.questionForm.options.splice(index, 1);
    if (this.questionForm.correctOptionIndex >= this.questionForm.options.length) {
      this.questionForm.correctOptionIndex = this.questionForm.options.length - 1;
    }
  }

  moveQuestion(questionId: string, direction: -1 | 1): void {
    this.facade.moveQuestion(this.quizId(), questionId, direction);
  }

  async deleteQuestion(question: AdminAcademyQuestion): Promise<void> {
    if (!window.confirm(`Delete question "${question.textEn}"?`)) return;
    await this.facade.deleteQuestion(this.quizId(), question.id);
  }

  private applyQuiz(quiz: AdminAcademyQuizDetail): void {
    this.form = {
      titleEn: quiz.titleEn,
      titleEs: quiz.titleEs,
      passPercent: quiz.passPercent,
      isPublished: quiz.isPublished,
      courseId: quiz.courseId,
      lessonId: quiz.lessonId,
    };
    this.savedFormJson = JSON.stringify(this.form);
  }
}
