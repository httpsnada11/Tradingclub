import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AcademyAdminApiService } from './academy-admin-api.service';
import {
  AcademyQuestionOption,
  AdminAcademyQuestion,
  AdminAcademyQuizDetail,
  LoadState,
  UpsertQuestionRequest,
  UpsertQuizRequest,
  ValidationErrors,
} from './academy.types';

@Injectable()
export class AcademyQuizFacade {
  private readonly api = inject(AcademyAdminApiService);

  private readonly _quiz = signal<LoadState<AdminAcademyQuizDetail>>({ status: 'idle', data: null, error: null });
  readonly quizState = this._quiz.asReadonly();

  private readonly _saving = signal(false);
  readonly saving = this._saving.asReadonly();

  private readonly _error = signal<string | null>(null);
  readonly error = this._error.asReadonly();

  loadQuiz(id: string): void {
    this._quiz.set({ status: 'loading', data: this._quiz().data, error: null });
    this.api.getQuiz(id).subscribe({
      next: (quiz) => this._quiz.set({ status: 'ready', data: quiz, error: null }),
      error: (error: HttpErrorResponse) => this._quiz.set({ status: 'error', data: null, error: this.message(error) }),
    });
  }

  async saveQuizMeta(id: string | null, body: UpsertQuizRequest): Promise<string | null> {
    this._saving.set(true);
    this._error.set(null);
    try {
      const quiz = id ? await firstValueFrom(this.api.updateQuiz(id, body)) : await firstValueFrom(this.api.createQuiz(body));
      return quiz.id;
    } catch (error) {
      this._error.set(this.message(error as HttpErrorResponse));
      return null;
    } finally {
      this._saving.set(false);
    }
  }

  async saveQuestion(quizId: string, questionId: string | null, body: UpsertQuestionRequest): Promise<boolean> {
    this._error.set(null);
    try {
      if (questionId) await firstValueFrom(this.api.updateQuestion(questionId, body));
      else await firstValueFrom(this.api.createQuestion(quizId, body));
      this.loadQuiz(quizId);
      return true;
    } catch (error) {
      this._error.set(this.message(error as HttpErrorResponse));
      return false;
    }
  }

  async deleteQuestion(quizId: string, questionId: string): Promise<boolean> {
    this._error.set(null);
    try {
      await firstValueFrom(this.api.deleteQuestion(questionId));
      this.loadQuiz(quizId);
      return true;
    } catch (error) {
      this._error.set(this.message(error as HttpErrorResponse));
      return false;
    }
  }

  moveQuestion(quizId: string, questionId: string, direction: -1 | 1): void {
    const quiz = this._quiz().data;
    if (!quiz) return;
    const questions = [...quiz.questions].sort((a, b) => a.sortOrder - b.sortOrder);
    const index = questions.findIndex((question) => question.id === questionId);
    const target = index + direction;
    if (index < 0 || target < 0 || target >= questions.length) return;
    const first = questions[index];
    const second = questions[target];
    const firstOrder = first.sortOrder;
    first.sortOrder = second.sortOrder;
    second.sortOrder = firstOrder;
    void this.saveQuestion(quizId, first.id, this.toRequest(first));
    void this.saveQuestion(quizId, second.id, this.toRequest(second));
  }

  validateQuiz(body: UpsertQuizRequest): ValidationErrors {
    const errors: ValidationErrors = {};
    if (!body.titleEn?.trim()) errors['titleEn'] = 'English title is required.';
    if (!body.courseId && !body.lessonId) errors['scope'] = 'Choose a course or lesson.';
    if (body.passPercent != null && (body.passPercent < 1 || body.passPercent > 100)) errors['passPercent'] = 'Pass percent must be between 1 and 100.';
    return errors;
  }

  validateQuestion(body: UpsertQuestionRequest): ValidationErrors {
    const errors: ValidationErrors = {};
    if (!body.textEn?.trim()) errors['textEn'] = 'English question text is required.';
    if (!body.options || body.options.length < 2) {
      errors['options'] = 'Add at least two options.';
    } else {
      if (body.correctOptionIndex < 0 || body.correctOptionIndex >= body.options.length) errors['correctOptionIndex'] = 'Choose a valid correct answer.';
      if (body.options.some((option) => !option.en.trim())) errors['optionsEn'] = 'Every option needs English text.';
    }
    return errors;
  }

  normalizeOptions(options: unknown): AcademyQuestionOption[] {
    if (!Array.isArray(options)) return [];
    return options.map((option): AcademyQuestionOption => {
      if (typeof option === 'string') return { en: option, es: option };
      if (option && typeof option === 'object') {
        const value = option as { en?: unknown; es?: unknown };
        return { en: typeof value.en === 'string' ? value.en : '', es: typeof value.es === 'string' ? value.es : '' };
      }
      return { en: '', es: '' };
    });
  }

  private toRequest(question: AdminAcademyQuestion): UpsertQuestionRequest {
    return {
      textEn: question.textEn,
      textEs: question.textEs,
      options: this.normalizeOptions(question.options),
      correctOptionIndex: question.correctOptionIndex,
      explanationEn: question.explanationEn,
      explanationEs: question.explanationEs,
      sortOrder: question.sortOrder,
    };
  }

  private message(error: HttpErrorResponse): string {
    const detail = error.error as { error?: string } | null;
    if (detail?.error) return detail.error;
    if (error.status === 0) return 'Cannot reach the server.';
    if (error.status === 401 || error.status === 403) return 'You are not allowed to do that.';
    return error.message || 'Something went wrong.';
  }
}
