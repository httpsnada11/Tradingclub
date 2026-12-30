import { HttpErrorResponse, HttpEventType } from '@angular/common/http';
import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { Subscription, firstValueFrom } from 'rxjs';
import { AcademyAdminApiService } from './academy-admin-api.service';
import {
  AdminAcademyCourseDetail,
  AdminAcademyLesson,
  LoadState,
  UpsertCourseRequest,
  UpsertLessonRequest,
  ValidationErrors,
  VideoUploadState,
} from './academy.types';
import { VideoMetadataService } from './video-metadata.service';

const EMPTY_UPLOAD: VideoUploadState = { status: 'none', progress: 0, fileName: null, error: null };

@Injectable()
export class AcademyAdminFacade {
  private readonly api = inject(AcademyAdminApiService);
  private readonly metadata = inject(VideoMetadataService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly _course = signal<LoadState<AdminAcademyCourseDetail>>({ status: 'idle', data: null, error: null });
  readonly courseState = this._course.asReadonly();

  private readonly _saving = signal(false);
  readonly saving = this._saving.asReadonly();

  private readonly _error = signal<string | null>(null);
  readonly error = this._error.asReadonly();

  private readonly _uploads = signal<Record<string, VideoUploadState>>({});
  readonly uploads = this._uploads.asReadonly();

  private readonly uploadSubscriptions = new Map<string, Subscription>();
  private readonly pendingSubscriptions = new Map<string, Subscription>();
  private readonly lastFiles = new Map<string, File>();

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.uploadSubscriptions.forEach((sub) => sub.unsubscribe());
      this.pendingSubscriptions.forEach((sub) => sub.unsubscribe());
    });
  }

  uploadState(lessonId: string): VideoUploadState {
    return this._uploads()[lessonId] ?? EMPTY_UPLOAD;
  }

  loadCourse(id: string): void {
    this._course.set({ status: 'loading', data: this._course().data, error: null });
    this.api.getCourse(id).subscribe({
      next: (course) => this._course.set({ status: 'ready', data: course, error: null }),
      error: (error: HttpErrorResponse) => this._course.set({ status: 'error', data: null, error: this.message(error) }),
    });
  }

  async saveCourse(id: string | null, body: UpsertCourseRequest): Promise<string | null> {
    this._saving.set(true);
    this._error.set(null);
    try {
      const course = id ? await firstValueFrom(this.api.updateCourse(id, body)) : await firstValueFrom(this.api.createCourse(body));
      return course.id;
    } catch (error) {
      this._error.set(this.message(error as HttpErrorResponse));
      return null;
    } finally {
      this._saving.set(false);
    }
  }

  async setPublished(id: string, isPublished: boolean): Promise<void> {
    await this.saveCourse(id, { isPublished });
    this.loadCourse(id);
  }

  async deleteCourse(id: string): Promise<boolean> {
    this._saving.set(true);
    this._error.set(null);
    try {
      await firstValueFrom(this.api.deleteCourse(id));
      return true;
    } catch (error) {
      this._error.set(this.message(error as HttpErrorResponse));
      return false;
    } finally {
      this._saving.set(false);
    }
  }

  async saveLesson(courseId: string, lessonId: string | null, body: UpsertLessonRequest): Promise<boolean> {
    this._error.set(null);
    try {
      if (lessonId) await firstValueFrom(this.api.updateLesson(lessonId, body));
      else await firstValueFrom(this.api.createLesson(courseId, body));
      this.loadCourse(courseId);
      return true;
    } catch (error) {
      this._error.set(this.message(error as HttpErrorResponse));
      return false;
    }
  }

  async deleteLesson(courseId: string, lessonId: string): Promise<boolean> {
    this._error.set(null);
    try {
      await firstValueFrom(this.api.deleteLesson(lessonId));
      this.loadCourse(courseId);
      return true;
    } catch (error) {
      this._error.set(this.message(error as HttpErrorResponse));
      return false;
    }
  }

  moveLesson(lessonId: string, direction: -1 | 1): void {
    const course = this._course().data;
    if (!course) return;
    const lessons = [...course.lessons].sort((a, b) => a.sortOrder - b.sortOrder);
    const index = lessons.findIndex((lesson) => lesson.id === lessonId);
    const target = index + direction;
    if (index < 0 || target < 0 || target >= lessons.length) return;
    [lessons[index], lessons[target]] = [lessons[target], lessons[index]];
    const ordered = lessons.map((lesson, i) => ({ ...lesson, sortOrder: i + 1 }));
    this.api.reorderLessons(course.id, ordered.map((lesson) => lesson.id)).subscribe({
      next: () => this._course.set({ status: 'ready', data: { ...course, lessons: ordered }, error: null }),
      error: (error: HttpErrorResponse) => this._error.set(this.message(error)),
    });
  }

  uploadVideo(lessonId: string, file: File): void {
    this.lastFiles.set(lessonId, file);
    if (file.type !== 'video/mp4' && file.type !== 'video/webm') {
      this.setUpload(lessonId, { status: 'error', progress: 0, fileName: file.name, error: 'Choose an MP4 or WebM video.' });
      return;
    }
    this.setUpload(lessonId, { status: 'uploading', progress: 0, fileName: file.name, error: null });
    const pending = this.api.requestVideoUploadUrl(lessonId, file.type, file.size).subscribe({
      next: (response) => {
        if (file.size > response.maxUploadBytes) {
          this.setUpload(lessonId, { status: 'error', progress: 0, fileName: file.name, error: 'File is larger than the allowed limit.' });
          return;
        }
        const upload = this.api.uploadFile(response.uploadUrl, file).subscribe({
          next: (event) => {
            if (event.type === HttpEventType.UploadProgress) {
              const progress = event.total ? Math.round((event.loaded / event.total) * 100) : 0;
              this.setUpload(lessonId, { ...this.uploadState(lessonId), status: 'uploading', progress });
            }
            if (event.type === HttpEventType.Response) {
              this.setUpload(lessonId, { ...this.uploadState(lessonId), status: 'processing', progress: 100 });
              void this.metadata.readDuration(file).then((duration) => {
                this.api.attachVideo(lessonId, response.objectKey, duration).subscribe({
                  next: () => {
                    this.setUpload(lessonId, { status: 'attached', progress: 100, fileName: file.name, error: null });
                    this.markLessonVideo(lessonId, response.objectKey, duration);
                  },
                  error: (error: HttpErrorResponse) => this.setUpload(lessonId, { ...this.uploadState(lessonId), status: 'error', error: this.message(error) }),
                });
              });
            }
          },
          error: (error: HttpErrorResponse) => this.setUpload(lessonId, { ...this.uploadState(lessonId), status: 'error', error: this.message(error) }),
        });
        this.uploadSubscriptions.set(lessonId, upload);
      },
      error: (error: HttpErrorResponse) => this.setUpload(lessonId, { status: 'error', progress: 0, fileName: file.name, error: this.message(error) }),
    });
    this.pendingSubscriptions.set(lessonId, pending);
  }

  retryUpload(lessonId: string): void {
    const file = this.lastFiles.get(lessonId);
    if (file) this.uploadVideo(lessonId, file);
  }

  cancelUpload(lessonId: string): void {
    this.pendingSubscriptions.get(lessonId)?.unsubscribe();
    this.uploadSubscriptions.get(lessonId)?.unsubscribe();
    this.pendingSubscriptions.delete(lessonId);
    this.uploadSubscriptions.delete(lessonId);
    this.setUpload(lessonId, EMPTY_UPLOAD);
  }

  removeVideo(lessonId: string): void {
    this.api.removeVideo(lessonId).subscribe({
      next: () => {
        this.setUpload(lessonId, EMPTY_UPLOAD);
        this.markLessonVideo(lessonId, null, 0);
      },
      error: (error: HttpErrorResponse) => this._error.set(this.message(error)),
    });
  }

  validateCourse(body: UpsertCourseRequest): ValidationErrors {
    const errors: ValidationErrors = {};
    if (!body.slug?.trim()) errors['slug'] = 'Slug is required.';
    else if (!/^[a-z0-9]+(?:-[a-z0-9]+)*$/.test(body.slug.trim())) errors['slug'] = 'Use lowercase letters, numbers and hyphens only.';
    if (!body.titleEn?.trim()) errors['titleEn'] = 'English title is required.';
    if (body.level && !['beginner', 'intermediate', 'advanced'].includes(body.level)) errors['level'] = 'Choose a valid level.';
    if (body.sortOrder != null && body.sortOrder < 0) errors['sortOrder'] = 'Sort order must be 0 or greater.';
    return errors;
  }

  validateLesson(body: UpsertLessonRequest): ValidationErrors {
    const errors: ValidationErrors = {};
    if (!body.titleEn?.trim()) errors['titleEn'] = 'English title is required.';
    if (body.durationSeconds != null && body.durationSeconds < 0) errors['durationSeconds'] = 'Duration must be 0 or greater.';
    if (body.sortOrder != null && body.sortOrder < 0) errors['sortOrder'] = 'Sort order must be 0 or greater.';
    return errors;
  }

  private markLessonVideo(lessonId: string, objectKey: string | null, durationSeconds: number): void {
    const course = this._course().data;
    if (!course) return;
    const lessons = course.lessons.map((lesson): AdminAcademyLesson =>
      lesson.id === lessonId
        ? { ...lesson, videoObjectKey: objectKey, videoStatus: objectKey ? 'attached' : 'none', durationSeconds: objectKey ? durationSeconds : 0 }
        : lesson,
    );
    const videosAttached = lessons.filter((lesson) => lesson.videoStatus === 'attached').length;
    this._course.set({ status: 'ready', data: { ...course, lessons, videosAttached, videoStatus: videosAttached > 0 ? 'attached' : 'none' }, error: null });
  }

  private setUpload(lessonId: string, state: VideoUploadState): void {
    this._uploads.update((uploads) => ({ ...uploads, [lessonId]: state }));
  }

  private message(error: HttpErrorResponse): string {
    const detail = error.error as { error?: string } | null;
    if (detail?.error) return detail.error;
    if (error.status === 0) return 'Cannot reach the server.';
    if (error.status === 401 || error.status === 403) return 'You are not allowed to do that.';
    if (error.status === 409) return 'This item cannot be changed because learners already used it.';
    return error.message || 'Something went wrong.';
  }
}
