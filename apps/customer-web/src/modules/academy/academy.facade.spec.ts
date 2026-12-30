import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { fakeAsync, tick, TestBed } from '@angular/core/testing';
import { AcademyFacade } from './academy.facade';
import { AcademyContentService } from './i18n/academy-content.service';
import { AcademyCourseSummary, AcademyMyCourses } from './types/academy.types';

const emptyHome = {
  continueLearning: null,
  streakDays: 0,
  pointsTotal: 0,
  pointsToday: 0,
  dailyGoalPoints: 50,
  coursesCompleted: 0,
  coursesTotal: 2,
  pointsLast14Days: [],
};

const lesson = {
  id: 'lesson-1',
  title: 'First lesson',
  description: '',
  durationSeconds: 600,
  sortOrder: 0,
  videoAvailable: true,
  isCompleted: false,
  positionSeconds: 42,
  watchedSeconds: 42,
  courseId: 'course-1',
  courseSlug: 'basics',
  quizzes: [],
};

function course(overrides: Partial<AcademyCourseSummary> = {}): AcademyCourseSummary {
  return {
    id: 'course-1',
    slug: 'basics',
    title: 'Market Basics',
    description: 'Learn the market',
    coverObjectKey: null,
    level: 'beginner',
    lessonCount: 4,
    totalDurationMinutes: 30,
    availableLanguages: ['en', 'es'],
    progressPercent: 25,
    completedLessons: 1,
    isCompleted: false,
    nextLesson: { id: 'lesson-1', title: 'First lesson', order: 1 },
    lastActivityAt: '2026-12-01T10:00:00Z',
    ...overrides,
  };
}

