import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AcademyAdminApiService } from './academy-admin-api.service';
import { AdminAcademyCourseListItem } from './academy.types';

@Component({
  selector: 'app-admin-academy-courses',
  standalone: true,
  imports: [RouterLink, DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="academy-admin">
      <div class="academy-admin__head">
        <div>
          <h1>Academy courses</h1>
          <p class="subtitle">Create courses, manage lessons and publish when ready.</p>
        </div>
        <a class="academy-admin__btn academy-admin__btn--primary" routerLink="/academy/courses/new">New course</a>
      </div>

      @if (error()) {
        <div class="academy-admin__alert" role="alert">{{ error() }}</div>
      }

      @switch (status()) {
        @case ('loading') {
          <div class="card" role="status" aria-live="polite">Loading courses...</div>
        }
        @case ('error') {
          <div class="card academy-admin__stack" role="alert">
            <p>We could not load the courses.</p>
            <button type="button" class="academy-admin__btn" (click)="load()">Retry</button>
          </div>
        }
        @default {
          @if (courses().length === 0) {
            <div class="card">No courses yet. Create your first course to get started.</div>
          } @else {
            <div class="table-wrap">
              <table class="table">
                <caption class="academy-admin__sr">Academy courses</caption>
                <thead>
                  <tr>
                    <th scope="col">Title</th>
                    <th scope="col">Level</th>
                    <th scope="col">Status</th>
                    <th scope="col">Lessons</th>
                    <th scope="col">Videos</th>
                    <th scope="col">Updated</th>
                    <th scope="col">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  @for (course of courses(); track course.id) {
                    <tr>
                      <td>
                        <strong>{{ course.titleEn }}</strong>
                        <div class="muted">{{ course.slug }}</div>
                      </td>
                      <td>{{ levelLabel(course.level) }}</td>
                      <td>
                        <span class="badge" [class.badge-success]="course.isPublished" [class.badge-warning]="!course.isPublished">
                          {{ course.isPublished ? 'Published' : 'Draft' }}
                        </span>
                      </td>
                      <td>{{ course.lessonCount }}</td>
                      <td>{{ course.videosAttached }} / {{ course.lessonCount }}</td>
                      <td>{{ course.updatedAtUtc | date: 'short' }}</td>
                      <td>
                        <div class="academy-admin__actions">
                          <a class="academy-admin__btn academy-admin__btn--small" [routerLink]="['/academy/courses', course.id]">Edit</a>
                          <button type="button" class="academy-admin__btn academy-admin__btn--small" (click)="togglePublished(course)">
                            {{ course.isPublished ? 'Unpublish' : 'Publish' }}
                          </button>
                          <button type="button" class="academy-admin__btn academy-admin__btn--small academy-admin__btn--danger" (click)="remove(course)">Delete</button>
                        </div>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        }
      }
    </div>
  `,
  styles: [
    `
      .academy-admin {
        display: flex;
        flex-direction: column;
        gap: 1rem;
      }
      .academy-admin__head {
        display: flex;
        flex-wrap: wrap;
        align-items: flex-start;
        justify-content: space-between;
        gap: 1rem;
      }
      .academy-admin__head h1 {
        margin: 0;
      }
      .academy-admin__stack {
        display: flex;
        flex-direction: column;
        align-items: flex-start;
        gap: 0.75rem;
      }
      .academy-admin__actions {
        display: flex;
        flex-wrap: wrap;
        gap: 0.5rem;
      }
      .academy-admin__btn {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        min-height: 2.5rem;
        padding: 0.45rem 0.85rem;
        border: 1px solid var(--border-subtle);
        border-radius: 0.5rem;
        background: var(--bg-surface);
        color: var(--text-primary);
        font: inherit;
        text-decoration: none;
        cursor: pointer;
      }
      .academy-admin__btn--primary {
        border-color: var(--accent);
        background: color-mix(in srgb, var(--accent) 16%, var(--bg-surface));
        font-weight: 600;
      }
      .academy-admin__btn--small {
        min-height: 2rem;
        padding: 0.25rem 0.6rem;
        font-size: 0.85rem;
      }
      .academy-admin__btn--danger {
        border-color: var(--danger);
        color: var(--danger);
      }
      .academy-admin__alert {
        padding: 0.75rem 1rem;
        border: 1px solid var(--danger);
        border-radius: 0.5rem;
        color: var(--danger);
        background: color-mix(in srgb, var(--danger) 10%, transparent);
      }
      .academy-admin__sr {
        position: absolute;
        width: 1px;
        height: 1px;
        overflow: hidden;
        clip: rect(0 0 0 0);
        white-space: nowrap;
      }
      .badge-success {
        color: var(--success);
        background: color-mix(in srgb, var(--success) 14%, transparent);
      }
      .badge-warning {
        color: var(--warning);
        background: color-mix(in srgb, var(--warning) 14%, transparent);
      }
    `,
  ],
})
export class AcademyCoursesComponent implements OnInit {
  private readonly api = inject(AcademyAdminApiService);

  protected readonly courses = signal<AdminAcademyCourseListItem[]>([]);
  protected readonly status = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly error = signal<string | null>(null);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.status.set('loading');
    this.error.set(null);
    this.api.listCourses().subscribe({
      next: (courses) => {
        this.courses.set([...courses].sort((a, b) => a.sortOrder - b.sortOrder));
        this.status.set('ready');
      },
      error: (error: HttpErrorResponse) => {
        this.error.set(this.message(error));
        this.status.set('error');
      },
    });
  }

  async togglePublished(course: AdminAcademyCourseListItem): Promise<void> {
    if (course.isPublished && !window.confirm(`Unpublish "${course.titleEn}"? Learners will no longer see it.`)) return;
    try {
      await firstValueFrom(this.api.updateCourse(course.id, { isPublished: !course.isPublished }));
      this.load();
    } catch (error) {
      this.error.set(this.message(error as HttpErrorResponse));
    }
  }

  async remove(course: AdminAcademyCourseListItem): Promise<void> {
    if (!window.confirm(`Delete "${course.titleEn}"? This cannot be undone unless learners already have progress.`)) return;
    try {
      await firstValueFrom(this.api.deleteCourse(course.id));
      this.load();
    } catch (error) {
      this.error.set(this.message(error as HttpErrorResponse));
    }
  }

  protected levelLabel(level: string): string {
    if (level === 'advanced') return 'Advanced';
    if (level === 'intermediate') return 'Intermediate';
    return 'Beginner';
  }

  private message(error: HttpErrorResponse): string {
    const detail = error.error as { error?: string } | null;
    return detail?.error ?? (error.status === 0 ? 'Cannot reach the server.' : error.message || 'Something went wrong.');
  }
}
