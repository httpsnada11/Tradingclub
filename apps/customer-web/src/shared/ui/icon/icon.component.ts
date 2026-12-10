import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../i18n/i18n.service';

export type IconName =
  | 'dashboard'
  | 'sparkles'
  | 'calendar'
  | 'journal'
  | 'broker'
  | 'menu'
  | 'search'
  | 'chevron-down'
  | 'chevron-right'
  | 'arrow-right'
  | 'bell'
  | 'sun'
  | 'moon'
  | 'globe'
  | 'clock'
  | 'logout'
  | 'chat'
  | 'close'
  | 'alert'
  | 'youtube'
  | 'check';

const DIRECTIONAL: ReadonlySet<IconName> = new Set<IconName>([
  'chevron-right',
  'arrow-right',
  'logout',
]);

const ICONS: Record<IconName, string[]> = {
  dashboard: [
    'M3 3h7v7H3z',
    'M14 3h7v7h-7z',
    'M3 14h7v7H3z',
    'M14 14h7v7h-7z',
  ],
  sparkles: [
    'M12 3l1.8 4.2L18 9l-4.2 1.8L12 15l-1.8-4.2L6 9l4.2-1.8z',
    'M19 14l.9 2.1L22 17l-2.1.9L19 20l-.9-2.1L16 17l2.1-.9z',
  ],
  calendar: ['M3 5h18v16H3z', 'M3 9h18', 'M8 3v4', 'M16 3v4'],
  journal: ['M5 4h10a3 3 0 0 1 3 3v13H8a3 3 0 0 1-3-3z', 'M5 4v16', 'M9 9h6', 'M9 13h6'],
  broker: ['M3 7h18v13H3z', 'M8 7V5a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2', 'M3 12h18'],
  menu: ['M4 6h16', 'M4 12h16', 'M4 18h16'],
  search: ['M10 4a6 6 0 1 0 0 12 6 6 0 0 0 0-12z', 'M20 20l-4.2-4.2'],
  'chevron-down': ['m6 9 6 6 6-6'],
  'chevron-right': ['m9 6 6 6-6 6'],
  'arrow-right': ['M5 12h14', 'M13 6l6 6-6 6'],
  bell: ['M12 3a5 5 0 0 0-5 5v4l-2 3h14l-2-3V8a5 5 0 0 0-5-5z', 'M10 19a2 2 0 0 0 4 0'],
  sun: [
    'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8z',
    'M12 2v2',
    'M12 20v2',
    'M2 12h2',
    'M20 12h2',
    'M4.9 4.9l1.4 1.4',
    'M17.7 17.7l1.4 1.4',
    'M19.1 4.9l-1.4 1.4',
    'M6.3 17.7l-1.4 1.4',
  ],
  moon: ['M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z'],
  globe: [
    'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z',
    'M3 12h18',
    'M12 3a15 15 0 0 1 0 18',
    'M12 3a15 15 0 0 0 0 18',
  ],
  clock: ['M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z', 'M12 7v5l3 2'],
  logout: ['M15 3h4a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2h-4', 'M10 17l5-5-5-5', 'M15 12H3'],
  chat: ['M4 4h16v12H8l-4 4z'],
  close: ['M6 6l12 12', 'M18 6l-12 12'],
  alert: ['M12 3 2 20h20z', 'M12 9v5', 'M12 17h.01'],
  youtube: ['M3 7h18v10H3z', 'M10 9.5v5l4-2.5z'],
  check: ['M5 12l4 4L19 6'],
};

@Component({
  selector: 'app-icon',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg
      [attr.width]="size()"
      [attr.height]="size()"
      [style.transform]="mirrored() ? 'scaleX(-1)' : null"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      stroke-width="1.8"
      stroke-linecap="round"
      stroke-linejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      @for (path of paths(); track path) {
        <path [attr.d]="path" />
      }
    </svg>
  `,
  styles: [':host { display: inline-flex; line-height: 0; }'],
})
export class IconComponent {
  private readonly i18n = inject(I18nService);

  readonly name = input.required<IconName>();
  readonly size = input(20);

  protected readonly paths = computed(() => ICONS[this.name()] ?? []);
  protected readonly mirrored = computed(() => this.i18n.dir() === 'rtl' && DIRECTIONAL.has(this.name()));
}
