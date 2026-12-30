import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { fakeAsync, tick, TestBed } from '@angular/core/testing';
import { AcademyFacade } from './academy.facade';
import { AcademyContentService } from './i18n/academy-content.service';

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
});
