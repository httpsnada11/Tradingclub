import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ModuleRegistry } from '../../../registry/module-registry';
import { I18nService } from '../../../../shared/i18n/i18n.service';
import { IconComponent, IconName } from '../../../../shared/ui/icon/icon.component';

interface FeatureCard {
  moduleId: string;
  icon: IconName;
  titleKey: string;
  descriptionKey: string;
  ctaKey: string;
}

const FEATURE_CARDS: readonly FeatureCard[] = [
  {
    moduleId: 'trading-ai',
    icon: 'sparkles',
    titleKey: 'module.trading-ai.name',
    descriptionKey: 'dashboard.features.tradingAi.subtitle',
    ctaKey: 'dashboard.features.tradingAi.cta',
  },
  {
    moduleId: 'calendar',
    icon: 'calendar',
    titleKey: 'module.calendar.name',
    descriptionKey: 'dashboard.features.calendar.subtitle',
    ctaKey: 'dashboard.features.calendar.cta',
  },
  {
    moduleId: 'journal',
    icon: 'journal',
    titleKey: 'module.journal.name',
    descriptionKey: 'dashboard.features.journal.subtitle',
    ctaKey: 'dashboard.features.journal.cta',
  },
];

@Component({
  selector: 'app-feature-cards',
  standalone: true,
  imports: [RouterLink, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './feature-cards.component.html',
  styleUrl: './feature-cards.component.css',
})
export class FeatureCardsComponent {
  private readonly registry = inject(ModuleRegistry);
  protected readonly i18n = inject(I18nService);

  protected readonly cards = FEATURE_CARDS;

  protected linkFor(moduleId: string): string {
    return this.registry.routeFor(moduleId) ?? '/';
  }
}
