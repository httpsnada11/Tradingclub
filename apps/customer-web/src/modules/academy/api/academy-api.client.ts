import { HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../../../shared/http/api-client';
import {
  AcademyCertificate,
  AcademyCourseDetail,
  AcademyCourseSummary,
  AcademyHome,
  AcademyLessonDetail,
  AcademyMission,
  AcademyMyCourses,
  AcademyQuizDetail,
  CertificateDetail,
  ContentLanguage,
  MissionClaimResponse,
  ProgressRequest,
  ProgressResponse,
  QuizSubmitRequest,
  QuizSubmitResponse,
  VideoUrlResponse,
} from '../types/academy.types';

@Injectable({ providedIn: 'root' })
export class AcademyApiClient {
  private readonly api = inject(ApiClient);
  private readonly base = '/academy';

  getHome(lang: ContentLanguage): Observable<AcademyHome> {
    return this.api.get<AcademyHome>(`${this.base}/home`, { lang });
  }

  getCourses(lang: ContentLanguage, filters?: { q?: string; level?: string; language?: string }): Observable<AcademyCourseSummary[]> {
    return this.api.get<AcademyCourseSummary[]>(`${this.base}/courses`, {
      lang,
      q: filters?.q || null,
      level: filters?.level && filters.level !== 'all' ? filters.level : null,
      language: filters?.language && filters.language !== 'all' ? filters.language : null,
    });
  }

  getMyCourses(lang: ContentLanguage): Observable<AcademyMyCourses> {
    return this.api.get<AcademyMyCourses>(`${this.base}/my-courses`, { lang });
  }

  getCourse(slug: string, lang: ContentLanguage): Observable<AcademyCourseDetail> {
    return this.api.get<AcademyCourseDetail>(`${this.base}/courses/${encodeURIComponent(slug)}`, { lang });
  }

  getLesson(lessonId: string, lang: ContentLanguage): Observable<AcademyLessonDetail> {
    return this.api.get<AcademyLessonDetail>(`${this.base}/lessons/${encodeURIComponent(lessonId)}`, { lang });
  }

  getVideoUrl(lessonId: string): Observable<VideoUrlResponse> {
    return this.api.get<VideoUrlResponse>(`${this.base}/lessons/${encodeURIComponent(lessonId)}/video-url`);
  }

  updateProgress(lessonId: string, body: ProgressRequest): Observable<ProgressResponse> {
    return this.api.put<ProgressResponse>(`${this.base}/lessons/${encodeURIComponent(lessonId)}/progress`, body);
  }

  getQuiz(quizId: string, lang: ContentLanguage): Observable<AcademyQuizDetail> {
    return this.api.get<AcademyQuizDetail>(`${this.base}/quizzes/${encodeURIComponent(quizId)}`, { lang });
  }

  submitQuiz(quizId: string, body: QuizSubmitRequest): Observable<QuizSubmitResponse> {
    return this.api.post<QuizSubmitResponse>(`${this.base}/quizzes/${encodeURIComponent(quizId)}/submit`, body);
  }

  getMissions(lang: ContentLanguage): Observable<AcademyMission[]> {
    return this.api.get<AcademyMission[]>(`${this.base}/missions`, { lang });
  }

  claimMission(code: string): Observable<MissionClaimResponse> {
    return this.api.post<MissionClaimResponse>(`${this.base}/missions/${encodeURIComponent(code)}/claim`, {});
  }

  getCertificates(): Observable<AcademyCertificate[]> {
    return this.api.get<AcademyCertificate[]>(`${this.base}/certificates`);
  }

  getCertificateByCode(code: string): Observable<CertificateDetail> {
    return this.api.get<CertificateDetail>(`${this.base}/certificates/${encodeURIComponent(code)}`);
  }

  getCertificatePdf(code: string, lang: ContentLanguage): Observable<HttpResponse<Blob>> {
    return this.api.getBlob(`${this.base}/certificates/${encodeURIComponent(code)}/pdf`, { lang });
  }
}
