import { HttpClient, HttpEvent, HttpHeaders } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AdminAcademyCourseDetail,
  AdminAcademyCourseListItem,
  AdminAcademyQuizDetail,
  UpsertCourseRequest,
  UpsertLessonRequest,
  UpsertQuestionRequest,
  UpsertQuizRequest,
  VideoUploadUrlResponse,
} from './academy.types';

@Injectable({ providedIn: 'root' })
export class AcademyAdminApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/admin/academy';

  listCourses(): Observable<AdminAcademyCourseListItem[]> {
    return this.http.get<AdminAcademyCourseListItem[]>(`${this.baseUrl}/courses`);
  }

  getCourse(id: string): Observable<AdminAcademyCourseDetail> {
    return this.http.get<AdminAcademyCourseDetail>(`${this.baseUrl}/courses/${encodeURIComponent(id)}`);
  }

  createCourse(body: UpsertCourseRequest): Observable<AdminAcademyCourseDetail> {
    return this.http.post<AdminAcademyCourseDetail>(`${this.baseUrl}/courses`, body);
  }

  updateCourse(id: string, body: UpsertCourseRequest): Observable<AdminAcademyCourseDetail> {
    return this.http.put<AdminAcademyCourseDetail>(`${this.baseUrl}/courses/${encodeURIComponent(id)}`, body);
  }

  deleteCourse(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/courses/${encodeURIComponent(id)}`);
  }

  reorderCourses(ids: string[]): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/courses/reorder`, { ids });
  }

  createLesson(courseId: string, body: UpsertLessonRequest): Observable<unknown> {
    return this.http.post<unknown>(`${this.baseUrl}/courses/${encodeURIComponent(courseId)}/lessons`, body);
  }

  updateLesson(id: string, body: UpsertLessonRequest): Observable<unknown> {
    return this.http.put<unknown>(`${this.baseUrl}/lessons/${encodeURIComponent(id)}`, body);
  }

  deleteLesson(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/lessons/${encodeURIComponent(id)}`);
  }

  reorderLessons(courseId: string, ids: string[]): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/courses/${encodeURIComponent(courseId)}/lessons/reorder`, { ids });
  }

  requestVideoUploadUrl(lessonId: string, contentType: string, sizeBytes: number): Observable<VideoUploadUrlResponse> {
    return this.http.post<VideoUploadUrlResponse>(`${this.baseUrl}/lessons/${encodeURIComponent(lessonId)}/video-upload-url`, {
      contentType,
      sizeBytes,
    });
  }

  uploadFile(url: string, file: File): Observable<HttpEvent<unknown>> {
    return this.http.put(url, file, {
      reportProgress: true,
      observe: 'events',
      headers: new HttpHeaders({ 'Content-Type': file.type || 'application/octet-stream' }),
    });
  }

  attachVideo(lessonId: string, objectKey: string, durationSeconds: number): Observable<unknown> {
    return this.http.post<unknown>(`${this.baseUrl}/lessons/${encodeURIComponent(lessonId)}/video-attach`, {
      objectKey,
      durationSeconds,
    });
  }

  removeVideo(lessonId: string): Observable<unknown> {
    return this.http.delete<unknown>(`${this.baseUrl}/lessons/${encodeURIComponent(lessonId)}/video`);
  }

  getQuiz(id: string): Observable<AdminAcademyQuizDetail> {
    return this.http.get<AdminAcademyQuizDetail>(`${this.baseUrl}/quizzes/${encodeURIComponent(id)}`);
  }

  createQuiz(body: UpsertQuizRequest): Observable<AdminAcademyQuizDetail> {
    return this.http.post<AdminAcademyQuizDetail>(`${this.baseUrl}/quizzes`, body);
  }

  updateQuiz(id: string, body: UpsertQuizRequest): Observable<AdminAcademyQuizDetail> {
    return this.http.put<AdminAcademyQuizDetail>(`${this.baseUrl}/quizzes/${encodeURIComponent(id)}`, body);
  }

  createQuestion(quizId: string, body: UpsertQuestionRequest): Observable<unknown> {
    return this.http.post<unknown>(`${this.baseUrl}/quizzes/${encodeURIComponent(quizId)}/questions`, body);
  }

  updateQuestion(id: string, body: UpsertQuestionRequest): Observable<unknown> {
    return this.http.put<unknown>(`${this.baseUrl}/questions/${encodeURIComponent(id)}`, body);
  }

  deleteQuestion(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/questions/${encodeURIComponent(id)}`);
  }
}
