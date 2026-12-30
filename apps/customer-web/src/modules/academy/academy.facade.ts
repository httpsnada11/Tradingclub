import { DestroyRef, Injectable, WritableSignal, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { AcademyApiClient } from './api/academy-api.client';
import { AcademyContentService } from './i18n/academy-content.service';
import {
  AcademyCertificate,
  AcademyCourseDetail,
  AcademyCourseSummary,
  AcademyHome,
  AcademyLessonDetail,
  AcademyMission,
  AcademyMyCourses,
  AcademyQuizDetail,
  AcademyView,
  CertificateDetail,
  ContentLanguage,
  CourseFilterLevel,
  CourseFilters,
  ProgressRequest,
  QuizSubmitRequest,
  QuizSubmitResponse,
  SectionState,
  VideoUrlResponse,
} from './types/academy.types';

const PROGRESS_INTERVAL_MS = 10000;
const VIDEO_URL_REFRESH_MARGIN_MS = 30000;
const SEARCH_DEBOUNCE_MS = 250;

export type VideoStateStatus = 'idle' | 'loading' | 'ready' | 'unavailable';

export interface VideoState {
  status: VideoStateStatus;
  lessonId: string | null;
  url: string | null;
  expiresAtMs: number | null;
}

@Injectable()
export class AcademyFacade {
  private readonly api = inject(AcademyApiClient);
  private readonly content = inject(AcademyContentService);
  private readonly destroyRef = inject(DestroyRef);

  readonly language = this.content.language;

  private readonly _view = signal<AcademyView>({ kind: 'home' });
  private readonly _history = signal<AcademyView[]>([]);
  readonly view = this._view.asReadonly();
  readonly canGoBack = computed(() => this._history().length > 0);

  private readonly _home = signal<SectionState<AcademyHome>>({ status: 'loading', data: null });
  private readonly _courses = signal<SectionState<AcademyCourseSummary[]>>({ status: 'loading', data: null });
  private readonly _myCourses = signal<SectionState<AcademyMyCourses>>({ status: 'loading', data: null });
  private readonly _missions = signal<SectionState<AcademyMission[]>>({ status: 'loading', data: null });
  private readonly _certificates = signal<SectionState<AcademyCertificate[]>>({ status: 'loading', data: null });
  private readonly _course = signal<SectionState<AcademyCourseDetail>>({ status: 'loading', data: null });
  private readonly _lesson = signal<SectionState<AcademyLessonDetail>>({ status: 'loading', data: null });
  private readonly _quiz = signal<SectionState<AcademyQuizDetail>>({ status: 'loading', data: null });
  private readonly _certificate = signal<SectionState<CertificateDetail>>({ status: 'loading', data: null });

  readonly homeState = this._home.asReadonly();
  readonly coursesState = this._courses.asReadonly();
  readonly myCoursesState = this._myCourses.asReadonly();
  readonly missionsState = this._missions.asReadonly();
  readonly certificatesState = this._certificates.asReadonly();
  readonly courseState = this._course.asReadonly();
  readonly lessonState = this._lesson.asReadonly();
  readonly quizState = this._quiz.asReadonly();
  readonly certificateState = this._certificate.asReadonly();

  private readonly _video = signal<VideoState>({
    status: 'idle',
    lessonId: null,
    url: null,
    expiresAtMs: null,
  });
  readonly videoState = this._video.asReadonly();

  private readonly _quizResult = signal<QuizSubmitResponse | null>(null);
  private readonly _quizSubmitting = signal(false);
  private readonly _quizError = signal<string | null>(null);
  readonly quizResult = this._quizResult.asReadonly();
  readonly quizSubmitting = this._quizSubmitting.asReadonly();
  readonly quizError = this._quizError.asReadonly();

  private readonly _claimingCode = signal<string | null>(null);
  private readonly _claimError = signal<string | null>(null);
  readonly claimingCode = this._claimingCode.asReadonly();
  readonly claimError = this._claimError.asReadonly();

  private readonly _progressError = signal<string | null>(null);
  private readonly _progressSavedAt = signal<number | null>(null);
  readonly progressError = this._progressError.asReadonly();
  readonly progressSavedAt = this._progressSavedAt.asReadonly();

  private readonly _pdfLoadingCode = signal<string | null>(null);
  private readonly _pdfError = signal(false);
  private readonly _pdfErrorCode = signal<string | null>(null);
  readonly pdfLoadingCode = this._pdfLoadingCode.asReadonly();
  readonly pdfError = this._pdfError.asReadonly();
  readonly pdfErrorCode = this._pdfErrorCode.asReadonly();

  private readonly _filters = signal<CourseFilters>({ q: '', level: 'all', language: 'all' });
  private readonly _appliedSearch = signal('');
  readonly filters = this._filters.asReadonly();
  readonly appliedSearch = this._appliedSearch.asReadonly();

  readonly filteredCourses = computed(() => {
    const q = this._appliedSearch().trim().toLowerCase();
    const level = this._filters().level;
    const language = this._filters().language;
    return (this._courses().data ?? []).filter((course) => {
      if (level !== 'all' && course.level !== level) return false;
      if (language !== 'all' && !course.availableLanguages.includes(language)) return false;
      if (q) {
        const haystack = `${course.title} ${course.description}`.toLowerCase();
        if (!haystack.includes(q)) return false;
      }
      return true;
    });
  });

  readonly inProgressCourses = computed(() =>
    (this._myCourses().data?.courses ?? []).filter((course) => !course.isCompleted && course.nextLesson !== null),
  );

  readonly continueTarget = computed(() => {
    const data = this._myCourses().data;
    if (!data) return null;
    return data.continue ?? data.courses.find((course) => course.nextLesson !== null) ?? null;
  });

  readonly startedCourses = computed(() =>
    (this._courses().data ?? []).filter((course) => course.completedLessons > 0 || course.isCompleted),
  );

  readonly otherCourses = computed(() => {
    const continueSlug = this._home().data?.continueLearning?.courseSlug;
    return (this._courses().data ?? [])
      .filter((course) => course.slug !== continueSlug)
      .sort((a, b) => Number(b.completedLessons > 0) - Number(a.completedLessons > 0));
  });

  readonly last7Days = computed(() =>
    (this._home().data?.pointsLast14Days ?? []).slice(-7).map((day) => ({
      date: day.date,
      active: day.points > 0,
    })),
  );

  private readonly progressTimers = new Map<string, ReturnType<typeof setTimeout>>();
  private readonly pendingProgress = new Map<string, ProgressRequest>();
  private readonly lastPosition = new Map<string, number>();
  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => {
      for (const timer of this.progressTimers.values()) {
        clearTimeout(timer);
      }
      this.progressTimers.clear();
      if (this.searchTimer !== null) clearTimeout(this.searchTimer);
    });
  }

  init(): void {
    this.loadView();
  }

  setLanguage(language: ContentLanguage): void {
    if (this.content.language() === language) {
      return;
    }
    this.content.setLanguage(language);
    this.loadView();
  }

  navigate(view: AcademyView): void {
    this._history.update((stack) => [...stack, this._view()]);
    this._view.set(view);
    this._quizResult.set(null);
    this._quizError.set(null);
    this._claimError.set(null);
    this._progressError.set(null);
    this.loadView();
  }

  back(): void {
    const stack = this._history();
    if (stack.length === 0) {
      return;
    }
    this._view.set(stack[stack.length - 1]);
    this._history.set(stack.slice(0, -1));
    this.loadView();
  }

  reloadCurrent(): void {
    this.loadView();
  }

  loadHome(): void {
    this.loadSection(this._home, () => this.api.getHome(this.language()));
  }

  loadCourses(applyFilters = this._view().kind === 'courses'): void {
    const filters = applyFilters ? this._filters() : undefined;
    this.loadSection(this._courses, () => this.api.getCourses(this.language(), filters));
  }

  loadMyCourses(): void {
    this.loadSection(this._myCourses, () => this.api.getMyCourses(this.language()));
  }

  setSearch(query: string): void {
    this._filters.update((filters) => ({ ...filters, q: query }));
    if (this.searchTimer !== null) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => {
      this.searchTimer = null;
      this._appliedSearch.set(query);
      if (this._view().kind === 'courses') this.loadCourses(true);
    }, SEARCH_DEBOUNCE_MS);
  }

  setLevel(level: CourseFilterLevel): void {
    this._filters.update((filters) => ({ ...filters, level }));
    if (this._view().kind === 'courses') this.loadCourses(true);
  }

  setLanguageFilter(language: CourseFilters['language']): void {
    this._filters.update((filters) => ({ ...filters, language }));
    if (this._view().kind === 'courses') this.loadCourses(true);
  }

  clearFilters(): void {
    if (this.searchTimer !== null) {
      clearTimeout(this.searchTimer);
      this.searchTimer = null;
    }
    this._filters.set({ q: '', level: 'all', language: 'all' });
    this._appliedSearch.set('');
    if (this._view().kind === 'courses') this.loadCourses(true);
  }

  loadMissions(): void {
    this.loadSection(this._missions, () => this.api.getMissions(this.language()));
  }

  loadCertificates(): void {
    this.loadSection(this._certificates, () => this.api.getCertificates());
  }

  loadCourse(slug: string): void {
    this.loadSection(this._course, () => this.api.getCourse(slug, this.language()));
  }

  loadLesson(lessonId: string): void {
    this.loadSection(this._lesson, () => this.api.getLesson(lessonId, this.language()));
    this.ensureVideoUrl(lessonId);
  }

  loadQuiz(quizId: string): void {
    this.loadSection(this._quiz, () => this.api.getQuiz(quizId, this.language()));
  }

  loadCertificate(code: string): void {
    this.loadSection(this._certificate, () => this.api.getCertificateByCode(code));
  }

  downloadCertificatePdf(code: string): void {
    if (this._pdfLoadingCode() === code) return;
    this._pdfLoadingCode.set(code);
    this._pdfError.set(false);
    this._pdfErrorCode.set(code);
    this.api
      .getCertificatePdf(code, this.language())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => {
          if (response.body) this.saveBlob(response.body, this.pdfFileName(response.headers.get('Content-Disposition'), code));
          this._pdfLoadingCode.set(null);
          this._pdfErrorCode.set(null);
        },
        error: () => {
          this._pdfError.set(true);
          this._pdfLoadingCode.set(null);
        },
      });
  }

  private pdfFileName(disposition: string | null, code: string): string {
    const match = disposition?.match(/filename\*?=(?:UTF-8''|")?([^";]+)/i);
    return match ? decodeURIComponent(match[1].replaceAll('"', '')) : `tradingclub-certificate-${code}.pdf`;
  }

  private saveBlob(blob: Blob, fileName: string): void {
    if (typeof document === 'undefined') return;
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = fileName;
    link.click();
    URL.revokeObjectURL(url);
  }

  ensureVideoUrl(lessonId: string, force = false): void {
    const current = this._video();
    if (
      !force &&
      current.status === 'ready' &&
      current.lessonId === lessonId &&
      current.expiresAtMs !== null &&
      current.expiresAtMs > Date.now() + VIDEO_URL_REFRESH_MARGIN_MS
    ) {
      return;
    }

    this._video.set({ status: 'loading', lessonId, url: null, expiresAtMs: null });
    this.api
      .getVideoUrl(lessonId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => this.applyVideoResponse(lessonId, response),
        error: () =>
          this._video.set({ status: 'unavailable', lessonId, url: null, expiresAtMs: null }),
      });
  }

  refreshVideoUrl(lessonId: string): void {
    this.ensureVideoUrl(lessonId, true);
  }

  markVideoUnavailable(lessonId: string): void {
    this._video.set({ status: 'unavailable', lessonId, url: null, expiresAtMs: null });
  }

  reportProgress(
    lessonId: string,
    positionSeconds: number,
    options: { completed?: boolean; force?: boolean } = {},
  ): void {
    const previous = this.lastPosition.get(lessonId) ?? 0;
    const bufferedDelta = this.pendingProgress.get(lessonId)?.watchedSecondsDelta ?? 0;
    const watchedSecondsDelta = Math.min(
      60,
      Math.max(0, Math.round(positionSeconds - previous)) + bufferedDelta,
    );
    this.lastPosition.set(lessonId, positionSeconds);
    this.saveProgress(
      lessonId,
      {
        positionSeconds: Math.max(0, Math.round(positionSeconds)),
        watchedSecondsDelta,
        ...(options.completed === undefined ? {} : { completed: options.completed }),
      },
      options.force === true,
    );
  }

  saveProgress(lessonId: string, request: ProgressRequest, force = false): void {
    this._progressError.set(null);
    const existingTimer = this.progressTimers.get(lessonId);

    if (force) {
      if (existingTimer !== undefined) {
        clearTimeout(existingTimer);
        this.progressTimers.delete(lessonId);
      }
      this.pendingProgress.delete(lessonId);
      this.sendProgress(lessonId, request);
      return;
    }

    const merged = { ...(this.pendingProgress.get(lessonId) ?? {}), ...request };
    this.pendingProgress.set(lessonId, merged);

    if (existingTimer === undefined) {
      const timer = setTimeout(() => {
        this.progressTimers.delete(lessonId);
        const buffered = this.pendingProgress.get(lessonId);
        this.pendingProgress.delete(lessonId);
        if (buffered) {
          this.sendProgress(lessonId, buffered);
        }
      }, PROGRESS_INTERVAL_MS);
      this.progressTimers.set(lessonId, timer);
    }
  }

  flushProgress(lessonId: string): void {
    const buffered = this.pendingProgress.get(lessonId);
    if (buffered) {
      this.saveProgress(lessonId, buffered, true);
    }
  }

  claimMission(code: string): void {
    if (this._claimingCode() === code) {
      return;
    }
    this._claimingCode.set(code);
    this._claimError.set(null);
    this.api
      .claimMission(code)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this._claimingCode.set(null);
          this.loadMissions();
          this.loadHome();
        },
        error: (error: { error?: { error?: string } }) => {
          this._claimingCode.set(null);
          this._claimError.set(error?.error?.error ?? 'Unable to claim this mission right now.');
        },
      });
  }

  submitQuiz(quizId: string, answers: QuizSubmitRequest['answers']): void {
    this._quizSubmitting.set(true);
    this._quizError.set(null);
    this._quizResult.set(null);
    this.api
      .submitQuiz(quizId, { answers })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this._quizSubmitting.set(false);
          this._quizResult.set(result);
          this.loadQuiz(quizId);
          this.loadHome();
          this.loadMissions();
        },
        error: () => {
          this._quizSubmitting.set(false);
          this._quizError.set('Unable to submit the quiz. Please try again.');
        },
      });
  }

  resetQuizResult(): void {
    this._quizResult.set(null);
    this._quizError.set(null);
  }

  isLessonAvailable(course: AcademyCourseDetail | null, index: number): boolean {
    if (!course) {
      return false;
    }
    const lessons = course.lessons;
    if (index === 0) {
      return true;
    }
    return lessons[index - 1].isCompleted || lessons[index].isCompleted || lessons[index].positionSeconds > 0;
  }

  private loadView(): void {
    const view = this._view();
    switch (view.kind) {
      case 'home':
        this.loadHome();
        this.loadMissions();
        this.loadCertificates();
        this.loadCourses();
        break;
      case 'courses':
        this.loadCourses(true);
        break;
      case 'my-courses':
        this.loadMyCourses();
        break;
      case 'course':
        this.loadCourse(view.slug);
        break;
      case 'lesson':
        this.loadLesson(view.lessonId);
        break;
      case 'quiz':
        this.loadQuiz(view.quizId);
        break;
      case 'certificate':
        this.loadCertificate(view.code);
        break;
    }
  }

  private applyVideoResponse(lessonId: string, response: VideoUrlResponse): void {
    if (!response.videoAvailable || !response.url) {
      this._video.set({ status: 'ready', lessonId, url: null, expiresAtMs: null });
      return;
    }
    const expiresAtMs = response.expiresAtUtc ? Date.parse(response.expiresAtUtc) : null;
    this._video.set({
      status: 'ready',
      lessonId,
      url: response.url,
      expiresAtMs: Number.isFinite(expiresAtMs) ? expiresAtMs : null,
    });
  }

  private sendProgress(lessonId: string, request: ProgressRequest): void {
    this.api
      .updateProgress(lessonId, request)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => {
          this._progressSavedAt.set(Date.now());
          const lesson = this._lesson();
          if (lesson.data && lesson.data.id === lessonId) {
            this._lesson.set({
              status: lesson.status,
              data: {
                ...lesson.data,
                positionSeconds: response.positionSeconds,
                watchedSeconds: response.watchedSeconds,
                isCompleted: response.isCompleted,
              },
            });
          }
          if (request.completed || response.isCompleted) {
            const course = this._course();
            if (course.data) {
              const lessons = course.data.lessons.map((item) =>
                item.id === lessonId
                  ? { ...item, isCompleted: response.isCompleted, positionSeconds: response.positionSeconds }
                  : item,
              );
              this._course.set({
                status: course.status,
                data: {
                  ...course.data,
                  lessons,
                  completedLessons: lessons.filter((item) => item.isCompleted).length,
                },
              });
            }
            this.loadHome();
            this.loadMissions();
            this.loadCertificates();
            this.loadCourses(this._view().kind === 'courses');
            this.loadMyCourses();
          }
        },
        error: () => this._progressError.set('Unable to save progress.'),
      });
  }

  private loadSection<T>(
    target: WritableSignal<SectionState<T>>,
    request: () => Observable<T>,
  ): void {
    const previous = target().data;
    target.set({ status: 'loading', data: previous });
    request()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (data) => target.set({ status: 'ready', data }),
        error: () => target.set({ status: 'error', data: null }),
      });
  }
}
