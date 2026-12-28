import type { Type } from '@angular/core';
import type { IconName } from '../ui/icon/icon.component';

export type ModuleLayout = 'app-shell' | 'app-shell-immersive' | 'bare';

export interface ModuleManifest {
  id: string;
  route: string;
  nameKey: string;
  descriptionKey: string;
  icon: IconName;
  layout: ModuleLayout;
  order: number;
  fullBleed?: boolean;
  hideFooter?: boolean;
  entitlement?: string;
  permissions?: readonly string[];
  enabled: boolean;
}

export interface ModuleRegistration {
  manifest: ModuleManifest;
  loadComponent: () => Promise<Type<unknown>>;
}
