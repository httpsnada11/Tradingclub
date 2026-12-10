import { ChangeDetectionStrategy, Component } from '@angular/core';

interface GlobeDot {
  cx: number;
  cy: number;
  r: number;
  opacity: number;
}

const SIZE = 240;
const DOT_COUNT = 260;
const GOLDEN_ANGLE = Math.PI * (3 - Math.sqrt(5));

@Component({
  selector: 'app-dotted-globe',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg
      [attr.viewBox]="'0 0 ' + size + ' ' + size"
      class="globe"
      aria-hidden="true"
      focusable="false"
    >
      <circle class="globe-ring" [attr.cx]="center" [attr.cy]="center" [attr.r]="radius" />
      @for (dot of dots; track $index) {
        <circle
          class="globe-dot"
          [attr.cx]="dot.cx"
          [attr.cy]="dot.cy"
          [attr.r]="dot.r"
          [attr.opacity]="dot.opacity"
        />
      }
    </svg>
  `,
  styles: [
    `
      :host {
        display: inline-flex;
      }

      .globe {
        width: 100%;
        height: auto;
        max-width: 280px;
      }

      .globe-ring {
        fill: none;
        stroke: color-mix(in srgb, var(--accent) 28%, transparent);
        stroke-width: 1;
        stroke-dasharray: 2 6;
      }

      .globe-dot {
        fill: var(--accent);
      }
    `,
  ],
})
export class DottedGlobeComponent {
  protected readonly size = SIZE;
  protected readonly center = SIZE / 2;
  protected readonly radius = SIZE / 2 - 14;
  protected readonly dots: GlobeDot[] = createDots();

  constructor() {
    this.dots.sort((a, b) => a.opacity - b.opacity);
  }
}

function createDots(): GlobeDot[] {
  const center = SIZE / 2;
  const radius = SIZE / 2 - 14;
  const dots: GlobeDot[] = [];

  for (let index = 0; index < DOT_COUNT; index += 1) {
    const t = (index + 0.5) / DOT_COUNT;
    const inclination = Math.acos(1 - 2 * t);
    const azimuth = GOLDEN_ANGLE * index;

    const x = Math.sin(inclination) * Math.cos(azimuth);
    const y = Math.cos(inclination);
    const z = Math.sin(inclination) * Math.sin(azimuth);

    dots.push({
      cx: center + x * radius,
      cy: center + y * radius,
      r: Math.max(0.4, 1.1 + z * 0.6),
      opacity: 0.18 + ((z + 1) / 2) * 0.62,
    });
  }

  return dots;
}
