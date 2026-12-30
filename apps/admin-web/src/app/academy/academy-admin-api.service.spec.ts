import { HttpEvent, HttpEventType } from '@angular/common/http';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AcademyAdminApiService } from './academy-admin-api.service';

describe('AcademyAdminApiService', () => {
  let service: AcademyAdminApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [AcademyAdminApiService, provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(AcademyAdminApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists courses and reorders them', () => {
    service.listCourses().subscribe();
    const list = http.expectOne('/api/admin/academy/courses');
    expect(list.request.method).toBe('GET');
    list.flush([]);

    service.reorderCourses(['b', 'a']).subscribe();
    const reorder = http.expectOne('/api/admin/academy/courses/reorder');
    expect(reorder.request.method).toBe('PUT');
    expect(reorder.request.body).toEqual({ ids: ['b', 'a'] });
    reorder.flush(null);
  });

  it('creates, updates and deletes a course', () => {
    service.createCourse({ slug: 'new-course', titleEn: 'New' }).subscribe();
    const create = http.expectOne('/api/admin/academy/courses');
    expect(create.request.method).toBe('POST');
    expect(create.request.body).toEqual({ slug: 'new-course', titleEn: 'New' });
    create.flush({ id: 'course-1' });

    service.updateCourse('course-1', { isPublished: true }).subscribe();
    const update = http.expectOne('/api/admin/academy/courses/course-1');
    expect(update.request.method).toBe('PUT');
    update.flush({ id: 'course-1' });

    service.deleteCourse('course-1').subscribe();
    const remove = http.expectOne('/api/admin/academy/courses/course-1');
    expect(remove.request.method).toBe('DELETE');
    remove.flush(null);
  });

  it('requests a video upload URL and attaches the video', () => {
    service.requestVideoUploadUrl('lesson-1', 'video/mp4', 1024).subscribe();
    const request = http.expectOne('/api/admin/academy/lessons/lesson-1/video-upload-url');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ contentType: 'video/mp4', sizeBytes: 1024 });
    request.flush({ uploadUrl: '/upload', objectKey: 'academy/lessons/lesson-1/x.mp4', maxUploadBytes: 2048 });

    service.attachVideo('lesson-1', 'academy/lessons/lesson-1/x.mp4', 33).subscribe();
    const attach = http.expectOne('/api/admin/academy/lessons/lesson-1/video-attach');
    expect(attach.request.method).toBe('POST');
    expect(attach.request.body).toEqual({ objectKey: 'academy/lessons/lesson-1/x.mp4', durationSeconds: 33 });
    attach.flush({});
  });

  it('uploads a file as PUT and reports progress events', () => {
    const file = new File([new Uint8Array([1, 2, 3])], 'clip.mp4', { type: 'video/mp4' });
    const events: HttpEvent<unknown>[] = [];
    service.uploadFile('/api/academy/local-video/key?upload=1', file).subscribe((event) => events.push(event));

    const upload = http.expectOne('/api/academy/local-video/key?upload=1');
    expect(upload.request.method).toBe('PUT');
    expect(upload.request.headers.get('Content-Type')).toBe('video/mp4');
    upload.event({ type: HttpEventType.UploadProgress, loaded: 50, total: 100 });
    upload.flush({ ok: true });

    expect(events.some((event) => event.type === HttpEventType.UploadProgress)).toBeTrue();
    expect(events.some((event) => event.type === HttpEventType.Response)).toBeTrue();
  });

  it('updates and deletes questions', () => {
    service.updateQuestion('question-1', { textEn: 'Updated', correctOptionIndex: 1 }).subscribe();
    const update = http.expectOne('/api/admin/academy/questions/question-1');
    expect(update.request.method).toBe('PUT');
    update.flush({});

    service.deleteQuestion('question-1').subscribe();
    const remove = http.expectOne('/api/admin/academy/questions/question-1');
    expect(remove.request.method).toBe('DELETE');
    remove.flush(null);
  });
});
