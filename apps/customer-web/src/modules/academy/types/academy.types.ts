export type ContentLanguage = 'en' | 'es';
export type SectionStatus = 'loading' | 'ready' | 'error';

export interface SectionState<T> {
  status: SectionStatus;
  data: T | null;
}

export type CourseLevel = 'beginner' | 'intermediate' | 'advanced';
export type CourseFilterLevel = 'all' | CourseLevel;

export interface AcademyNextLesson {
  id: string;
  title: string;
  order: number;
}

export interface AcademyCourseSummary {
  id: string;
  slug: string;
  title: string;
  description: string;
  coverObjectKey: string | null;
  level: CourseLevel;
  lessonCount: number;
  totalDurationMinutes: number;
  availableLanguages: ContentLanguage[];
  progressPercent: number;
  completedLessons: number;
  isCompleted: boolean;
  nextLesson: AcademyNextLesson | null;
  lastActivityAt: string | null;
}

export interface AcademyMyCourses {
  continue: AcademyCourseSummary | null;
  courses: AcademyCourseSummary[];
}

export interface CourseFilters {
  q: string;
  level: CourseFilterLevel;
  language: 'all' | ContentLanguage;
}

export interface AcademyLessonSummary {
  id: string;
  title: string;
  description: string;
  durationSeconds: number;
  sortOrder: number;
  videoAvailable: boolean;
  isCompleted: boolean;
  positionSeconds: number;
  watchedSeconds: number;
}

export interface AcademyQuizSummary {
  id: string;
  title: string;
  passPercent: number;
}

export interface AcademyCourseDetail extends AcademyCourseSummary {
  lessons: AcademyLessonSummary[];
  quizzes: AcademyQuizSummary[];
}

export interface AcademyLessonDetail extends AcademyLessonSummary {
  courseId: string;
  courseSlug: string;
  quizzes: AcademyQuizSummary[];
}

export interface VideoUrlResponse {
  videoAvailable: boolean;
  url: string | null;
  expiresAtUtc: string | null;
}

export interface ProgressResponse {
  lessonId: string;
  positionSeconds: number;
  watchedSeconds: number;
  isCompleted: boolean;
  completedAtUtc: string | null;
}

export interface ProgressRequest {
  positionSeconds?: number;
  watchedSecondsDelta?: number;
  completed?: boolean;
}

export interface AcademyQuestion {
  id: string;
  text: string;
  options: string[];
  sortOrder: number;
}

export interface AcademyQuizDetail {
  id: string;
  courseId: string | null;
  lessonId: string | null;
  title: string;
  passPercent: number;
  attemptCount: number;
  questions: AcademyQuestion[];
}

export interface QuizSubmitRequest {
  answers: Record<string, number>;
}

export interface QuizSubmitResponse {
  quizId: string;
  scorePercent: number;
  passed: boolean;
  attemptNumber: number;
  passPercent: number;
}

export interface ContinueLearning {
  courseSlug: string;
  courseTitle: string;
  lessonId: string;
  lessonTitle: string;
  positionSeconds: number;
}

export interface PointDay {
  date: string;
  points: number;
  goal: number;
}

export interface AcademyHome {
  continueLearning: ContinueLearning | null;
  streakDays: number;
  pointsTotal: number;
  pointsToday: number;
  dailyGoalPoints: number;
  coursesCompleted: number;
  coursesTotal: number;
  pointsLast14Days: PointDay[];
}

export interface AcademyMission {
  code: string;
  title: string;
  description: string;
  points: number;
  period: string;
  periodKey: string;
  eligible: boolean;
  claimed: boolean;
  progress: number;
  target: number;
}

export interface MissionClaimResponse {
  code: string;
  periodKey: string;
  claimed: boolean;
  points: number;
}

export interface AcademyCertificate {
  id: string;
  publicCode: string;
  courseId: string;
  courseSlug: string | null;
  courseTitle: string | null;
  issuedAtUtc: string;
}

export interface CertificateDetail {
  publicCode: string;
  courseTitle: string | null;
  courseSlug: string | null;
  issuedAtUtc: string;
}

export type AcademyView =
  | { kind: 'home' }
  | { kind: 'courses' }
  | { kind: 'my-courses' }
  | { kind: 'course'; slug: string }
  | { kind: 'lesson'; lessonId: string; courseSlug?: string }
  | { kind: 'quiz'; quizId: string; courseSlug?: string }
  | { kind: 'certificate'; code: string };
