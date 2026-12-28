import { ModuleRegistry } from '../registry/module-registry';

describe('TradingCalculator module registration', () => {
  it('resolves through ModuleRegistry as available', () => {
    const registry = new ModuleRegistry();
    const manifest = registry.find('trading-calculator');

    expect(manifest).not.toBeNull();
    expect(manifest?.route).toBe('/trading-calculator');
    expect(manifest?.layout).toBe('app-shell');
    expect(manifest?.fullBleed).toBeTrue();
    expect(manifest?.hideFooter).toBeTrue();
    expect(manifest?.enabled).toBeTrue();
    expect(registry.navItems().some((item) => item.id === 'trading-calculator')).toBeTrue();
  });
});
