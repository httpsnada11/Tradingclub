import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { APP_CONFIG } from '../../shared/config/app-config';
import { I18nService } from '../../shared/i18n/i18n.service';
import { IconComponent } from '../../shared/ui/icon/icon.component';

@Component({
  selector: 'app-footer',
  standalone: true,
  imports: [RouterLink, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './footer.component.html',
  styleUrl: './footer.component.css',
})
export class FooterComponent {
  protected readonly config = APP_CONFIG;
  protected readonly i18n = inject(I18nService);
  protected readonly year = new Date().getFullYear();
}
