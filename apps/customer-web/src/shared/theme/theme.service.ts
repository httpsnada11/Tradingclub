import { DOCUMENT } from '@angular/common';
import { Injectable, effect, inject, signal } from '@angular/core';

export type ThemeName = 'tokyo-night' | 'tokyo-night-light';

const STORAGE_KEY = 'tc.theme';
const THEMES: readonly ThemeName[] = ['tokyo-night', 'tokyo-night-light'];

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly document = inject(DOCUMENT);
  private readonly _theme = signal<ThemeName>(this.readInitialTheme());

  readonly theme = this._theme.asReadonly();

  constructor() {
    effect(() => {
      this.document.documentElement.setAttribute('data-theme', this._theme());
    });
  }

  toggle(): void {
    const next = this._theme() === 'tokyo-night' ? 'tokyo-night-light' : 'tokyo-night';
    this._theme.set(next);

    try {
      localStorage.setItem(STORAGE_KEY, next);
    } catch {
      // Storage can be unavailable; the theme still applies.
    }
  }

  private readInitialTheme(): ThemeName {
    try {
      const stored = localStorage.getItem(STORAGE_KEY);
      if (stored && THEMES.includes(stored as ThemeName)) {
        return stored as ThemeName;
      }
    } catch {
      // Ignore storage access errors.
    }

    if (typeof window !== 'undefined' && window.matchMedia?.('(prefers-color-scheme: light)').matches) {
      return 'tokyo-night-light';
    }

    return 'tokyo-night';
  }
}
