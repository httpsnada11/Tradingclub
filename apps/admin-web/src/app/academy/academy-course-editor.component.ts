import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, HostListener, OnInit, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AcademyAdminFacade } from './academy-admin.facade';
import {
  AcademyLevel,
  AdminAcademyCourseDetail,
  AdminAcademyLesson,
  UpsertCourseRequest,
  UpsertLessonRequest,
  ValidationErrors,
} from './academy.types';

interface CourseForm {
  slug: string;
  titleEn: string;
  titleEs: string;
  descriptionEn: string;
  descriptionEs: string;
  coverObjectKey: string;
  level: AcademyLevel;
  sortOrder: number;
  isPublished: boolean;
}

interface LessonForm {
  titleEn: string;
  titleEs: string;
  descriptionEn: string;
  descriptionEs: string;
  durationSeconds: number;
  sortOrder: number;
  isPublished: boolean;
}

const emptyCourse = (): CourseForm => ({
  slug: '',
  titleEn: '',
  titleEs: '',
  descriptionEn: '',
  descriptionEs: '',
  coverObjectKey: '',
  level: 'beginner',
  sortOrder: 0,
  isPublished: false,
});

const emptyLesson = (sortOrder = 0): LessonForm => ({
  titleEn: '',
  titleEs: '',
  descriptionEn: '',
  descriptionEs: '',
  durationSeconds: 0,
  sortOrder,
  isPublished: false,
});

