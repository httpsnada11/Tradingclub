import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ModulePlaceholderComponent } from '../../../shared/ui/placeholder/module-placeholder.component';

@Component({
  selector: 'app-trading-calculator-page',
  standalone: true,
  imports: [ModulePlaceholderComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-module-placeholder
      icon="calculator"
      titleKey="module.trading-calculator.name"
      descriptionKey="module.trading-calculator.description"
    />
  `,
})
export class TradingCalculatorPageComponent {}
