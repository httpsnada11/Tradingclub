import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../../../shared/http/api-client';

export interface OnboardingStepDto {
  id: string;
  order: number;
  title: string;
  description: string;
  route: string;
  isAutoTracked: boolean;
  completed: boolean;
  completedAtUtc: string | null;
}

export interface FirstStepsSummaryDto {
  completedCount: number;
  totalCount: number;
  progressPercent: number;
  steps: OnboardingStepDto[];
}

@Injectable({ providedIn: 'root' })
export class FirstStepsApiClient {
  private readonly api = inject(ApiClient);

  getSummary(): Observable<FirstStepsSummaryDto> {
    return this.api.get<FirstStepsSummaryDto>('/api/first-steps');
  }

  acknowledge(stepId: string): Observable<FirstStepsSummaryDto> {
    return this.api.post<FirstStepsSummaryDto>(
      `/api/first-steps/steps/${encodeURIComponent(stepId)}/acknowledge`,
      {},
    );
  }
}
