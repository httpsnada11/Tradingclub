import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../i18n/i18n.service';

export type IconName =
  | 'dashboard'
  | 'sparkles'
  | 'calendar'
  | 'journal'
  | 'broker'
  | 'compass'
  | 'bot'
  | 'news'
  | 'users'
  | 'send'
  | 'briefcase'
  | 'gift'
  | 'sigma'
  | 'video'
  | 'ticket'
  | 'share'
  | 'chart'
  | 'trending-up'
  | 'graduation-cap'
  | 'gamepad'
  | 'calculator'
  | 'layers'
  | 'radar'
  | 'lock'
  | 'menu'
  | 'search'
  | 'chevron-down'
  | 'chevron-left'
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
  'chevron-left',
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
  compass: ['M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z', 'm15.5 8.5-2 5-5 2 2-5z'],
  bot: ['M5 8h14v10H5z', 'M9 4h6v4', 'M9 12h.01', 'M15 12h.01', 'M9 15h6'],
  news: ['M4 5h13v14H6a2 2 0 0 1-2-2z', 'M17 8h3v9a2 2 0 0 1-2 2', 'M7 9h7', 'M7 13h7'],
  users: ['M9 4a3 3 0 1 0 0 6 3 3 0 0 0 0-6z', 'M3 20a6 6 0 0 1 12 0', 'M16 4a3 3 0 0 1 0 6', 'M17 14a5 5 0 0 1 4 5'],
  send: ['m22 2-7 20-4-9-9-4z', 'M22 2 11 13'],
  briefcase: ['M3 7h18v13H3z', 'M8 7V5a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2', 'M3 12h18', 'M10 12v2h4v-2'],
  gift: ['M4 9h16v11H4z', 'M2 5h20v4H2z', 'M12 5v15', 'M12 5C10 2 6 3 7 6', 'M12 5c2-3 6-2 5 1'],
  sigma: ['M18 5H6l6 7-6 7h12'],
  video: ['M3 6h12v12H3z', 'm15 10 6-3v10l-6-3z'],
  ticket: ['M3 7h18v4a2 2 0 0 0 0 4v4H3v-4a2 2 0 0 0 0-4z', 'M13 7v2', 'M13 13v2', 'M13 19v2'],
  share: ['M18 3a3 3 0 1 0 0 6 3 3 0 0 0 0-6z', 'M6 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z', 'M18 15a3 3 0 1 0 0 6 3 3 0 0 0 0-6z', 'm8.6 10.5 6.8-4', 'm8.6 13.5 6.8 4'],
  chart: ['M4 4v16h16', 'm7 15 4-4 3 3 5-7'],
  'trending-up': ['m3 17 6-6 4 4 8-8', 'M15 7h6v6'],
  'graduation-cap': ['m2 9 10-5 10 5-10 5z', 'M6 11v5c0 1.7 2.7 3 6 3s6-1.3 6-3v-5', 'M22 9v6'],
  gamepad: ['M6 8h12a4 4 0 0 1 3.9 4.9l-.8 4a2 2 0 0 1-3.4 1L15 16H9l-2.7 1.9a2 2 0 0 1-3.4-1l-.8-4A4 4 0 0 1 6 8z', 'M8 12h2', 'M9 11v2', 'M15 12h.01', 'M17 14h.01'],
  calculator: ['M5 3h14v18H5z', 'M8 6h8v3H8z', 'M8 13h.01', 'M12 13h.01', 'M16 13h.01', 'M8 17h.01', 'M12 17h.01', 'M16 17h.01'],
  layers: ['m12 3 9 5-9 5-9-5z', 'm3 13 9 5 9-5', 'm3 17 9 5 9-5'],
  radar: ['M12 3a9 9 0 1 0 9 9', 'M12 7a5 5 0 1 0 5 5', 'm12 12 7-7'],
  lock: ['M6 11h12v9H6z', 'M8 11V8a4 4 0 0 1 8 0v3'],
  menu: ['M4 6h16', 'M4 12h16', 'M4 18h16'],
  search: ['M10 4a6 6 0 1 0 0 12 6 6 0 0 0 0-12z', 'M20 20l-4.2-4.2'],
  'chevron-down': ['m6 9 6 6 6-6'],
  'chevron-left': ['m15 6-6 6 6 6'],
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
