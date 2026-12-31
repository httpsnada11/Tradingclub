import { expect, test } from '../../fixtures/test';

test('broker renders a seeded MT5 account, quote and open position', async ({ customerPage }) => {
  const now = new Date().toISOString();
  const account = {
    id: '11111111-1111-1111-1111-111111111111',
    nickname: 'E2E Demo',
    apiKeyPrefix: 'e2e123',
    accountLogin: 123456,
    brokerServer: 'E2E Broker',
    accountType: 'Demo',
    currency: 'USD',
    leverage: 100,
    balance: 10000,
    equity: 10050,
    margin: 100,
    freeMargin: 9950,
    floatingProfit: 50,
    isActive: true,
    terminalConnected: true,
    tradeAllowed: true,
    maxLotSize: 10,
    status: 'Running',
    lastHeartbeatAtUtc: now,
    createdAtUtc: now,
  };
  const overview = {
    account,
    totalRealizedPnl: 0,
    closedTradesCount: 0,
    winRatePct: 0,
    profitFactor: null,
    openPositions: [
      {
        id: '22222222-2222-2222-2222-222222222222',
        ticket: 987654,
        symbol: 'EURUSD',
        positionType: 'BUY',
        volume: 0.1,
        priceOpen: 1.1,
        stopLoss: null,
        takeProfit: null,
        priceCurrent: 1.101,
        swap: 0,
        profit: 10,
        comment: 'E2E position',
        openedAtUtc: now,
      },
    ],
    pendingOrders: [],
    quotes: [{ symbol: 'EURUSD', bid: 1.1009, ask: 1.1011, spreadPoints: 2, digits: 4, updatedAtUtc: now }],
    tiltWarning: { level: 'none', consecutiveLosses: 0, minutesSinceLastLoss: null, medianLot: null, isLotEscalated: false, reasons: [] },
    closedTrades: [],
    recentCommands: [],
  };

  await customerPage.route('**/api/accounts/mt5', (route) => route.fulfill({ json: { accounts: [account] } }));
  await customerPage.route('**/api/accounts/mt5/*/overview', (route) => route.fulfill({ json: overview }));
  await customerPage.route('**/api/accounts/mt5/*/bars**', (route) => route.fulfill({ json: [] }));
  await customerPage.route('**/api/accounts/mt5/*/risk-check**', (route) =>
    route.fulfill({ json: { level: 'none', consecutiveLosses: 0, minutesSinceLastLoss: null, medianLot: null, isLotEscalated: false, reasons: [] } }),
  );

  await customerPage.goto('/broker');
  await expect(customerPage.locator('app-broker-page')).toBeVisible();
  await expect(customerPage.getByText('#123456', { exact: true })).toBeVisible();
  await expect(customerPage.getByText('Balance')).toBeVisible();
  await expect(customerPage.getByText('10,000.00', { exact: true })).toBeVisible();
  await expect(customerPage.getByRole('button', { name: /EURUSD/ }).first()).toBeVisible();
  await expect(customerPage.getByText('987654')).toBeVisible();
});