@Component({
  selector: 'app-admin-academy-course-editor',
  standalone: true,
  imports: [FormsModule, RouterLink],
  providers: [AcademyAdminFacade],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="academy-admin">
      <div class="academy-admin__head">
        <div>
          <p class="muted"><a routerLink="/academy">← Academy courses</a></p>
          <h1>{{ isNew() ? 'New course' : 'Course editor' }}</h1>
          <p class="subtitle">Manage course details, lessons and videos.</p>
        </div>
        @if (!isNew()) {
          <div class="academy-admin__actions">
            <button type="button" class="academy-admin__btn" (click)="togglePublished()" [disabled]="facade.saving()">
              {{ form.isPublished ? 'Unpublish' : 'Publish' }}
            </button>
            <button type="button" class="academy-admin__btn academy-admin__btn--danger" (click)="deleteCourse()" [disabled]="facade.saving()">Delete course</button>
          </div>
        }
      </div>

      @if (facade.error()) {
        <div class="academy-admin__alert" role="alert">{{ facade.error() }}</div>
      }

      @switch (facade.courseState().status) {
        @case ('loading') {
          <div class="card" role="status" aria-live="polite">Loading course...</div>
        }
        @case ('error') {
          <div class="card academy-admin__stack" role="alert">
            <p>{{ facade.courseState().error }}</p>
            <button type="button" class="academy-admin__btn" (click)="reload()">Retry</button>
          </div>
        }
        @default {
          <form class="card academy-admin__form" (ngSubmit)="saveCourse()" novalidate>
            <h2>Course details</h2>
            <div class="academy-admin__grid">
              <label class="academy-admin__field">
                <span>Slug</span>
                <input name="slug" [(ngModel)]="form.slug" (ngModelChange)="dirty = true" [attr.aria-invalid]="!!fieldError('slug')" />
                @if (fieldError('slug'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
              </label>
              <label class="academy-admin__field">
                <span>Level</span>
                <select name="level" [(ngModel)]="form.level" (ngModelChange)="dirty = true">
                  <option value="beginner">Beginner</option>
                  <option value="intermediate">Intermediate</option>
                  <option value="advanced">Advanced</option>
                </select>
              </label>
              <label class="academy-admin__field">
                <span>Sort order</span>
                <input type="number" name="sortOrder" [(ngModel)]="form.sortOrder" (ngModelChange)="dirty = true" min="0" />
                @if (fieldError('sortOrder'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
              </label>
              <label class="academy-admin__field academy-admin__field--wide">
                <span>Cover image URL or object key</span>
                <input name="cover" [(ngModel)]="form.coverObjectKey" (ngModelChange)="dirty = true" />
                <small class="muted">Cover upload is not supported yet; paste a URL or storage object key.</small>
              </label>
              <label class="academy-admin__field">
                <span>Title (EN)</span>
                <input name="titleEn" [(ngModel)]="form.titleEn" (ngModelChange)="dirty = true" [attr.aria-invalid]="!!fieldError('titleEn')" />
                @if (fieldError('titleEn'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
              </label>
              <label class="academy-admin__field">
                <span>Title (ES)</span>
                <input name="titleEs" [(ngModel)]="form.titleEs" (ngModelChange)="dirty = true" />
              </label>
              <label class="academy-admin__field academy-admin__field--wide">
                <span>Description (EN)</span>
                <textarea name="descriptionEn" rows="3" [(ngModel)]="form.descriptionEn" (ngModelChange)="dirty = true"></textarea>
              </label>
              <label class="academy-admin__field academy-admin__field--wide">
                <span>Description (ES)</span>
                <textarea name="descriptionEs" rows="3" [(ngModel)]="form.descriptionEs" (ngModelChange)="dirty = true"></textarea>
              </label>
              <label class="academy-admin__check">
                <input type="checkbox" name="published" [(ngModel)]="form.isPublished" (ngModelChange)="dirty = true" />
                <span>Published</span>
              </label>
            </div>
            <div class="academy-admin__actions">
              <button type="submit" class="academy-admin__btn academy-admin__btn--primary" [disabled]="facade.saving()">
                {{ facade.saving() ? 'Saving...' : 'Save course' }}
              </button>
            </div>
          </form>

          @if (!isNew()) {
            <section class="academy-admin__section">
              <div class="academy-admin__section-head">
                <h2>Lessons</h2>
                <button type="button" class="academy-admin__btn" (click)="startAddLesson()">Add lesson</button>
              </div>

              @if (lessonFormOpen()) {
                <form class="card academy-admin__form" (ngSubmit)="saveLesson()" novalidate>
                  <h3>{{ editingLessonId() ? 'Edit lesson' : 'New lesson' }}</h3>
                  <div class="academy-admin__grid">
                    <label class="academy-admin__field">
                      <span>Title (EN)</span>
                      <input name="lessonTitleEn" [(ngModel)]="lessonForm.titleEn" [attr.aria-invalid]="!!lessonError('titleEn')" />
                      @if (lessonError('titleEn'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
                    </label>
                    <label class="academy-admin__field">
                      <span>Title (ES)</span>
                      <input name="lessonTitleEs" [(ngModel)]="lessonForm.titleEs" />
                    </label>
                    <label class="academy-admin__field academy-admin__field--wide">
                      <span>Description (EN)</span>
                      <textarea name="lessonDescriptionEn" rows="2" [(ngModel)]="lessonForm.descriptionEn"></textarea>
                    </label>
                    <label class="academy-admin__field academy-admin__field--wide">
                      <span>Description (ES)</span>
                      <textarea name="lessonDescriptionEs" rows="2" [(ngModel)]="lessonForm.descriptionEs"></textarea>
                    </label>
                    <label class="academy-admin__field">
                      <span>Duration (seconds)</span>
                      <input type="number" name="duration" min="0" [(ngModel)]="lessonForm.durationSeconds" />
                      @if (lessonError('durationSeconds'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
                    </label>
                    <label class="academy-admin__field">
                      <span>Sort order</span>
                      <input type="number" name="lessonSortOrder" min="0" [(ngModel)]="lessonForm.sortOrder" />
                      @if (lessonError('sortOrder'); as error) { <small class="academy-admin__field-error">{{ error }}</small> }
                    </label>
                    <label class="academy-admin__check">
                      <input type="checkbox" name="lessonPublished" [(ngModel)]="lessonForm.isPublished" />
                      <span>Published</span>
                    </label>
                  </div>
                  <div class="academy-admin__actions">
                    <button type="submit" class="academy-admin__btn academy-admin__btn--primary">Save lesson</button>
                    <button type="button" class="academy-admin__btn" (click)="lessonFormOpen.set(false)">Cancel</button>
                  </div>
                </form>
              }

              @if (lessons().length === 0) {
                <div class="card">No lessons yet.</div>
              } @else {
                <div class="academy-admin__lesson-list">
                  @for (lesson of lessons(); track lesson.id; let index = $index) {
                    <article class="card academy-admin__lesson">
                      <div class="academy-admin__lesson-main">
                        <div class="academy-admin__lesson-title">
                          <strong>{{ lesson.titleEn }}</strong>
                          <span class="badge" [class.badge-success]="lesson.videoStatus === 'attached'">
                            {{ lesson.videoStatus === 'attached' ? 'Video attached' : 'No video' }}
                          </span>
                          <span class="badge" [class.badge-success]="lesson.isPublished" [class.badge-warning]="!lesson.isPublished">
                            {{ lesson.isPublished ? 'Published' : 'Draft' }}
                          </span>
                        </div>
                        <p class="muted">{{ lesson.durationSeconds }}s · order {{ lesson.sortOrder }}</p>

                        <div class="academy-admin__video">
                          <div class="academy-admin__video-row">
                            <label class="academy-admin__btn academy-admin__btn--small">
                              {{ uploadOf(lesson.id).status === 'attached' ? 'Replace video' : 'Choose video' }}
                              <input class="academy-admin__sr" type="file" accept="video/mp4,video/webm" (change)="onVideoSelected(lesson.id, $event)" />
                            </label>
                            @if (uploadOf(lesson.id).status === 'uploading') {
                              <button type="button" class="academy-admin__btn academy-admin__btn--small" (click)="facade.cancelUpload(lesson.id)">Cancel</button>
                            }
                            @if (uploadOf(lesson.id).status === 'error') {
                              <button type="button" class="academy-admin__btn academy-admin__btn--small" (click)="facade.retryUpload(lesson.id)">Retry</button>
                            }
                            @if (lesson.videoStatus === 'attached') {
                              <button type="button" class="academy-admin__btn academy-admin__btn--small academy-admin__btn--danger" (click)="removeVideo(lesson)">Remove</button>
                            }
                          </div>
                          @if (uploadOf(lesson.id).status !== 'none') {
                            <div class="academy-admin__upload" role="status" aria-live="polite">
                              <span>{{ uploadLabel(lesson.id) }}</span>
                              @if (uploadOf(lesson.id).status === 'uploading') {
                                <progress [value]="uploadOf(lesson.id).progress" max="100">{{ uploadOf(lesson.id).progress }}%</progress>
                              }
                              @if (uploadOf(lesson.id).error) { <span class="academy-admin__field-error">{{ uploadOf(lesson.id).error }}</span> }
                            </div>
                          }
                        </div>
                      </div>
                      <div class="academy-admin__actions">
                        <button type="button" class="academy-admin__btn academy-admin__btn--small" (click)="moveLesson(lesson.id, -1)" [disabled]="index === 0" aria-label="Move lesson up">↑</button>
                        <button type="button" class="academy-admin__btn academy-admin__btn--small" (click)="moveLesson(lesson.id, 1)" [disabled]="index === lessons().length - 1" aria-label="Move lesson down">↓</button>
                        <button type="button" class="academy-admin__btn academy-admin__btn--small" (click)="startEditLesson(lesson)">Edit</button>
                        <a class="academy-admin__btn academy-admin__btn--small" [routerLink]="['/academy/quizzes/new']" [queryParams]="{ lessonId: lesson.id }">Add quiz</a>
                        <button type="button" class="academy-admin__btn academy-admin__btn--small academy-admin__btn--danger" (click)="deleteLesson(lesson)">Delete</button>
                      </div>
                    </article>
                  }
                </div>
              }
            </section>

            <section class="academy-admin__section">
              <h2>Quizzes</h2>
              <div class="academy-admin__actions">
                <a class="academy-admin__btn" [routerLink]="['/academy/quizzes/new']" [queryParams]="{ courseId: courseId() }">Add course quiz</a>
              </div>
              @if (quizzes().length === 0) {
                <div class="card">No quizzes yet.</div>
              } @else {
                <div class="academy-admin__lesson-list">
                  @for (quiz of quizzes(); track quiz.id) {
                    <div class="card academy-admin__quiz-row">
                      <div>
                        <strong>{{ quiz.titleEn }}</strong>
                        <p class="muted">{{ quiz.questionCount }} question(s) · pass {{ quiz.passPercent }}% · {{ quiz.isPublished ? 'Published' : 'Draft' }}</p>
                      </div>
                      <a class="academy-admin__btn academy-admin__btn--small" [routerLink]="['/academy/quizzes', quiz.id]">Edit quiz</a>
                    </div>
                  }
                </div>
              }
            </section>
          }
        }
      }
    </div>
  `,
  styles: [
    `
      .academy-admin { display: flex; flex-direction: column; gap: 1rem; }
      .academy-admin__head, .academy-admin__section-head, .academy-admin__lesson, .academy-admin__quiz-row { display: flex; flex-wrap: wrap; align-items: flex-start; justify-content: space-between; gap: 1rem; }
      .academy-admin__head h1 { margin: 0; }
      .academy-admin__form { display: flex; flex-direction: column; gap: 1rem; }
      .academy-admin__grid { display: grid; grid-template-columns: 1fr; gap: 1rem; }
      .academy-admin__field { display: flex; flex-direction: column; gap: 0.35rem; min-width: 0; }
      .academy-admin__field input, .academy-admin__field select, .academy-admin__field textarea { width: 100%; padding: 0.55rem 0.65rem; border: 1px solid var(--border-subtle); border-radius: 0.45rem; background: var(--bg-surface); color: var(--text-primary); font: inherit; box-sizing: border-box; }
      .academy-admin__field input[aria-invalid='true'], .academy-admin__field textarea[aria-invalid='true'] { border-color: var(--danger); }
      .academy-admin__field-error { color: var(--danger); }
      .academy-admin__check { display: inline-flex; align-items: center; gap: 0.5rem; min-height: 2.5rem; }
      .academy-admin__actions { display: flex; flex-wrap: wrap; gap: 0.5rem; }
      .academy-admin__btn { display: inline-flex; align-items: center; justify-content: center; min-height: 2.5rem; padding: 0.45rem 0.85rem; border: 1px solid var(--border-subtle); border-radius: 0.5rem; background: var(--bg-surface); color: var(--text-primary); font: inherit; text-decoration: none; cursor: pointer; }
      .academy-admin__btn--primary { border-color: var(--accent); background: color-mix(in srgb, var(--accent) 16%, var(--bg-surface)); font-weight: 600; }
      .academy-admin__btn--small { min-height: 2rem; padding: 0.25rem 0.6rem; font-size: 0.85rem; }
      .academy-admin__btn--danger { border-color: var(--danger); color: var(--danger); }
      .academy-admin__alert { padding: 0.75rem 1rem; border: 1px solid var(--danger); border-radius: 0.5rem; color: var(--danger); background: color-mix(in srgb, var(--danger) 10%, transparent); }
      .academy-admin__section { display: flex; flex-direction: column; gap: 0.75rem; }
      .academy-admin__lesson-list { display: flex; flex-direction: column; gap: 0.75rem; }
      .academy-admin__lesson-main { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 0.5rem; }
      .academy-admin__lesson-title, .academy-admin__video-row, .academy-admin__upload { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
      .academy-admin__video { display: flex; flex-direction: column; gap: 0.4rem; }
      .academy-admin__upload progress { width: min(260px, 100%); }
      .academy-admin__sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
      .badge-success { color: var(--success); background: color-mix(in srgb, var(--success) 14%, transparent); }
      .badge-warning { color: var(--warning); background: color-mix(in srgb, var(--warning) 14%, transparent); }
      @media (min-width: 720px) { .academy-admin__grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } .academy-admin__field--wide { grid-column: 1 / -1; } }
    `,
  ],
})
export class AcademyCourseEditorComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly facade = inject(AcademyAdminFacade);

  protected form: CourseForm = emptyCourse();
  protected lessonForm: LessonForm = emptyLesson();
  protected errors: ValidationErrors = {};
  protected lessonErrors: ValidationErrors = {};
  protected dirty = false;
  protected readonly courseId = signal('new');
  protected readonly isNew = signal(true);
  protected readonly lessonFormOpen = signal(false);
  protected readonly editingLessonId = signal<string | null>(null);
  private loadedCourseId: string | null = null;

  constructor() {
    effect(() => {
      const course = this.facade.courseState().data;
      if (course && course.id !== this.loadedCourseId) {
        this.loadedCourseId = course.id;
        this.applyCourse(course);
      }
    });
    effect(() => {
      const lessonId = this.editingLessonId();
      if (!lessonId || this.facade.uploadState(lessonId).status !== 'attached') return;
      const lesson = this.facade.courseState().data?.lessons.find((item) => item.id === lessonId);
      if (lesson) this.lessonForm.durationSeconds = lesson.durationSeconds;
    });
  }

  ngOnInit(): void {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params: ParamMap) => {
      const id = params.get('id') ?? 'new';
      this.courseId.set(id);
      this.isNew.set(id === 'new');
      this.loadedCourseId = null;
      this.errors = {};
      this.dirty = false;
      if (id === 'new') this.form = emptyCourse();
      else this.facade.loadCourse(id);
    });
  }

  @HostListener('window:beforeunload', ['$event'])
  beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) {
      event.preventDefault();
      event.returnValue = true;
    }
  }

  hasUnsavedChanges(): boolean {
    return this.dirty || this.lessonFormOpen();
  }

  protected lessons(): AdminAcademyLesson[] {
    return [...(this.facade.courseState().data?.lessons ?? [])].sort((a, b) => a.sortOrder - b.sortOrder);
  }

  protected quizzes() {
    return [...(this.facade.courseState().data?.quizzes ?? [])].sort((a, b) => a.titleEn.localeCompare(b.titleEn));
  }

  protected uploadOf(lessonId: string) {
    return this.facade.uploadState(lessonId);
  }

  protected uploadLabel(lessonId: string): string {
    const upload = this.uploadOf(lessonId);
    if (upload.status === 'uploading') return `Uploading ${upload.progress}%`;
    if (upload.status === 'processing') return 'Processing video...';
    if (upload.status === 'attached') return 'Video attached';
    if (upload.status === 'error') return 'Upload failed';
    return '';
  }

  protected fieldError(field: string): string | null {
    return this.errors[field] ?? null;
  }

  protected lessonError(field: string): string | null {
    return this.lessonErrors[field] ?? null;
  }

  reload(): void {
    if (this.courseId() !== 'new') this.facade.loadCourse(this.courseId());
  }

  async saveCourse(): Promise<void> {
    const body: UpsertCourseRequest = {
      slug: this.form.slug,
      titleEn: this.form.titleEn,
      titleEs: this.form.titleEs,
      descriptionEn: this.form.descriptionEn,
      descriptionEs: this.form.descriptionEs,
      coverObjectKey: this.form.coverObjectKey || null,
      level: this.form.level,
      sortOrder: Number(this.form.sortOrder),
      isPublished: this.form.isPublished,
    };
    this.errors = this.facade.validateCourse(body);
    if (Object.keys(this.errors).length > 0) return;
    const id = await this.facade.saveCourse(this.isNew() ? null : this.courseId(), body);
    if (!id) return;
    this.dirty = false;
    if (this.isNew()) {
      await this.router.navigate(['/academy/courses', id], { replaceUrl: true });
    } else {
      this.facade.loadCourse(id);
    }
  }

  async togglePublished(): Promise<void> {
    if (this.form.isPublished && !window.confirm('Unpublish this course? Learners will no longer see it.')) return;
    this.form.isPublished = !this.form.isPublished;
    await this.saveCourse();
  }

  async deleteCourse(): Promise<void> {
    if (!window.confirm('Delete this course? This cannot be undone if learners have no activity.')) return;
    if (await this.facade.deleteCourse(this.courseId())) {
      this.dirty = false;
      await this.router.navigateByUrl('/academy');
    }
  }

  startAddLesson(): void {
    this.editingLessonId.set(null);
    this.lessonForm = emptyLesson((this.lessons().at(-1)?.sortOrder ?? 0) + 1);
    this.lessonErrors = {};
    this.lessonFormOpen.set(true);
  }

  startEditLesson(lesson: AdminAcademyLesson): void {
    this.editingLessonId.set(lesson.id);
    this.lessonForm = {
      titleEn: lesson.titleEn,
      titleEs: lesson.titleEs,
      descriptionEn: lesson.descriptionEn,
      descriptionEs: lesson.descriptionEs,
      durationSeconds: lesson.durationSeconds,
      sortOrder: lesson.sortOrder,
      isPublished: lesson.isPublished,
    };
    this.lessonErrors = {};
    this.lessonFormOpen.set(true);
  }

  async saveLesson(): Promise<void> {
    const body: UpsertLessonRequest = { ...this.lessonForm, durationSeconds: Number(this.lessonForm.durationSeconds), sortOrder: Number(this.lessonForm.sortOrder) };
    this.lessonErrors = this.facade.validateLesson(body);
    if (Object.keys(this.lessonErrors).length > 0) return;
    if (await this.facade.saveLesson(this.courseId(), this.editingLessonId(), body)) {
      this.lessonFormOpen.set(false);
    }
  }

  async deleteLesson(lesson: AdminAcademyLesson): Promise<void> {
    if (!window.confirm(`Delete lesson "${lesson.titleEn}"?`)) return;
    await this.facade.deleteLesson(this.courseId(), lesson.id);
  }

  moveLesson(lessonId: string, direction: -1 | 1): void {
    this.facade.moveLesson(lessonId, direction);
  }

  onVideoSelected(lessonId: string, event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (file) this.facade.uploadVideo(lessonId, file);
    (event.target as HTMLInputElement).value = '';
  }

  removeVideo(lesson: AdminAcademyLesson): void {
    if (window.confirm('Remove the attached video from this lesson?')) this.facade.removeVideo(lesson.id);
  }

  private applyCourse(course: AdminAcademyCourseDetail): void {
    this.form = {
      slug: course.slug,
      titleEn: course.titleEn,
      titleEs: course.titleEs,
      descriptionEn: course.descriptionEn,
      descriptionEs: course.descriptionEs,
      coverObjectKey: course.coverObjectKey ?? '',
      level: course.level,
      sortOrder: course.sortOrder,
      isPublished: course.isPublished,
    };
    this.dirty = false;
  }
}
