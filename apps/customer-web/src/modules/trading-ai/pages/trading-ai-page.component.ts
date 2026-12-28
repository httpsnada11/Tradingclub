import { ChangeDetectionStrategy, Component } from '@angular/core';
import { AiDayBriefComponent } from '../../dashboard/components/ai-day-brief/ai-day-brief.component';

@Component({
  selector: 'app-trading-ai-page',
  standalone: true,
  imports: [AiDayBriefComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div style="padding: var(--space-6); max-width: 1120px; margin: 0 auto;">
      <app-ai-day-brief />
    </div>
  `,
})
export class TradingAiPageComponent {}
