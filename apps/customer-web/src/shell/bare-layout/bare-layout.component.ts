import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-bare-layout',
  standalone: true,
  imports: [RouterOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="bare-layout">
      <router-outlet />
    </div>
  `,
  styles: [
    `
      :host {
        display: block;
        min-height: 100dvh;
      }

      .bare-layout {
        min-height: 100dvh;
        background: var(--bg-primary);
        color: var(--text-primary);
      }
    `,
  ],
})
export class BareLayoutComponent {}
