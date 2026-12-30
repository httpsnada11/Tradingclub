import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { AcademyFacade, VideoState } from '../../academy.facade';
import { AcademyContentService } from '../../i18n/academy-content.service';
import { AcademyLessonPlayerComponent } from './lesson-player.component';

const noVideoLesson = {
  id: 'lesson-1',
  title: 'Reading a chart',
  description: '',
  durationSeconds: 0,
  sortOrder: 0,
  videoAvailable: false,
  isCompleted: false,
  positionSeconds: 0,
  watchedSeconds: 0,
  courseId: 'course-1',
  courseSlug: 'basics',
  quizzes: [],
};

describe('AcademyLessonPlayerComponent', () => {
  let fixture: ComponentFixture<AcademyLessonPlayerComponent>;
  let saveProgress: jasmine.Spy;
  let loadLesson: jasmine.Spy;

  function setup(videoState: VideoState, lesson = noVideoLesson) {
    saveProgress = jasmine.createSpy('saveProgress');
    loadLesson = jasmine.createSpy('loadLesson');

    const facadeStub = {
      lessonState: signal({ status: 'ready', data: lesson }),
      videoState: signal(videoState),
      courseState: signal({ status: 'ready', data: null }),
      progressError: signal<string | null>(null),
      progressSavedAt: signal<number | null>(null),
      courseLessons: signal([]),
      isLessonAvailable: () => true,
      loadLesson,
      saveProgress,
      flushProgress: jasmine.createSpy('flushProgress'),
      navigate: jasmine.createSpy('navigate'),
      refreshVideoUrl: jasmine.createSpy('refreshVideoUrl'),
      markVideoUnavailable: jasmine.createSpy('markVideoUnavailable'),
    };

    TestBed.configureTestingModule({
      imports: [AcademyLessonPlayerComponent],
      providers: [
        I18nService,
        AcademyContentService,
        { provide: AcademyFacade, useValue: facadeStub },
      ],
    });

    fixture = TestBed.createComponent(AcademyLessonPlayerComponent);
    fixture.componentRef.setInput('lessonId', 'lesson-1');
    fixture.detectChanges();
  }

  it('shows the video coming soon panel when the lesson has no video', () => {
    setup({ status: 'ready', lessonId: 'lesson-1', url: null, expiresAtMs: null });

    const panel = fixture.nativeElement.querySelector('[data-testid="no-video-state"]') as HTMLElement;
    expect(panel).toBeTruthy();
    expect(panel.textContent).toContain('Video coming soon');
    expect(fixture.nativeElement.querySelector('video')).toBeNull();
    expect(loadLesson).toHaveBeenCalledWith('lesson-1');
  });

  it('lets the learner mark a no-video lesson complete', () => {
    setup({ status: 'ready', lessonId: 'lesson-1', url: null, expiresAtMs: null });

    const button = Array.from(
      fixture.nativeElement.querySelectorAll('button'),
    ).find((item) => (item as HTMLButtonElement).textContent?.includes('Mark as complete')) as HTMLButtonElement;

    expect(button).toBeTruthy();
    button.click();

    expect(saveProgress).toHaveBeenCalledWith(
      'lesson-1',
      { positionSeconds: 0, completed: true },
      true,
    );
  });

  it('shows a friendly retry panel instead of a blank player when the video is unavailable', () => {
    setup(
      { status: 'unavailable', lessonId: 'lesson-1', url: null, expiresAtMs: null },
      { ...noVideoLesson, videoAvailable: true },
    );

    const panel = fixture.nativeElement.querySelector('.academy__video-panel--error') as HTMLElement;
    expect(panel).toBeTruthy();
    expect(panel.textContent).toContain('Video is temporarily unavailable');
    expect(panel.textContent).toContain('Retry');
    expect(fixture.nativeElement.querySelector('video')).toBeNull();
  });
});
