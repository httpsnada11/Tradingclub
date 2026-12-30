import { HttpEvent, HttpEventType } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Subject, of } from 'rxjs';
import { AcademyAdminApiService } from './academy-admin-api.service';
import { AcademyAdminFacade } from './academy-admin.facade';
import { AdminAcademyCourseDetail, VideoUploadUrlResponse } from './academy.types';
import { VideoMetadataService } from './video-metadata.service';

const course: AdminAcademyCourseDetail = {
  id: 'course-1',
  slug: 'foundations',
  titleEn: 'Foundations',
  titleEs: 'Fundamentos',
  descriptionEn: '',
  descriptionEs: '',
  coverObjectKey: null,
  level: 'beginner',
  sortOrder: 1,
  isPublished: true,
  lessonCount: 2,
  videosAttached: 0,
  videoStatus: 'none',
  updatedAtUtc: '2026-01-01T00:00:00Z',
  createdAtUtc: '2026-01-01T00:00:00Z',
  lessons: [
    { id: 'lesson-1', titleEn: 'One', titleEs: 'Uno', descriptionEn: '', descriptionEs: '', durationSeconds: 10, sortOrder: 1, isPublished: true, videoObjectKey: null, videoStatus: 'none', updatedAtUtc: '2026-01-01T00:00:00Z' },
    { id: 'lesson-2', titleEn: 'Two', titleEs: 'Dos', descriptionEn: '', descriptionEs: '', durationSeconds: 20, sortOrder: 2, isPublished: true, videoObjectKey: null, videoStatus: 'none', updatedAtUtc: '2026-01-01T00:00:00Z' },
  ],
  quizzes: [],
};

describe('AcademyAdminFacade', () => {
  let facade: AcademyAdminFacade;
  let api: jasmine.SpyObj<AcademyAdminApiService>;
  let metadata: jasmine.SpyObj<VideoMetadataService>;

  beforeEach(() => {
    api = jasmine.createSpyObj<AcademyAdminApiService>('AcademyAdminApiService', [
      'getCourse', 'updateCourse', 'createCourse', 'deleteCourse', 'createLesson', 'updateLesson', 'deleteLesson',
      'reorderLessons', 'requestVideoUploadUrl', 'uploadFile', 'attachVideo', 'removeVideo',
    ]);
    metadata = jasmine.createSpyObj<VideoMetadataService>('VideoMetadataService', ['readDuration']);
    api.getCourse.and.returnValue(of(course));
    api.reorderLessons.and.returnValue(of(void 0));
    api.attachVideo.and.returnValue(of({}));
    metadata.readDuration.and.resolveTo(42);

    TestBed.configureTestingModule({
      providers: [
        AcademyAdminFacade,
        { provide: AcademyAdminApiService, useValue: api },
        { provide: VideoMetadataService, useValue: metadata },
      ],
    });
    facade = TestBed.inject(AcademyAdminFacade);
  });

  it('loads a course into the ready state', () => {
    facade.loadCourse('course-1');
    expect(api.getCourse).toHaveBeenCalledWith('course-1');
    expect(facade.courseState().status).toBe('ready');
    expect(facade.courseState().data?.slug).toBe('foundations');
  });

  it('reorders lessons and updates local order', () => {
    facade.loadCourse('course-1');
    facade.moveLesson('lesson-2', -1);
    expect(api.reorderLessons).toHaveBeenCalledWith('course-1', ['lesson-2', 'lesson-1']);
    expect(facade.courseState().data?.lessons.map((lesson) => lesson.id)).toEqual(['lesson-2', 'lesson-1']);
    expect(facade.courseState().data?.lessons.map((lesson) => lesson.sortOrder)).toEqual([1, 2]);
  });

  it('validates course fields', () => {
    expect(facade.validateCourse({ slug: '', titleEn: '', sortOrder: -1 })).toEqual({
      slug: 'Slug is required.',
      titleEn: 'English title is required.',
      sortOrder: 'Sort order must be 0 or greater.',
    });
    expect(facade.validateCourse({ slug: 'Bad Slug', titleEn: 'Title', level: 'expert' as never })).toEqual({
      slug: 'Use lowercase letters, numbers and hyphens only.',
      level: 'Choose a valid level.',
    });
    expect(facade.validateCourse({ slug: 'good-slug', titleEn: 'Title', level: 'advanced', sortOrder: 1 })).toEqual({});
  });

  it('tracks the video upload flow from uploading to attached', () => {
    const uploadUrl = new Subject<VideoUploadUrlResponse>();
    const uploadEvents = new Subject<HttpEvent<unknown>>();
    api.requestVideoUploadUrl.and.returnValue(uploadUrl.asObservable());
    api.uploadFile.and.returnValue(uploadEvents.asObservable());
    const file = new File([new Uint8Array([1])], 'clip.mp4', { type: 'video/mp4' });

    facade.uploadVideo('lesson-1', file);
    expect(facade.uploadState('lesson-1').status).toBe('uploading');

    uploadUrl.next({ uploadUrl: '/upload', objectKey: 'key', expiresAtUtc: '', contentType: 'video/mp4', maxUploadBytes: 1000, allowedContentTypes: ['video/mp4'] });
    uploadUrl.complete();
    expect(api.uploadFile).toHaveBeenCalledWith('/upload', file);

    uploadEvents.next({ type: HttpEventType.UploadProgress, loaded: 50, total: 100 });
    expect(facade.uploadState('lesson-1').progress).toBe(50);

    uploadEvents.next({ type: HttpEventType.Response } as HttpEvent<unknown>);
    expect(facade.uploadState('lesson-1').status).toBe('processing');
    return Promise.resolve().then(() => {
      expect(api.attachVideo).toHaveBeenCalledWith('lesson-1', 'key', 42);
      expect(facade.uploadState('lesson-1').status).toBe('attached');
    });
  });

  it('sets an error state when the upload fails and resets on cancel', () => {
    const uploadEvents = new Subject<HttpEvent<unknown>>();
    api.requestVideoUploadUrl.and.returnValue(of({ uploadUrl: '/upload', objectKey: 'key', expiresAtUtc: '', contentType: 'video/mp4', maxUploadBytes: 1000, allowedContentTypes: ['video/mp4'] }));
    api.uploadFile.and.returnValue(uploadEvents.asObservable());
    const file = new File([new Uint8Array([1])], 'clip.mp4', { type: 'video/mp4' });

    facade.uploadVideo('lesson-1', file);
    uploadEvents.error({ status: 500, error: { error: 'Upload failed' } });
    expect(facade.uploadState('lesson-1').status).toBe('error');
    expect(facade.uploadState('lesson-1').error).toBe('Upload failed');

    facade.cancelUpload('lesson-1');
    expect(facade.uploadState('lesson-1').status).toBe('none');
  });
});
