import { effect, inject, Injectable } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { APP_CONFIG } from '../config/app-config';
import { I18nService } from './i18n.service';

/**
 * Keeps the browser title translated and in sync with the active language,
 * instead of using the manifest's static English name.
 */
@Injectable({ providedIn: 'root' })
export class I18nTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);
  private readonly i18n = inject(I18nService);
  private lastSnapshot: RouterStateSnapshot | null = null;

  constructor() {
    super();
    effect(() => {
      this.i18n.language();
      if (this.lastSnapshot) {
        this.applyTitle(this.lastSnapshot);
      }
    });
  }

  override updateTitle(snapshot: RouterStateSnapshot): void {
    this.lastSnapshot = snapshot;
    this.applyTitle(snapshot);
  }

  private applyTitle(snapshot: RouterStateSnapshot): void {
    let node = snapshot.root;
    let moduleId: string | undefined;

    while (node.firstChild) {
      node = node.firstChild;
    }

    let current: typeof node | null = node;
    while (current) {
      const id = current.data?.['moduleId'];
      if (typeof id === 'string') {
        moduleId = id;
        break;
      }
      current = current.parent;
    }

    const name = moduleId
      ? this.i18n.t(`module.${moduleId}.name`, undefined, this.buildTitle(snapshot))
      : this.buildTitle(snapshot);

    this.title.setTitle(name ? `${name} · ${APP_CONFIG.appName}` : APP_CONFIG.appName);
  }
}
