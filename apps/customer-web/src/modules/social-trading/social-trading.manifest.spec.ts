import { ModuleRegistry } from '../registry/module-registry';
import { SOCIAL_TRADING_MANIFEST } from './social-trading.manifest';

describe('SocialTrading module registration', () => {
  it('resolves through ModuleRegistry as available with immersive app-shell layout', () => {
    const registry = new ModuleRegistry();
    const manifest = registry.find('social-trading');

    expect(manifest).not.toBeNull();
    expect(manifest?.route).toBe('/social-trading');
    expect(manifest?.layout).toBe('app-shell-immersive');
    expect(manifest?.fullBleed).toBeTrue();
    expect(manifest?.hideFooter).toBeTrue();
    expect(manifest?.enabled).toBeTrue();
    expect(registry.navItems().some((item) => item.id === 'social-trading')).toBeTrue();
  });

  it('manifest declares immersive layout (no footer)', () => {
    expect(SOCIAL_TRADING_MANIFEST.layout).toBe('app-shell-immersive');
    expect(SOCIAL_TRADING_MANIFEST.fullBleed).toBeTrue();
    expect(SOCIAL_TRADING_MANIFEST.hideFooter).toBeTrue();
  });
});

