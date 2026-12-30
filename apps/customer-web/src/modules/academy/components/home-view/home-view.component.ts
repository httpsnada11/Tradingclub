import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { SkeletonComponent } from '../../../../shared/ui/skeleton/skeleton.component';
import { StateMessageComponent } from '../../../../shared/ui/state-message/state-message.component';
import { AcademyFacade } from '../../academy.facade';
import { AcademyContentService } from '../../i18n/academy-content.service';

@Component({
  selector: 'app-academy-home-view',
  standalone: true,
  imports: [SkeletonComponent, StateMessageComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (facade.homeState().status) {
      @case ('loading') {
        <div class="academy__skeleton-stack" aria-busy="true">
          <app-skeleton height="140px" radius="16px" />
          <div class="academy__stats">
            <app-skeleton height="110px" radius="16px" />
            <app-skeleton height="110px" radius="16px" />
            <app-skeleton height="110px" radius="16px" />
          </div>
          <app-skeleton height="180px" radius="16px" />
        </div>
      }
      @case ('error') {
        <app-state-message
          tone="error"
          [title]="t('academy.error.title')"
          [message]="t('academy.error.message')"
          [actionLabel]="t('academy.error.retry')"
          (action)="facade.loadHome()"
        />
      }
      @default {
        @if (home; as data) {
          <section class="academy__section">
            @if (data.continueLearning; as next) {
              <div class="academy__card academy__continue">
                <div class="academy__continue-top">
                  <div class="academy__continue-body">
                    <p class="academy__eyebrow">{{ t('academy.home.continueLabel') }}</p>
                    <h2 class="academy__title">{{ next.courseTitle }}</h2>
                    <p class="academy__muted">{{ next.lessonTitle }}</p>
                    <p class="academy__small">{{ t('academy.home.progress', { done: courseDone(next.courseSlug), total: courseTotal(next.courseSlug) }) }}</p>
                    <div class="academy__progress" role="progressbar" [attr.aria-valuenow]="courseDone(next.courseSlug)" [attr.aria-valuemin]="0" [attr.aria-valuemax]="courseTotal(next.courseSlug) || 1" [attr.aria-label]="next.lessonTitle">
                      <div class="academy__progress-fill" [style.width.%]="coursePercent(next.courseSlug)"></div>
                    </div>
                  </div>
                  <button type="button" class="academy__btn academy__btn--primary" (click)="facade.navigate({ kind: 'lesson', lessonId: next.lessonId, courseSlug: next.courseSlug })">
                    {{ next.positionSeconds > 0 ? t('academy.home.continue') : t('academy.home.start') }}
                  </button>
                </div>
              </div>
            } @else {
              <app-state-message
                [title]="t('academy.empty.title')"
                [message]="t('academy.empty.message')"
                [actionLabel]="t('academy.nav.courses')"
                (action)="facade.navigate({ kind: 'courses' })"
              />
            }
          </section>

          <div class="academy__stats">
            <div class="academy__card">
              <h3 class="academy__section-title">{{ t('academy.home.streak') }}</h3>
              <p class="academy__stat-value">{{ t('academy.home.streakDays', { count: data.streakDays }) }}</p>
              <div class="academy__dots" role="img" [attr.aria-label]="t('academy.home.streak')">
                @for (day of facade.last7Days(); track day.date) {
                  <span class="academy__dot" [class.is-active]="day.active" [attr.title]="day.date"></span>
                }
              </div>
            </div>

            <div class="academy__card">
              <h3 class="academy__section-title">{{ t('academy.home.points') }}</h3>
              <p class="academy__stat-value">{{ data.pointsTotal }}</p>
              <p class="academy__small">{{ t('academy.home.todayGain', { count: data.pointsToday }) }}</p>
              <div class="academy__spark" aria-hidden="true">
                @for (point of sparkPoints; track point.date) {
                  <span class="academy__spark-bar" [style.height.%]="point.height"></span>
                }
              </div>
            </div>

            <div class="academy__card">
              <h3 class="academy__section-title">{{ t('academy.home.coursesCompleted') }}</h3>
              <p class="academy__stat-value">{{ t('academy.home.of', { done: data.coursesCompleted, total: data.coursesTotal }) }}</p>
              <div class="academy__segment" role="img" [attr.aria-label]="t('academy.home.coursesCompleted')">
                @for (part of segmentParts; track $index) {
                  <span class="academy__segment-part" [class.is-done]="$index < data.coursesCompleted"></span>
                }
              </div>
            </div>
          </div>

          <section class="academy__section">
            <h2 class="academy__section-title">{{ t('academy.home.missions') }}</h2>
            @switch (facade.missionsState().status) {
              @case ('loading') {
                <div class="academy__skeleton-stack" aria-busy="true">
                  <app-skeleton height="68px" radius="12px" />
                  <app-skeleton height="68px" radius="12px" />
                </div>
              }
              @case ('error') {
                <app-state-message tone="error" [title]="t('academy.error.title')" [message]="t('academy.error.message')" [actionLabel]="t('academy.error.retry')" (action)="facade.loadMissions()" />
              }
              @default {
                @if (facade.missionsState().data; as missions) {
                  @if (missions.length === 0) {
                    <app-state-message [title]="t('academy.empty.title')" [message]="t('academy.empty.message')" />
                  } @else {
                    <div class="academy__missions">
                      @for (mission of missions; track mission.code) {
                        <div class="academy__mission">
                          <div class="academy__mission-body">
                            <h3 class="academy__title">{{ mission.title }}</h3>
                            <p class="academy__muted">{{ mission.description }}</p>
                            <p class="academy__small">
                              {{ t('academy.home.missionProgress', { current: mission.progress, target: mission.target }) }}
                              · {{ mission.points }} pts
                            </p>
                            @if (facade.claimError() && facade.claimingCode() === null) {
                              <p class="academy__notice" role="alert">{{ facade.claimError() }}</p>
                            }
                          </div>
                          <button
                            type="button"
                            class="academy__btn"
                            [class.academy__btn--primary]="mission.eligible && !mission.claimed"
                            [disabled]="mission.claimed || !mission.eligible || facade.claimingCode() === mission.code"
                            [attr.aria-label]="mission.claimed ? t('academy.home.claimed') : t('academy.home.claim') + ' ' + mission.title"
                            (click)="facade.claimMission(mission.code)"
                          >
                            {{ mission.claimed ? t('academy.home.claimed') : mission.eligible ? t('academy.home.claim') : t('academy.home.locked') }}
                          </button>
                        </div>
                      }
                    </div>
                  }
                }
              }
            }
          </section>

          <section class="academy__section">
            <h2 class="academy__section-title">{{ t('academy.home.pointsChart') }}</h2>
            <p class="academy__small">{{ t('academy.home.dailyGoal', { points: data.dailyGoalPoints }) }}</p>
            <div class="academy__chart" role="img" [attr.aria-label]="t('academy.home.pointsChart')">
              @for (bar of chartBars; track bar.date) {
                <div class="academy__chart-col">
                  <div class="academy__chart-bar-wrap">
                    <div class="academy__chart-goal" [style.bottom.%]="goalPercent"></div>
                    <div class="academy__chart-bar" [style.height.%]="bar.height" [attr.title]="bar.date + ': ' + bar.points"></div>
                  </div>
                  <span class="academy__chart-day">{{ bar.label }}</span>
                </div>
              }
            </div>
          </section>

          <section class="academy__section">
            <h2 class="academy__section-title">{{ t('academy.home.otherCourses') }}</h2>
            @if (facade.otherCourses().length > 0) {
              <div class="academy__course-list">
                @for (course of facade.otherCourses(); track course.id) {
                  <div class="academy__course-card">
                    <div class="academy__cover" aria-hidden="true">{{ course.title.slice(0, 1) }}</div>
                    <div class="academy__course-body">
                      <h3 class="academy__title">{{ course.title }}</h3>
                      <p class="academy__small">{{ t('academy.home.progress', { done: course.completedLessons, total: course.lessonCount }) }}</p>
                      <div class="academy__progress" role="progressbar" [attr.aria-valuenow]="course.completedLessons" [attr.aria-valuemin]="0" [attr.aria-valuemax]="course.lessonCount || 1" [attr.aria-label]="course.title">
                        <div class="academy__progress-fill" [style.width.%]="percent(course.completedLessons, course.lessonCount)"></div>
                      </div>
                      <div class="academy__course-actions">
                        <button type="button" class="academy__btn" (click)="facade.navigate({ kind: 'course', slug: course.slug })">{{ t('academy.courses.open') }}</button>
                      </div>
                    </div>
                  </div>
                }
              </div>
            } @else {
              <app-state-message [title]="t('academy.empty.title')" [message]="t('academy.empty.message')" />
            }
          </section>

          <section class="academy__section">
            <h2 class="academy__section-title">{{ t('academy.home.certificates') }}</h2>
            @switch (facade.certificatesState().status) {
              @case ('loading') {
                <app-skeleton height="64px" radius="12px" />
              }
              @case ('error') {
                <app-state-message tone="error" [title]="t('academy.error.title')" [message]="t('academy.error.message')" [actionLabel]="t('academy.error.retry')" (action)="facade.loadCertificates()" />
              }
              @default {
                @if (facade.certificatesState().data; as certs) {
                  @if (certs.length === 0) {
                    <app-state-message [title]="t('academy.empty.title')" [message]="t('academy.home.noCertificates')" />
                  } @else {
                    <div class="academy__cert-list">
                      @for (cert of certs; track cert.id) {
                        <div class="academy__cert-row">
                          <div class="academy__mission-body">
                            <h3 class="academy__title">{{ cert.courseTitle || cert.courseSlug }}</h3>
                            <p class="academy__small">{{ cert.publicCode }} · {{ cert.issuedAtUtc.slice(0, 10) }}</p>
                          </div>
                          <div class="academy__course-actions">
                            <button type="button" class="academy__btn" (click)="facade.downloadCertificatePdf(cert.publicCode)" [disabled]="facade.pdfLoadingCode() === cert.publicCode">
                              {{ facade.pdfLoadingCode() === cert.publicCode ? t('academy.certificate.downloading') : t('academy.certificate.downloadPdf') }}
                            </button>
                            <button type="button" class="academy__btn" (click)="facade.navigate({ kind: 'certificate', code: cert.publicCode })">{{ t('academy.home.viewCertificate') }}</button>
                          </div>
                        </div>
                      }
                    </div>
                    @if (facade.pdfError()) {
                      <div class="academy__notice" role="alert">
                        <p class="academy__muted">{{ t('academy.certificate.downloadError') }}</p>
                        <button type="button" class="academy__btn" (click)="facade.downloadCertificatePdf(facade.pdfErrorCode() || '')">{{ t('academy.error.retry') }}</button>
                      </div>
                    }
                  }
                }
              }
            }
          </section>
        }
      }
    }
  `,
})
export class AcademyHomeViewComponent {
  protected readonly facade = inject(AcademyFacade);
  protected readonly content = inject(AcademyContentService);

  protected t = (key: Parameters<AcademyContentService['t']>[0], params?: Record<string, string | number>) =>
    this.content.t(key, params);

  protected get home() {
    return this.facade.homeState().data;
  }

  protected get chartBars() {
    const days = this.home?.pointsLast14Days ?? [];
    const max = Math.max(this.home?.dailyGoalPoints ?? 1, ...days.map((day) => day.points), 1);
    return days.map((day) => ({
      date: day.date,
      points: day.points,
      height: Math.round((day.points / max) * 100),
      label: day.date.slice(8, 10),
    }));
  }

  protected get goalPercent() {
    const days = this.home?.pointsLast14Days ?? [];
    const max = Math.max(this.home?.dailyGoalPoints ?? 1, ...days.map((day) => day.points), 1);
    return Math.round(((this.home?.dailyGoalPoints ?? 0) / max) * 100);
  }

  protected get sparkPoints() {
    const days = (this.home?.pointsLast14Days ?? []).slice(-7);
    const max = Math.max(1, ...days.map((day) => day.points));
    return days.map((day) => ({ date: day.date, height: Math.max(6, Math.round((day.points / max) * 100)) }));
  }

  protected get segmentParts() {
    return Array.from({ length: Math.max(1, this.home?.coursesTotal ?? 0) });
  }

  protected courseDone(slug: string): number {
    return this.facade.coursesState().data?.find((course) => course.slug === slug)?.completedLessons ?? 0;
  }

  protected courseTotal(slug: string): number {
    return this.facade.coursesState().data?.find((course) => course.slug === slug)?.lessonCount ?? 0;
  }

  protected coursePercent(slug: string): number {
    return this.percent(this.courseDone(slug), this.courseTotal(slug));
  }

  protected percent(done: number, total: number): number {
    return total > 0 ? Math.min(100, Math.round((done / total) * 100)) : 0;
  }
}
