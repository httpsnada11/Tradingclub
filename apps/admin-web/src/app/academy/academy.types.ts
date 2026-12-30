export type AcademyLevel = 'beginner' | 'intermediate' | 'advanced';
export type AcademyVideoStatus = 'none' | 'attached';

export interface LoadState<T> {
  status: 'idle' | 'loading' | 'ready' | 'error';
  data: T | null;
  error: string | null;
}

export interface AdminAcademyCourseListItem {
  id: string;
  slug: string;
  titleEn: string;
  titleEs: string;
  descriptionEn: string;
  descriptionEs: string;
  coverObjectKey: string | null;
  level: AcademyLevel;
  sortOrder: number;
  isPublished: boolean;
  lessonCount: number;
  videosAttached: number;
  videoStatus: AcademyVideoStatus;
  updatedAtUtc: string;
}

export interface AdminAcademyLesson {
  id: string;
  titleEn: string;
  titleEs: string;
  descriptionEn: string;
  descriptionEs: string;
  durationSeconds: number;
  sortOrder: number;
  isPublished: boolean;
  videoObjectKey: string | null;
  videoStatus: AcademyVideoStatus;
  updatedAtUtc: string;
}

export interface AdminAcademyQuizSummary {
  id: string;
  courseId: string | null;
  lessonId: string | null;
  titleEn: string;
  titleEs: string;
  passPercent: number;
  isPublished: boolean;
  questionCount: number;
  updatedAtUtc: string;
}

export interface AdminAcademyCourseDetail extends AdminAcademyCourseListItem {
  createdAtUtc: string;
  lessons: AdminAcademyLesson[];
  quizzes: AdminAcademyQuizSummary[];
}

export interface AcademyQuestionOption {
  en: string;
  es: string;
}

export interface AdminAcademyQuestion {
  id: string;
  quizId: string;
  textEn: string;
  textEs: string;
  options: unknown;
  correctOptionIndex: number;
  explanationEn: string | null;
  explanationEs: string | null;
  sortOrder: number;
}

export interface AdminAcademyQuizDetail {
  id: string;
  courseId: string | null;
  lessonId: string | null;
  titleEn: string;
  titleEs: string;
  passPercent: number;
  isPublished: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
  questions: AdminAcademyQuestion[];
}

export interface VideoUploadUrlResponse {
  uploadUrl: string;
  objectKey: string;
  expiresAtUtc: string;
  contentType: string;
  maxUploadBytes: number;
  allowedContentTypes: string[];
}

export interface UpsertCourseRequest {
  slug?: string;
  titleEn?: string;
  titleEs?: string;
  descriptionEn?: string;
  descriptionEs?: string;
  coverObjectKey?: string | null;
  sortOrder?: number;
  isPublished?: boolean;
  level?: AcademyLevel;
}

export interface UpsertLessonRequest {
  titleEn?: string;
  titleEs?: string;
  descriptionEn?: string;
  descriptionEs?: string;
  videoObjectKey?: string | null;
  durationSeconds?: number;
  sortOrder?: number;
  isPublished?: boolean;
}

export interface UpsertQuizRequest {
  courseId?: string | null;
  lessonId?: string | null;
  titleEn?: string;
  titleEs?: string;
  passPercent?: number;
  isPublished?: boolean;
}

export interface UpsertQuestionRequest {
  textEn?: string;
  textEs?: string;
  options?: AcademyQuestionOption[];
  correctOptionIndex: number;
  explanationEn?: string | null;
  explanationEs?: string | null;
  sortOrder?: number;
}

export type UploadStatus = 'none' | 'uploading' | 'processing' | 'attached' | 'error';

export interface VideoUploadState {
  status: UploadStatus;
  progress: number;
  fileName: string | null;
  error: string | null;
}

export interface ValidationErrors {
  [field: string]: string;
}