describe('AcademyFacade', () => {
  let facade: AcademyFacade;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        AcademyFacade,
        AcademyContentService,
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    facade = TestBed.inject(AcademyFacade);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function expectAcademy(method: string, suffix: string) {
    return http.expectOne(
      (request) =>
        request.method === method &&
        new URL(request.url, 'http://localhost').pathname.endsWith(`/api/academy${suffix}`),
    );
  }

  it('loads overview sections from /api/academy with language parameter', () => {
    facade.init();

    expectAcademy('GET', '/home').flush(emptyHome);
    expectAcademy('GET', '/courses').flush([]);
    expectAcademy('GET', '/missions').flush([]);
    expectAcademy('GET', '/certificates').flush([]);

    expect(facade.homeState().status).toBe('ready');
    expect(facade.homeState().data?.coursesTotal).toBe(2);
    expect(facade.coursesState().status).toBe('ready');
    expect(facade.missionsState().status).toBe('ready');
    expect(facade.certificatesState().status).toBe('ready');
  });

  it('passes the selected language to localized requests', () => {
    facade.setLanguage('es');

    const request = expectAcademy('GET', '/home');
    expect(request.request.params.get('lang')).toBe('es');
    request.flush(emptyHome);
    expectAcademy('GET', '/courses').flush([]);
    expectAcademy('GET', '/missions').flush([]);
    expectAcademy('GET', '/certificates').flush([]);
  });

  it('loads a lesson and its signed video URL and exposes resume position', () => {
    facade.navigate({ kind: 'lesson', lessonId: 'lesson-1' });

    expectAcademy('GET', '/lessons/lesson-1').flush(lesson);
    const videoRequest = expectAcademy('GET', '/lessons/lesson-1/video-url');
    videoRequest.flush({
      videoAvailable: true,
      url: 'https://cdn.example.test/video.mp4?token=abc',
      expiresAtUtc: new Date(Date.now() + 600000).toISOString(),
    });

    expect(facade.lessonState().data?.positionSeconds).toBe(42);
    expect(facade.videoState().status).toBe('ready');
    expect(facade.videoState().url).toBe('https://cdn.example.test/video.mp4?token=abc');
  });

  it('surfaces a friendly unavailable state when the video endpoint returns 503', () => {
    facade.loadLesson('lesson-1');

    expectAcademy('GET', '/lessons/lesson-1').flush(lesson);
    expectAcademy('GET', '/lessons/lesson-1/video-url').flush(
      { error: 'Video storage is not configured.' },
      { status: 503, statusText: 'Service Unavailable' },
    );

    expect(facade.videoState().status).toBe('unavailable');
    expect(facade.videoState().url).toBeNull();
  });

  it('throttles progress updates and flushes on force', fakeAsync(() => {
    facade.reportProgress('lesson-1', 10);
    facade.reportProgress('lesson-1', 20);
    http.expectNone((request) => request.url.includes('/progress'));

    tick(10000);
    const throttled = expectAcademy('PUT', '/lessons/lesson-1/progress');
    expect(throttled.request.body).toEqual({ positionSeconds: 20, watchedSecondsDelta: 20 });
    throttled.flush({
      lessonId: 'lesson-1',
      positionSeconds: 20,
      watchedSeconds: 20,
      isCompleted: false,
      completedAtUtc: null,
    });

    facade.reportProgress('lesson-1', 30);
    facade.flushProgress('lesson-1');
    const forced = expectAcademy('PUT', '/lessons/lesson-1/progress');
    expect(forced.request.body).toEqual({ positionSeconds: 30, watchedSecondsDelta: 10 });
    forced.flush({
      lessonId: 'lesson-1',
      positionSeconds: 30,
      watchedSeconds: 30,
      isCompleted: false,
      completedAtUtc: null,
    });
  }));

  it('refreshes the video URL on demand', () => {
    const expiresAtUtc = new Date(Date.now() + 600000).toISOString();
    facade.ensureVideoUrl('lesson-1');
    expectAcademy('GET', '/lessons/lesson-1/video-url').flush({
      videoAvailable: true,
      url: 'https://cdn.example.test/one.mp4',
      expiresAtUtc,
    });
    facade.ensureVideoUrl('lesson-1');
    http.expectNone((request) => request.url.includes('/video-url'));

    facade.refreshVideoUrl('lesson-1');
    expectAcademy('GET', '/lessons/lesson-1/video-url').flush({
      videoAvailable: true,
      url: 'https://cdn.example.test/two.mp4',
      expiresAtUtc,
    });
    expect(facade.videoState().url).toBe('https://cdn.example.test/two.mp4');
  });

  it('claims a mission and refreshes missions and home', () => {
    facade.claimMission('first-steps');

    const request = expectAcademy('POST', '/missions/first-steps/claim');
    expect(request.request.body).toEqual({});
    request.flush({ code: 'first-steps', periodKey: '2026-12', claimed: true, points: 25 });

    expectAcademy('GET', '/missions').flush([]);
    expectAcademy('GET', '/home').flush(emptyHome);
    expect(facade.claimError()).toBeNull();
  });

  it('sets a claim error when the claim is rejected', () => {
    facade.claimMission('first-steps');
    expectAcademy('POST', '/missions/first-steps/claim').flush(
      { error: 'Mission is not eligible yet.' },
      { status: 400, statusText: 'Bad Request' },
    );

    expect(facade.claimingCode()).toBeNull();
    expect(facade.claimError()).toBe('Mission is not eligible yet.');
  });

  it('submits quiz answers and records the result', () => {
    facade.submitQuiz('quiz-1', { 'q-1': 2 });

    const request = expectAcademy('POST', '/quizzes/quiz-1/submit');
    expect(request.request.body).toEqual({ answers: { 'q-1': 2 } });
    request.flush({
      quizId: 'quiz-1',
      scorePercent: 100,
      passed: true,
      attemptNumber: 1,
      passPercent: 80,
    });

    expectAcademy('GET', '/quizzes/quiz-1').flush({
      id: 'quiz-1',
      courseId: 'course-1',
      lessonId: null,
      title: 'Checkpoint',
      passPercent: 80,
      attemptCount: 1,
      questions: [],
    });
    expectAcademy('GET', '/home').flush(emptyHome);
    expectAcademy('GET', '/missions').flush([]);

    expect(facade.quizResult()?.passed).toBeTrue();
    expect(facade.quizResult()?.scorePercent).toBe(100);
  });

  it('filters courses by level, language, debounced search and reaches an empty state', fakeAsync(() => {
    const basics = course();
    const advanced = course({ id: 'course-2', slug: 'advanced-path', title: 'Advanced Path', description: 'Structure and risk', level: 'advanced', availableLanguages: ['en'], progressPercent: 0, completedLessons: 0 });
    const spanishOnly = course({ id: 'course-3', slug: 'solo-es', title: 'Ruta en español', description: 'Contenido', availableLanguages: ['es'], progressPercent: 0, completedLessons: 0 });
    const all = [basics, advanced, spanishOnly];

    facade.navigate({ kind: 'courses' });
    expectAcademy('GET', '/courses').flush(all);
    expect(facade.filteredCourses().length).toBe(3);

    facade.setLevel('advanced');
    const levelRequest = expectAcademy('GET', '/courses');
    expect(levelRequest.request.params.get('level')).toBe('advanced');
    levelRequest.flush(all);
    expect(facade.filteredCourses().map((item) => item.slug)).toEqual(['advanced-path']);

    facade.setLanguageFilter('es');
    const languageRequest = expectAcademy('GET', '/courses');
    expect(languageRequest.request.params.get('language')).toBe('es');
    languageRequest.flush(all);
    expect(facade.filteredCourses()).toEqual([]);

    facade.clearFilters();
    expectAcademy('GET', '/courses').flush(all);
    expect(facade.filteredCourses().length).toBe(3);

    facade.setSearch('risk');
    http.expectNone((request) => request.url.includes('/api/academy/courses'));
    tick(249);
    http.expectNone((request) => request.url.includes('/api/academy/courses'));
    tick(1);
    const searchRequest = expectAcademy('GET', '/courses');
    expect(searchRequest.request.params.get('q')).toBe('risk');
    searchRequest.flush(all);
    expect(facade.filteredCourses().map((item) => item.slug)).toEqual(['advanced-path']);

    facade.setSearch('nothing-matches');
    tick(250);
    expectAcademy('GET', '/courses').flush(all);
    expect(facade.filteredCourses()).toEqual([]);
  }));

  it('loads my courses in server order and exposes the continue target', () => {
    const advanced = course({ id: 'course-2', slug: 'advanced-path', title: 'Advanced Path', level: 'advanced' });
    const basics = course();
    const payload: AcademyMyCourses = { continue: advanced, courses: [advanced, basics] };

    facade.navigate({ kind: 'my-courses' });
    const request = expectAcademy('GET', '/my-courses');
    expect(request.request.params.get('lang')).toBe('en');
    request.flush(payload);

    expect(facade.myCoursesState().status).toBe('ready');
    expect(facade.myCoursesState().data?.courses.map((item) => item.slug)).toEqual(['advanced-path', 'basics']);
    expect(facade.continueTarget()?.slug).toBe('advanced-path');
    expect(facade.inProgressCourses().map((item) => item.slug)).toEqual(['advanced-path', 'basics']);
  });

  it('downloads a certificate PDF and saves it with the server file name', () => {
    spyOn(URL, 'createObjectURL').and.returnValue('blob:certificate');
    spyOn(URL, 'revokeObjectURL');
    spyOn(HTMLAnchorElement.prototype, 'click');

    facade.downloadCertificatePdf('CERT2');
    const request = http.expectOne(
      (req) => req.method === 'GET' && new URL(req.url, 'http://localhost').pathname.endsWith('/api/academy/certificates/CERT2/pdf'),
    );
    expect(request.request.params.get('lang')).toBe('en');
    expect(facade.pdfLoadingCode()).toBe('CERT2');

    request.flush(new Blob(['%PDF'], { type: 'application/pdf' }), {
      headers: new HttpHeaders({ 'Content-Disposition': 'attachment; filename="tradingclub-certificate-basics.pdf"' }),
    });

    expect(URL.createObjectURL).toHaveBeenCalled();
    expect(HTMLAnchorElement.prototype.click).toHaveBeenCalled();
    expect(facade.pdfLoadingCode()).toBeNull();
    expect(facade.pdfError()).toBeFalse();
  });

  it('tracks certificate PDF download errors for retry', () => {
    facade.downloadCertificatePdf('CERT1');
    const request = http.expectOne(
      (req) => req.method === 'GET' && new URL(req.url, 'http://localhost').pathname.endsWith('/api/academy/certificates/CERT1/pdf'),
    );
    request.flush(new Blob(['nope']), { status: 500, statusText: 'Server Error' });

    expect(facade.pdfLoadingCode()).toBeNull();
    expect(facade.pdfError()).toBeTrue();
    expect(facade.pdfErrorCode()).toBe('CERT1');
  });

  it('falls back to the first in-progress course and excludes completed courses', () => {
    const completed = course({ id: 'course-3', slug: 'done', isCompleted: true, nextLesson: null, progressPercent: 100, completedLessons: 4 });
    const inProgress = course({ id: 'course-2', slug: 'advanced-path', title: 'Advanced Path', level: 'advanced' });

    facade.navigate({ kind: 'my-courses' });
    expectAcademy('GET', '/my-courses').flush({ continue: null, courses: [completed, inProgress] });

    expect(facade.continueTarget()?.slug).toBe('advanced-path');
    expect(facade.inProgressCourses().map((item) => item.slug)).toEqual(['advanced-path']);
  });
});
