import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'app-skeleton',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span
      class="skeleton"
      [style.height]="height()"
      [style.width]="width()"
      [style.border-radius]="radius()"
      aria-hidden="true"
    ></span>
  `,
  styles: [
    `
      :host {
        display: block;
        width: 100%;
      }

      .skeleton {
        display: block;
        background: linear-gradient(
          90deg,
          color-mix(in srgb, var(--bg-elevated) 92%, transparent) 0%,
          color-mix(in srgb, var(--border-subtle) 70%, var(--bg-elevated)) 50%,
          color-mix(in srgb, var(--bg-elevated) 92%, transparent) 100%
        );
        background-size: 200% 100%;
        animation: shimmer 1.4s ease-in-out infinite;
      }

      @keyframes shimmer {
        0% {
          background-position: 200% 0;
        }
        100% {
          background-position: -200% 0;
        }
      }
    `,
  ],
})
export class SkeletonComponent {
  readonly height = input('16px');
  readonly width = input('100%');
  readonly radius = input('8px');
}
