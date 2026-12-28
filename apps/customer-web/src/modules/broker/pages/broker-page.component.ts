import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  ChartLevelDto,
  JournalCoachCard,
  MarketBarDto,
  Mt5AccountDto,
  Mt5ApiClient,
  OpenPositionDto,
  PendingOrderDto,
  PreTradeTiltRiskDto,
  ProposedOrderDraftDto,
  SymbolQuoteDto,
  TradeAction,
  TradeCommandDto,
} from '../../../shared/mt5/mt5-api.client';
import { Mt5StateService } from '../../../shared/mt5/mt5-state.service';
import { IconComponent } from '../../../shared/ui/icon/icon.component';
import { Mt5AiCopilotComponent } from '../components/mt5-ai-copilot.component';
import { Mt5CandlestickChartComponent } from '../components/mt5-candlestick-chart.component';

type WorkspaceTab = 'trade' | 'accounts' | 'history';
type BlotterTab = 'positions' | 'pending' | 'log' | 'closed';
type OrderMode = 'market' | 'pending';

@Component({
  selector: 'app-broker-page',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterLink,
    IconComponent,
    Mt5CandlestickChartComponent,
    Mt5AiCopilotComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="term">
      @if (!state.activeAccount()) {
        <section class="panel empty-state">
          <h1>MT5 Trading Terminal</h1>
          <p class="muted">Connect a Demo or Real MT5 terminal to stream live quotes, real H1 candlesticks, one-click web trading, and AI coaching.</p>
          <a routerLink="/connect-mt5" class="btn primary">+ Connect MT5 Account</a>
        </section>
      } @else {
        @if (state.activeAccount(); as acc) {
          <!-- Compact Account & Navigation Top Strip -->
          <header class="term-bar panel">
            <div class="acct-meta">
              <span class="dot" [attr.data-status]="acc.status"></span>
              <strong>#{{ acc.accountLogin ?? 'Pending' }}</strong>
              <span class="badge" [attr.data-type]="acc.accountType">{{ acc.accountType }}</span>
              <span class="muted hide-sm">{{ acc.brokerServer || 'Waiting' }}</span>
            </div>

            <div class="metrics-strip">
              <div class="m"><label>Balance</label><span>{{ acc.balance | number:'1.2-2' }}</span></div>
              <div class="m"><label>Equity</label><span>{{ acc.equity | number:'1.2-2' }}</span></div>
              <div class="m hide-md"><label>Margin</label><span>{{ acc.margin | number:'1.2-2' }}</span></div>
              <div class="m"><label>Free</label><span>{{ acc.freeMargin | number:'1.2-2' }}</span></div>
              <div class="m"><label>Float P/L</label><span [class.pos]="acc.floatingProfit >= 0" [class.neg]="acc.floatingProfit < 0">{{ acc.floatingProfit | number:'1.2-2' }}</span></div>
              <div class="m hide-md"><label>Lev</label><span>1:{{ acc.leverage }}</span></div>
              <div class="m"><label>Algo</label><span [class.pos]="acc.tradeAllowed" [class.neg]="!acc.tradeAllowed">{{ acc.tradeAllowed ? 'ON' : 'OFF' }}</span></div>
            </div>

            <div class="bar-right">
              <div class="seg" role="tablist">
                <button type="button" [class.on]="tab() === 'trade'" (click)="tab.set('trade')">Terminal</button>
                <button type="button" [class.on]="tab() === 'accounts'" (click)="tab.set('accounts')">Accounts ({{ state.accounts().length }})</button>
                <button type="button" [class.on]="tab() === 'history'" (click)="tab.set('history')">AI Coach</button>
              </div>
              <a routerLink="/connect-mt5" class="btn tiny primary">+ Connect</a>
            </div>
          </header>

          @if (toast(); as t) {
            <div class="toast" [attr.data-tone]="t.tone" role="status">
              <span>{{ t.text }}</span>
              <button type="button" class="x-btn" (click)="toast.set(null)">×</button>
            </div>
          }

          @if (tab() === 'trade') {
            <!-- 3-Column Pro Trading Workspace -->
            <div class="desk" [class.with-cop]="copilotOpen()">
              <!-- Left Rail: Market Watch -->
              <aside class="panel rail-watch">
                <div class="rail-hd">
                  <span>Market Watch</span>
                  <span class="muted">{{ filteredQuotes().length }}</span>
                </div>
                <input class="search" [ngModel]="symbolSearch()" (ngModelChange)="symbolSearch.set($event)" placeholder="Search symbol..." />
                <div class="watch-cols"><span>Symbol</span><span>Bid</span><span>Ask</span></div>
                <div class="watch-list">
                  @if (filteredQuotes().length === 0) {
                    <div class="empty-mini">Waiting for live MT5 quotes…</div>
                  } @else {
                    @for (q of filteredQuotes(); track q.symbol) {
                      <button
                        type="button"
                        class="w-row"
                        [class.on]="orderSymbol().toUpperCase() === q.symbol.toUpperCase()"
                        (click)="selectSymbol(q.symbol)"
                      >
                        <div class="w-sym">
                          <strong>{{ q.symbol }}</strong>
                          <small>{{ q.spreadPoints }} pts</small>
                        </div>
                        <span class="mono neg">{{ q.bid | number:'1.' + q.digits + '-' + q.digits }}</span>
                        <span class="mono pos">{{ q.ask | number:'1.' + q.digits + '-' + q.digits }}</span>
                      </button>
                    }
                  }
                </div>
              </aside>

              <!-- Center Stage: Real MT5 Candlestick Chart -->
              <section class="panel chart-stage">
                <div class="chart-toolbar">
                  <div class="ct-left">
                    <span class="tf-pill active">H1</span>
                    <button type="button" class="btn tiny" (click)="showOverlays.set(!showOverlays())">
                      {{ showOverlays() ? 'Hide Levels' : 'Show Levels' }}
                    </button>
                    <button type="button" class="btn tiny" (click)="loadBars(orderSymbol())">Reload Bars</button>
                    <button type="button" class="btn tiny" [class.primary]="copilotOpen()" (click)="copilotOpen.set(!copilotOpen())">
                      <app-icon name="sparkles" [size]="12" />
                      <span>AI Copilot</span>
                    </button>
                  </div>
                  <span class="muted small">Click chart to fill pending price</span>
                </div>
                <app-mt5-candlestick-chart
                  [symbol]="orderSymbol().toUpperCase() || 'EURUSD'"
                  timeframe="H1"
                  [bars]="chartBars()"
                  [quote]="activeQuote()"
                  [positions]="symbolPositions()"
                  [pendingOrders]="symbolPendingOrders()"
                  [aiLevels]="aiLevels()"
                  [showOverlays]="showOverlays()"
                  (priceClicked)="onChartPrice($event)"
                />
              </section>

              <!-- Right Rail: Exness/cTrader Style Order Ticket -->
              <aside class="panel rail-ticket">
                <div class="rail-hd">
                  <strong>{{ orderSymbol().toUpperCase() || 'SYMBOL' }}</strong>
                  <span class="badge" [attr.data-type]="acc.accountType">{{ acc.accountType }}</span>
                </div>

                @if (disabledReason(); as reason) {
                  <div class="warn-strip">{{ reason }}</div>
                }

                <div class="seg full">
                  <button type="button" [class.on]="orderMode() === 'market'" (click)="setMode('market')">Market</button>
                  <button type="button" [class.on]="orderMode() === 'pending'" (click)="setMode('pending')">Pending</button>
                </div>

                <!-- Side-by-Side Live SELL / BUY Quote Execution Boxes -->
                <div class="quotes-dual">
                  <button
                    type="button"
                    class="qbox sell"
                    [class.sel]="isSellSide()"
                    (click)="pickSide('sell')"
                  >
                    <small>SELL</small>
                    <strong>{{ activeQuote() ? fmtQuote(activeQuote()!.bid, activeQuote()!.digits) : '—' }}</strong>
                  </button>
                  <span class="sp-mid">{{ activeQuote() ? activeQuote()!.spreadPoints : '—' }}<small>pts</small></span>
                  <button
                    type="button"
                    class="qbox buy"
                    [class.sel]="!isSellSide()"
                    (click)="pickSide('buy')"
                  >
                    <small>BUY</small>
                    <strong>{{ activeQuote() ? fmtQuote(activeQuote()!.ask, activeQuote()!.digits) : '—' }}</strong>
                  </button>
                </div>

                @if (orderMode() === 'pending') {
                  <div class="pending-grid">
                    <button type="button" class="chip" [class.on]="orderAction() === 'BUY_LIMIT'" (click)="orderAction.set('BUY_LIMIT')">Buy Limit</button>
                    <button type="button" class="chip" [class.on]="orderAction() === 'SELL_LIMIT'" (click)="orderAction.set('SELL_LIMIT')">Sell Limit</button>
                    <button type="button" class="chip" [class.on]="orderAction() === 'BUY_STOP'" (click)="orderAction.set('BUY_STOP')">Buy Stop</button>
                    <button type="button" class="chip" [class.on]="orderAction() === 'SELL_STOP'" (click)="orderAction.set('SELL_STOP')">Sell Stop</button>
                  </div>
                  <label class="fld">
                    <span>Entry Price</span>
                    <input type="number" step="0.00001" class="inp mono" [ngModel]="orderPrice()" (ngModelChange)="orderPrice.set($event)" placeholder="Click chart or quote" />
                  </label>
                }

                <label class="fld">
                  <span>Symbol</span>
                  <input class="inp" [ngModel]="orderSymbol()" (ngModelChange)="onSymbolTyped($event)" placeholder="EURUSD" />
                </label>

                <div class="fld">
                  <span>Volume (lots · max {{ acc.maxLotSize }})</span>
                  <div class="vol-step">
                    <button type="button" (click)="nudgeVol(-0.01)">−</button>
                    <input type="number" step="0.01" min="0.01" class="inp mono center" [ngModel]="orderVolume()" (ngModelChange)="onVolumeChange(+$event)" />
                    <button type="button" (click)="nudgeVol(0.01)">+</button>
                  </div>
                  <div class="lot-chips">
                    @for (l of quickLots; track l) {
                      <button type="button" class="chip" [class.on]="orderVolume() === l" (click)="onVolumeChange(l)">{{ l }}</button>
                    }
                  </div>
                </div>

                <div class="sltp-row">
                  <label class="fld">
                    <span>Stop Loss</span>
                    <input type="number" step="0.00001" class="inp mono" [ngModel]="orderSl()" (ngModelChange)="orderSl.set($event)" placeholder="Optional" />
                  </label>
                  <label class="fld">
                    <span>Take Profit</span>
                    <input type="number" step="0.00001" class="inp mono" [ngModel]="orderTp()" (ngModelChange)="orderTp.set($event)" placeholder="Optional" />
                  </label>
                </div>

                <label class="fld">
                  <span>Comment</span>
                  <input class="inp" [ngModel]="orderComment()" (ngModelChange)="orderComment.set($event)" placeholder="TradingClub Web" />
                </label>

                @if (effectiveTilt(); as tilt) {
                  @if (tilt.level !== 'none') {
                    <div class="tilt-strip" [attr.data-level]="tilt.level">
                      <strong>{{ tilt.level === 'high' ? 'Tilt Alert:' : 'Caution:' }}</strong>
                      {{ tilt.reasons.join(' · ') }}
                    </div>
                  }
                }

                <button type="button" class="btn tiny" style="width:100%" (click)="openAiCheck()">
                  <app-icon name="sparkles" [size]="12" />
                  <span>AI Pre-Trade Check</span>
                </button>
                <button
                  type="button"
                  class="btn exec"
                  [ngClass]="isSellSide() ? 'sell' : 'buy'"
                  [disabled]="!!disabledReason() || submitting()"
                  (click)="openConfirmOrder()"
                >
                  {{ orderAction().replace('_', ' ') }} {{ orderVolume() }} {{ orderSymbol().toUpperCase() }}
                </button>
              </aside>

              @if (copilotOpen()) {
                <app-mt5-ai-copilot
                  #copilotRef
                  [accountId]="acc.id"
                  [symbol]="orderSymbol().toUpperCase() || 'EURUSD'"
                  [ticketDraft]="ticketDraftSnapshot()"
                  (closed)="copilotOpen.set(false)"
                  (plotLevels)="aiLevels.set($event); showOverlays.set(true)"
                  (applyDraft)="onApplyDraft($event)"
                />
              }
            </div>

            <!-- Bottom Tabbed Blotter Dock (MT5 Toolbox style) -->
            <section class="panel blotter">
              <div class="blotter-hd">
                <div class="btabs">
                  <button type="button" [class.on]="blotter() === 'positions'" (click)="blotter.set('positions')">Positions ({{ state.overview()?.openPositions?.length ?? 0 }})</button>
                  <button type="button" [class.on]="blotter() === 'pending'" (click)="blotter.set('pending')">Pending ({{ state.overview()?.pendingOrders?.length ?? 0 }})</button>
                  <button type="button" [class.on]="blotter() === 'log'" (click)="blotter.set('log')">Order Log ({{ state.overview()?.recentCommands?.length ?? 0 }})</button>
                  <button type="button" [class.on]="blotter() === 'closed'" (click)="blotter.set('closed')">History ({{ state.overview()?.closedTradesCount ?? 0 }})</button>
                </div>
                <div class="blotter-meta">
                  <span class="small muted">Float P/L:</span>
                  <strong class="mono" [class.pos]="acc.floatingProfit >= 0" [class.neg]="acc.floatingProfit < 0">{{ acc.floatingProfit | number:'1.2-2' }} {{ acc.currency }}</strong>
                  <button type="button" class="btn tiny" (click)="refreshAll()">Refresh</button>
                </div>
              </div>

              <div class="tbl-wrap">
                @if (blotter() === 'positions') {
                  @if ((state.overview()?.openPositions?.length ?? 0) === 0) {
                    <div class="empty-mini">No open positions on #{{ acc.accountLogin ?? 'Pending' }}.</div>
                  } @else {
                    <table>
                      <thead><tr><th>Ticket</th><th>Symbol</th><th>Side</th><th>Vol</th><th>Open</th><th>Current</th><th>SL / TP</th><th>Swap</th><th>Profit</th><th>Actions</th></tr></thead>
                      <tbody>
                        @for (p of state.overview()!.openPositions; track p.ticket) {
                          <tr>
                            <td class="mono">{{ p.ticket }}</td>
                            <td><button type="button" class="sym-link" (click)="selectSymbol(p.symbol)">{{ p.symbol }}</button></td>
                            <td [class.pos]="p.positionType === 'BUY'" [class.neg]="p.positionType === 'SELL'">{{ p.positionType }}</td>
                            <td class="mono">{{ p.volume }}</td>
                            <td class="mono">{{ p.priceOpen }}</td>
                            <td class="mono">{{ p.priceCurrent }}</td>
                            <td class="mono">{{ p.stopLoss ?? '—' }} / {{ p.takeProfit ?? '—' }}</td>
                            <td class="mono">{{ p.swap | number:'1.2-2' }}</td>
                            <td class="mono" [class.pos]="p.profit >= 0" [class.neg]="p.profit < 0">{{ p.profit | number:'1.2-2' }}</td>
                            <td class="acts">
                              <button type="button" class="btn tiny" [disabled]="!!disabledReason()" (click)="openModify(p)">SL/TP</button>
                              <button type="button" class="btn tiny danger" [disabled]="!!disabledReason()" (click)="openClose(p)">Close</button>
                            </td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  }
                }

                @if (blotter() === 'pending') {
                  @if ((state.overview()?.pendingOrders?.length ?? 0) === 0) {
                    <div class="empty-mini">No pending limit or stop orders on #{{ acc.accountLogin ?? 'Pending' }}.</div>
                  } @else {
                    <table>
                      <thead><tr><th>Ticket</th><th>Symbol</th><th>Type</th><th>Vol</th><th>Entry</th><th>SL / TP</th><th>Placed (UTC)</th><th>Action</th></tr></thead>
                      <tbody>
                        @for (o of state.overview()!.pendingOrders; track o.ticket) {
                          <tr>
                            <td class="mono">{{ o.ticket }}</td>
                            <td><button type="button" class="sym-link" (click)="selectSymbol(o.symbol)">{{ o.symbol }}</button></td>
                            <td>{{ o.orderType.replace('_', ' ') }}</td>
                            <td class="mono">{{ o.volume }}</td>
                            <td class="mono">{{ o.priceOpen }}</td>
                            <td class="mono">{{ o.stopLoss ?? '—' }} / {{ o.takeProfit ?? '—' }}</td>
                            <td class="mono muted">{{ o.placedAtUtc | date:'MMM d HH:mm':'UTC' }}</td>
                            <td><button type="button" class="btn tiny danger" [disabled]="!!disabledReason()" (click)="cancelPendingOrder(o)">Cancel</button></td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  }
                }

                @if (blotter() === 'log') {
                  @if ((state.overview()?.recentCommands?.length ?? 0) === 0) {
                    <div class="empty-mini">No web trade commands submitted yet.</div>
                  } @else {
                    <table>
                      <thead><tr><th>Status</th><th>Action</th><th>Symbol</th><th>Vol</th><th>Ticket</th><th>Price</th><th>MT5 Response</th><th>Time (UTC)</th></tr></thead>
                      <tbody>
                        @for (cmd of state.overview()!.recentCommands; track cmd.id) {
                          <tr>
                            <td><span class="st" [attr.data-s]="cmd.status">{{ cmd.status }}</span></td>
                            <td>{{ formatAction(cmd.action) }}</td>
                            <td><strong>{{ cmd.symbol }}</strong></td>
                            <td class="mono">{{ cmd.volume ?? '—' }}</td>
                            <td class="mono">{{ cmd.mt5Ticket ?? cmd.targetTicket ?? '—' }}</td>
                            <td class="mono">{{ cmd.executedPrice ?? cmd.price ?? '—' }}</td>
                            <td class="small muted">{{ formatDetails(cmd) }}</td>
                            <td class="mono muted">{{ cmd.createdAtUtc | date:'MMM d HH:mm:ss':'UTC' }}</td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  }
                }

                @if (blotter() === 'closed') {
                  @if ((state.overview()?.closedTrades?.length ?? 0) === 0) {
                    <div class="empty-mini">No closed round-trip trades synced yet.</div>
                  } @else {
                    <table>
                      <thead><tr><th>Symbol</th><th>Dir</th><th>Lots</th><th>Entry</th><th>Exit</th><th>Net PnL</th><th>SL</th><th>Closed (UTC)</th></tr></thead>
                      <tbody>
                        @for (t of state.overview()!.closedTrades; track t.tradeId) {
                          <tr>
                            <td><strong>{{ t.symbol }}</strong></td>
                            <td>{{ t.direction }}</td>
                            <td class="mono">{{ t.lotSize }}</td>
                            <td class="mono">{{ t.entryPrice }}</td>
                            <td class="mono">{{ t.exitPrice }}</td>
                            <td class="mono" [class.pos]="t.netPnl >= 0" [class.neg]="t.netPnl < 0">{{ t.netPnl | number:'1.2-2' }}</td>
                            <td>{{ t.hadStopLoss ? 'Yes' : 'No' }}</td>
                            <td class="mono muted">{{ t.closedAtUtc | date:'MMM d HH:mm':'UTC' }}</td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  }
                }
              </div>
            </section>
          }

          @if (tab() === 'accounts') {
            <section class="panel pad">
              <div class="rail-hd" style="margin-bottom:10px">
                <h2>Connected MT5 Accounts</h2>
                <a routerLink="/connect-mt5" class="btn tiny primary">+ Connect Another</a>
              </div>
              <div class="tbl-wrap">
                <table>
                  <thead><tr><th>Account</th><th>Status</th><th>Type</th><th>Balance / Equity</th><th>Free</th><th>Algo</th><th>Max Lot</th><th>Key</th><th>Actions</th></tr></thead>
                  <tbody>
                    @for (a of state.accounts(); track a.id) {
                      <tr>
                        <td><strong>{{ a.nickname }}</strong><div class="muted small">#{{ a.accountLogin ?? 'Pending' }} · {{ a.brokerServer || '—' }}</div></td>
                        <td><span class="dot" [attr.data-status]="a.status"></span> {{ a.status }}</td>
                        <td><span class="badge" [attr.data-type]="a.accountType">{{ a.accountType }}</span></td>
                        <td class="mono">{{ a.balance | number:'1.2-2' }} / {{ a.equity | number:'1.2-2' }} {{ a.currency }}</td>
                        <td class="mono">{{ a.freeMargin | number:'1.2-2' }}</td>
                        <td>{{ a.tradeAllowed ? 'ON' : 'OFF' }}</td>
                        <td class="mono">{{ a.maxLotSize }}</td>
                        <td><code>{{ a.apiKeyPrefix }}</code></td>
                        <td class="acts">
                          @if (!a.isActive) { <button type="button" class="btn tiny" (click)="state.switchAccount(a.id)">Set Active</button> } @else { <span class="pos small"><b>Active</b></span> }
                          <button type="button" class="btn tiny" (click)="openEditAccount(a)">Edit</button>
                          <button type="button" class="btn tiny" (click)="rotateKey(a)">Rotate</button>
                          <button type="button" class="btn tiny danger" (click)="disconnect(a)">Disconnect</button>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
              @if (rotatedKey(); as rk) {
                <div class="warn-strip" style="margin-top:12px"><strong>New API Key (copy now — shown once):</strong> <code>{{ rk }}</code></div>
              }
            </section>
          }

          @if (tab() === 'history') {
            <section class="panel pad">
              <div class="rail-hd" style="margin-bottom:10px">
                <div>
                  <h2>AI Trade Review</h2>
                  <p class="muted small" style="margin:2px 0 0">Grounded strictly in closed trades from #{{ acc.accountLogin ?? 'Active' }}.</p>
                </div>
                <button type="button" class="btn primary" [disabled]="analyzing()" (click)="runAiReview()">
                  <app-icon name="sparkles" [size]="15" />
                  <span>{{ analyzing() ? 'Analyzing...' : 'Analyze Active Account' }}</span>
                </button>
              </div>
              @if (coachWarning()) { <p class="warn-strip">{{ coachWarning() }}</p> }
              @if (coachCards().length > 0) {
                <div class="cards-grid">
                  @for (c of coachCards(); track c.headline) {
                    <article class="diag">
                      <span>{{ c.category.replaceAll('_', ' ') }}</span>
                      <h3>{{ c.headline }}</h3>
                      <p>{{ c.evidence_summary }}</p>
                      <strong>{{ c.supporting_metric }}</strong>
                    </article>
                  }
                </div>
              }
            </section>
          }

          @if (confirmModalOpen()) {
            <div class="backdrop">
              <div class="modal panel" role="dialog" aria-modal="true">
                <h2>Confirm {{ formatAction(orderAction()) }}</h2>
                <p class="muted">#{{ acc.accountLogin }} <span class="badge" [attr.data-type]="acc.accountType">{{ acc.accountType }}</span></p>
                <p class="mono"><strong>{{ orderSymbol().toUpperCase() }}</strong> · {{ orderVolume() }} lots @if (isPendingOrder()) { &#64; {{ orderPrice() }} }</p>
                @if (effectiveTilt(); as tilt) {
                  @if (tilt.level !== 'none') {
                    <div class="tilt-strip" [attr.data-level]="tilt.level"><strong>{{ tilt.level === 'high' ? 'Tilt Alert:' : 'Caution:' }}</strong> {{ tilt.reasons.join(' · ') }}</div>
                  }
                }
                @if (acc.accountType === 'Real') {
                  <label class="live-chk"><input type="checkbox" [ngModel]="confirmLive()" (ngModelChange)="confirmLive.set($event)" /><span>I confirm this places a <strong>REAL MONEY</strong> order on MT5.</span></label>
                }
                <div class="m-acts">
                  <button type="button" class="btn" (click)="confirmModalOpen.set(false); confirmLive.set(false)">Cancel</button>
                  <button type="button" class="btn exec" [ngClass]="isSellSide() ? 'sell' : 'buy'" [disabled]="acc.accountType === 'Real' && !confirmLive()" (click)="submitOrder()">Confirm Order</button>
                </div>
              </div>
            </div>
          }

          @if (modifyTarget(); as pos) {
            <div class="backdrop">
              <div class="modal panel" role="dialog">
                <h2>Modify SL/TP · #{{ pos.ticket }} ({{ pos.symbol }})</h2>
                <div class="sltp-row">
                  <label class="fld"><span>Stop Loss</span><input type="number" step="0.00001" class="inp mono" [ngModel]="modSl()" (ngModelChange)="modSl.set($event)" /></label>
                  <label class="fld"><span>Take Profit</span><input type="number" step="0.00001" class="inp mono" [ngModel]="modTp()" (ngModelChange)="modTp.set($event)" /></label>
                </div>
                <div class="m-acts">
                  <button type="button" class="btn" (click)="modifyTarget.set(null)">Cancel</button>
                  <button type="button" class="btn primary" (click)="submitModify(pos)">Save</button>
                </div>
              </div>
            </div>
          }

          @if (editTarget(); as accEdit) {
            <div class="backdrop">
              <div class="modal panel" role="dialog">
                <h2>Edit Account · #{{ accEdit.accountLogin ?? 'Pending' }}</h2>
                <label class="fld"><span>Nickname</span><input class="inp" [ngModel]="editNickname()" (ngModelChange)="editNickname.set($event)" maxlength="80" /></label>
                <label class="fld"><span>Max Lot Size (0.01 – 100)</span><input type="number" step="0.01" min="0.01" max="100" class="inp mono" [ngModel]="editMaxLot()" (ngModelChange)="editMaxLot.set(+$event)" /></label>
                <div class="m-acts">
                  <button type="button" class="btn" (click)="editTarget.set(null)">Cancel</button>
                  <button type="button" class="btn primary" (click)="submitEditAccount(accEdit)">Save</button>
                </div>
              </div>
            </div>
          }

          @if (closeTarget(); as pos) {
            <div class="backdrop">
              <div class="modal panel" role="dialog">
                <h2>Close #{{ pos.ticket }} ({{ pos.symbol }})</h2>
                <label class="fld"><span>Volume (max {{ pos.volume }})</span><input type="number" step="0.01" min="0.01" [max]="pos.volume" class="inp mono" [ngModel]="closeVolume()" (ngModelChange)="closeVolume.set(+$event)" /></label>
                <div class="m-acts">
                  <button type="button" class="btn" (click)="closeTarget.set(null)">Cancel</button>
                  <button type="button" class="btn exec sell" (click)="submitClose(pos)">Confirm Close</button>
                </div>
              </div>
            </div>
          }
        }
      }
    </div>
  `,
  styles: [
    `
      .term,.rail-watch,.rail-ticket,.chart-stage,.watch-list,.fld,.diag,.modal{display:flex;flex-direction:column}
      .term,.desk{gap:8px}.rail-watch,.rail-ticket{padding:10px;gap:8px;min-width:0}.pad{padding:14px}
      .panel{background:var(--bg-surface);border:1px solid var(--border-subtle);border-radius:var(--radius-md);overflow:hidden}
      .empty-state{padding:28px;display:flex;flex-direction:column;align-items:flex-start;gap:10px}
      .term-bar,.blotter-hd,.chart-toolbar,.rail-hd,.toast{display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap}
      .term-bar{padding:7px 12px}.blotter-hd,.chart-toolbar{padding:6px 10px;border-bottom:1px solid var(--border-subtle);background:var(--bg-elevated)}
      .acct-meta,.metrics-strip,.bar-right,.acts,.ct-left,.blotter-meta,.btabs,.lot-chips,.m-acts{display:flex;align-items:center;gap:6px;flex-wrap:wrap}
      .metrics-strip{gap:14px}.m,.w-sym{display:flex;flex-direction:column;line-height:1.15}
      .m label,th,.watch-cols,.diag span{font-size:9.5px;text-transform:uppercase;color:var(--text-muted);font-weight:700}
      .m span,.mono,.qbox strong{font-size:12px;font-weight:700;font-family:"Cascadia Code",ui-monospace,monospace;font-variant-numeric:tabular-nums}
      .seg{display:inline-flex;background:var(--bg-elevated);border:1px solid var(--border-subtle);border-radius:6px;padding:2px;gap:2px}
      .seg.full,.pending-grid,.sltp-row{display:grid;grid-template-columns:1fr 1fr;gap:6px}.seg.full{gap:2px}
      .seg button,.btabs button{border:0;background:transparent;color:var(--text-secondary);font-size:11.5px;font-weight:700;padding:5px 10px;border-radius:4px;cursor:pointer}
      .seg button.on,.btabs button.on{background:var(--bg-surface);color:var(--accent)}
      .desk{display:grid;grid-template-columns:215px minmax(0,1fr) 288px;align-items:stretch}
      .desk.with-cop{grid-template-columns:195px minmax(0,1fr) 268px 305px}
      .rail-hd{font-size:12px;font-weight:700}
      .search,.inp{height:32px;padding:0 9px;border-radius:5px;border:1px solid var(--border-subtle);background:var(--bg-elevated);color:var(--text-primary);font-size:12px;width:100%}
      .watch-cols,.w-row{display:grid;grid-template-columns:1fr auto auto;gap:8px;align-items:center}
      .watch-cols{padding:0 4px}.watch-list{gap:3px;max-height:365px;overflow-y:auto}
      .w-row{border:1px solid transparent;background:transparent;color:var(--text-primary);padding:6px;border-radius:5px;cursor:pointer;text-align:left;font-size:11.5px}
      .w-row:hover{background:var(--bg-elevated)}.w-row.on{background:color-mix(in srgb,var(--accent) 12%,var(--bg-elevated));border-color:color-mix(in srgb,var(--accent) 45%,transparent)}
      .w-sym small,.muted{color:var(--text-secondary)}.w-sym small{font-size:10px}
      .chart-stage{min-width:0}.tf-pill{padding:2px 8px;border-radius:4px;font-size:11px;font-weight:800;background:var(--accent);color:var(--bg-primary)}
      .quotes-dual{display:grid;grid-template-columns:1fr auto 1fr;gap:5px;align-items:center}
      .qbox{border:1px solid var(--border-subtle);border-radius:6px;padding:7px 6px;display:flex;flex-direction:column;align-items:center;cursor:pointer;background:var(--bg-elevated);color:var(--text-primary)}
      .qbox small{font-size:9.5px;font-weight:800}.qbox strong{font-size:13.5px}
      .qbox.sell.sel,.btn.exec.sell{background:#dc2626;border-color:#dc2626;color:#fff}.qbox.buy.sel,.btn.exec.buy{background:#16a34a;border-color:#16a34a;color:#fff}
      .sp-mid{display:flex;flex-direction:column;align-items:center;font-size:10px;font-weight:700;color:var(--text-secondary)}.sp-mid small{font-size:8.5px}
      .chip{border:1px solid var(--border-subtle);background:var(--bg-elevated);color:var(--text-secondary);font-size:10.5px;font-weight:700;padding:3px 7px;border-radius:4px;cursor:pointer}
      .chip.on{border-color:var(--accent);color:var(--accent);background:color-mix(in srgb,var(--accent) 12%,var(--bg-elevated))}
      .fld{gap:3px;font-size:10.5px;color:var(--text-secondary);font-weight:600}
      .vol-step{display:grid;grid-template-columns:30px 1fr 30px;gap:4px}.vol-step button{border:1px solid var(--border-subtle);background:var(--bg-elevated);color:var(--text-primary);border-radius:5px;font-weight:800;cursor:pointer}
      .center{text-align:center}.btn{display:inline-flex;align-items:center;justify-content:center;gap:5px;min-height:32px;padding:0 11px;border-radius:5px;border:1px solid var(--border-subtle);background:var(--bg-elevated);color:var(--text-primary);font-size:11.5px;font-weight:700;cursor:pointer;text-decoration:none}
      .btn.primary{background:var(--accent);border-color:var(--accent);color:var(--bg-primary)}.btn.tiny{min-height:24px;padding:0 8px;font-size:10.5px}
      .btn.danger{color:#dc2626;border-color:#dc262666}.btn.exec{width:100%;min-height:36px;border:0}.btn:disabled{opacity:.48;cursor:not-allowed}
      .tbl-wrap{overflow-x:auto;padding:4px 8px 8px}table{width:100%;border-collapse:collapse;font-size:11.5px}
      th,td{text-align:left;padding:6px 8px;border-bottom:1px solid color-mix(in srgb,var(--border-subtle) 65%,transparent);white-space:nowrap}
      .sym-link,.x-btn{border:0;background:transparent;cursor:pointer;padding:0}.sym-link{color:var(--accent);font-weight:700}.x-btn{color:inherit;font-size:16px}
      .st,.badge{padding:1px 7px;border-radius:999px;font-size:10px;font-weight:800;text-transform:uppercase;border:1px solid var(--border-subtle)}
      .st[data-s='Executed']{color:#16a34a;border-color:#16a34a73}.st[data-s='Failed'],.st[data-s='Expired']{color:#dc2626;border-color:#dc262673}.st[data-s='Pending'],.st[data-s='Sent']{color:#d97706;border-color:#d9770673}
      .dot{display:inline-block;width:8px;height:8px;border-radius:999px;background:var(--text-muted)}.dot[data-status='Running']{background:#16a34a}.dot[data-status='Stale']{background:#d97706}.dot[data-status='Offline']{background:#dc2626}
      .badge{border:0;background:#3b82f626;color:#3b82f6}.badge[data-type='Real']{background:#dc262629;color:#dc2626}
      .warn-strip,.tilt-strip{padding:7px 9px;border-radius:5px;font-size:11px;background:color-mix(in srgb,var(--warning,#f59e0b) 13%,var(--bg-elevated));border:1px solid #f59e0b73}
      .tilt-strip[data-level='high'],.live-chk{background:#dc26261f;border-color:#dc262673}
      .toast{padding:8px 12px;border-radius:6px;font-size:12px;border:1px solid var(--border-subtle);background:var(--bg-surface)}
      .toast[data-tone='ok']{border-color:#16a34a80}.toast[data-tone='err']{border-color:#dc262680;color:#dc2626}
      .empty-mini{padding:14px;text-align:center;font-size:12px;color:var(--text-muted)}.pos{color:#16a34a;font-weight:700}.neg{color:#dc2626;font-weight:700}.small{font-size:11px}
      .cards-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(230px,1fr));gap:10px}
      .diag{padding:12px;border-radius:8px;background:var(--bg-elevated);border:1px solid var(--border-subtle);gap:5px}.diag span{color:var(--accent)}.diag h3,.diag p,.modal h2{margin:0}.diag p{font-size:12px;color:var(--text-secondary)}
      .backdrop{position:fixed;inset:0;background:#0009;display:grid;place-items:center;z-index:80;padding:16px}.modal{width:min(420px,100%);padding:18px;gap:12px}.modal h2{font-size:16px}
      .live-chk{display:flex;gap:8px;align-items:center;padding:8px;border-radius:6px;font-size:12px}.m-acts{justify-content:flex-end}
      @media (max-width:1360px){.desk.with-cop{grid-template-columns:180px minmax(0,1fr) 260px}.desk.with-cop app-mt5-ai-copilot{grid-column:1 / -1}}
      @media (max-width:1180px){.desk{grid-template-columns:190px minmax(0,1fr) 268px}.hide-md{display:none}}
      @media (max-width:960px){.desk{grid-template-columns:1fr}.watch-list{max-height:170px}.hide-sm{display:none}}
    `,
  ],
})
export class BrokerPageComponent implements OnInit {
  protected readonly state = inject(Mt5StateService);
  private readonly api = inject(Mt5ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly tab = signal<WorkspaceTab>('trade');
  protected readonly blotter = signal<BlotterTab>('positions');
  protected readonly orderMode = signal<OrderMode>('market');
  protected readonly toast = signal<{ tone: 'info' | 'ok' | 'err'; text: string } | null>(null);

  protected readonly symbolSearch = signal('');
  protected readonly orderAction = signal<TradeAction>('MARKET_BUY');
  protected readonly orderSymbol = signal('EURUSD');
  protected readonly orderVolume = signal(0.01);
  protected readonly orderPrice = signal<number | null>(null);
  protected readonly orderSl = signal<number | null>(null);
  protected readonly orderTp = signal<number | null>(null);
  protected readonly orderComment = signal('TradingClub Web');
  protected readonly quickLots = [0.01, 0.05, 0.1, 0.5, 1.0];

  protected readonly chartBars = signal<MarketBarDto[]>([]);
  protected readonly aiLevels = signal<ChartLevelDto[]>([]);
  protected readonly copilotOpen = signal(false);
  protected readonly showOverlays = signal(true);
  protected readonly submitting = signal(false);
  protected readonly confirmModalOpen = signal(false);
  protected readonly confirmLive = signal(false);

  protected readonly modifyTarget = signal<OpenPositionDto | null>(null);
  protected readonly modSl = signal<number | null>(null);
  protected readonly modTp = signal<number | null>(null);
  protected readonly closeTarget = signal<OpenPositionDto | null>(null);
  protected readonly closeVolume = signal(0.01);
  protected readonly editTarget = signal<Mt5AccountDto | null>(null);
  protected readonly editNickname = signal('');
  protected readonly editMaxLot = signal(10);
  protected readonly liveRisk = signal<PreTradeTiltRiskDto | null>(null);

  protected readonly rotatedKey = signal<string | null>(null);
  protected readonly analyzing = signal(false);
  protected readonly coachCards = signal<JournalCoachCard[]>([]);
  protected readonly coachWarning = signal<string | null>(null);

  private lastBarsAccount = '';
  private lastBarsSymbol = '';

  protected readonly isPendingOrder = computed(() =>
    ['BUY_LIMIT', 'SELL_LIMIT', 'BUY_STOP', 'SELL_STOP'].includes(this.orderAction()),
  );
  protected readonly isSellSide = computed(() => this.orderAction().includes('SELL'));

  protected readonly filteredQuotes = computed<SymbolQuoteDto[]>(() => {
    const q = this.symbolSearch().trim().toUpperCase();
    const list = this.state.overview()?.quotes ?? [];
    if (!q) return list;
    return list.filter((s) => s.symbol.toUpperCase().includes(q));
  });

  protected readonly activeQuote = computed<SymbolQuoteDto | null>(() => {
    const sym = this.orderSymbol().trim().toUpperCase();
    if (!sym) return null;
    return this.state.overview()?.quotes?.find((q) => q.symbol.toUpperCase() === sym) ?? null;
  });

  protected readonly symbolPositions = computed(() => {
    const sym = this.orderSymbol().trim().toUpperCase();
    return (this.state.overview()?.openPositions ?? []).filter((p) => p.symbol.toUpperCase() === sym);
  });

  protected readonly symbolPendingOrders = computed(() => {
    const sym = this.orderSymbol().trim().toUpperCase();
    return (this.state.overview()?.pendingOrders ?? []).filter((o) => o.symbol.toUpperCase() === sym);
  });

  protected readonly effectiveTilt = computed<PreTradeTiltRiskDto | null>(
    () => this.liveRisk() ?? this.state.overview()?.tiltWarning ?? null,
  );

  protected readonly ticketDraftSnapshot = computed(() => ({
    action: this.orderAction(),
    symbol: this.orderSymbol().trim().toUpperCase() || 'EURUSD',
    volume: this.orderVolume(),
    price: this.isPendingOrder() ? this.orderPrice() : null,
    stopLoss: this.orderSl(),
    takeProfit: this.orderTp(),
  }));

  protected readonly disabledReason = computed<string | null>(() => {
    const acc = this.state.activeAccount();
    if (!acc) return 'No MT5 account selected.';
    if (acc.status !== 'Running') return `Trading paused — MT5 account is ${acc.status}.`;
    if (!acc.tradeAllowed) return 'Trading paused — enable Algo Trading in MT5.';
    return null;
  });

  constructor() {
    effect(() => {
      const acc = this.state.activeAccount();
      const sym = this.orderSymbol().trim().toUpperCase();
      if (acc && sym && (acc.id !== this.lastBarsAccount || sym !== this.lastBarsSymbol)) {
        this.loadBars(sym, acc.id);
      }
    });
  }

  ngOnInit(): void {
    this.state.refreshAccounts(true);
    const timer = setInterval(() => this.state.refreshOverview(), 5000);
    const barsTimer = setInterval(() => this.loadBars(this.orderSymbol()), 30000);
    this.destroyRef.onDestroy(() => {
      clearInterval(timer);
      clearInterval(barsTimer);
    });
  }

  protected refreshAll(): void {
    this.state.refreshOverview();
    this.loadBars(this.orderSymbol());
  }

  protected selectSymbol(sym: string): void {
    const clean = sym.trim().toUpperCase();
    this.orderSymbol.set(clean);
    this.aiLevels.set([]);
    this.loadBars(clean);
  }

  protected openAiCheck(): void {
    this.copilotOpen.set(true);
    this.toast.set({ tone: 'info', text: 'AI Copilot opened — click "Check Order" to validate this ticket.' });
  }

  protected onApplyDraft(draft: ProposedOrderDraftDto): void {
    if (draft.symbol) this.orderSymbol.set(draft.symbol.toUpperCase());
    this.orderAction.set(draft.action);
    this.orderMode.set(['BUY_LIMIT', 'SELL_LIMIT', 'BUY_STOP', 'SELL_STOP'].includes(draft.action) ? 'pending' : 'market');
    const vol = Number(draft.suggested_volume);
    if (Number.isFinite(vol) && vol > 0) this.onVolumeChange(vol);
    if (draft.entry_price != null && this.isPendingOrder()) this.orderPrice.set(Number(draft.entry_price));
    if (draft.stop_loss != null) this.orderSl.set(Number(draft.stop_loss));
    if (draft.take_profit != null) this.orderTp.set(Number(draft.take_profit));
    this.toast.set({ tone: 'ok', text: `Applied AI draft to ticket (${draft.symbol} ${vol} lot). Review and confirm to place.` });
  }

  protected onSymbolTyped(sym: string): void {
    this.orderSymbol.set(sym);
  }

  protected setMode(mode: OrderMode): void {
    this.orderMode.set(mode);
    if (mode === 'market') {
      this.orderAction.set(this.isSellSide() ? 'MARKET_SELL' : 'MARKET_BUY');
    } else {
      this.orderAction.set(this.isSellSide() ? 'SELL_LIMIT' : 'BUY_LIMIT');
      if (!this.orderPrice() && this.activeQuote()) {
        this.orderPrice.set(this.isSellSide() ? this.activeQuote()!.bid : this.activeQuote()!.ask);
      }
    }
  }

  protected pickSide(side: 'buy' | 'sell'): void {
    if (this.orderMode() === 'market') {
      this.orderAction.set(side === 'buy' ? 'MARKET_BUY' : 'MARKET_SELL');
    } else {
      const isStop = this.orderAction().includes('STOP');
      this.orderAction.set(
        side === 'buy' ? (isStop ? 'BUY_STOP' : 'BUY_LIMIT') : isStop ? 'SELL_STOP' : 'SELL_LIMIT',
      );
      if (this.activeQuote()) {
        this.orderPrice.set(side === 'buy' ? this.activeQuote()!.ask : this.activeQuote()!.bid);
      }
    }
  }

  protected onChartPrice(price: number): void {
    this.orderMode.set('pending');
    this.orderPrice.set(price);
    const q = this.activeQuote();
    if (q) {
      if (this.isSellSide()) {
        this.orderAction.set(price >= q.bid ? 'SELL_LIMIT' : 'SELL_STOP');
      } else {
        this.orderAction.set(price <= q.ask ? 'BUY_LIMIT' : 'BUY_STOP');
      }
    }
  }

  protected nudgeVol(delta: number): void {
    const max = this.state.activeAccount()?.maxLotSize ?? 10;
    const next = Math.max(0.01, Math.min(max, Number((this.orderVolume() + delta).toFixed(2))));
    this.onVolumeChange(next);
  }

  protected onVolumeChange(vol: number): void {
    this.orderVolume.set(vol);
    this.refreshRiskCheck(vol);
  }

  protected fmtQuote(val: number, digits: number): string {
    return Number.isFinite(val) ? val.toFixed(digits) : '—';
  }

  protected formatAction(action: string | number): string {
    return typeof action === 'string' ? action.replaceAll('_', ' ') : String(action);
  }

  protected formatDetails(cmd: TradeCommandDto): string {
    if (cmd.errorMessage) return cmd.mt5Retcode ? `${cmd.errorMessage} (${cmd.mt5Retcode})` : cmd.errorMessage;
    return cmd.mt5Retcode ? `retcode ${cmd.mt5Retcode}` : '—';
  }

  protected openConfirmOrder(): void {
    this.refreshRiskCheck(this.orderVolume());
    this.confirmModalOpen.set(true);
  }

  protected loadBars(sym: string, explicitAccountId?: string): void {
    const accId = explicitAccountId ?? this.state.activeAccount()?.id;
    const clean = (sym || '').trim().toUpperCase();
    if (!accId || clean.length < 2) return;
    this.lastBarsAccount = accId;
    this.lastBarsSymbol = clean;
    this.api.getBars(accId, clean, 'H1', 100).subscribe({
      next: (res) => this.chartBars.set(res.bars ?? []),
      error: () => this.chartBars.set([]),
    });
  }

  protected cancelPendingOrder(o: PendingOrderDto): void {
    const acc = this.state.activeAccount();
    if (!acc || !confirm(`Cancel pending ${o.orderType} #${o.ticket} (${o.symbol})?`)) return;
    this.api
      .placeOrder(acc.id, {
        clientOrderId: `cxl-${Date.now()}-${Math.random().toString(36).slice(2, 6)}`,
        action: 'CANCEL_ORDER',
        symbol: o.symbol,
        targetTicket: o.ticket,
        confirmLive: acc.accountType === 'Real',
      })
      .subscribe({
        next: (cmd) => {
          this.toast.set({ tone: 'info', text: `Cancel queued for #${o.ticket}...` });
          this.pollCommand(acc.id, cmd.id);
        },
        error: (err) => this.toast.set({ tone: 'err', text: err?.error?.message || 'Cancel failed.' }),
      });
  }

  protected openEditAccount(a: Mt5AccountDto): void {
    this.editTarget.set(a);
    this.editNickname.set(a.nickname);
    this.editMaxLot.set(a.maxLotSize);
  }

  protected submitEditAccount(a: Mt5AccountDto): void {
    const nickname = this.editNickname().trim();
    const maxLotSize = Number(this.editMaxLot());
    if (!nickname || !(maxLotSize >= 0.01 && maxLotSize <= 100)) {
      this.toast.set({ tone: 'err', text: 'Enter a valid nickname and max lot (0.01–100).' });
      return;
    }
    this.editTarget.set(null);
    this.api.update(a.id, { nickname, maxLotSize }).subscribe({
      next: () => {
        this.toast.set({ tone: 'ok', text: `Updated "${nickname}" (max ${maxLotSize} lots).` });
        this.state.refreshAccounts(false);
      },
      error: (err) => this.toast.set({ tone: 'err', text: err?.error?.message || 'Update failed.' }),
    });
  }

  private refreshRiskCheck(volume: number): void {
    const acc = this.state.activeAccount();
    if (!acc || !(volume > 0)) {
      this.liveRisk.set(null);
      return;
    }
    this.api.riskCheck(acc.id, volume).subscribe({
      next: (r) => this.liveRisk.set(r),
      error: () => this.liveRisk.set(null),
    });
  }

  protected submitOrder(): void {
    const acc = this.state.activeAccount();
    if (!acc) return;
    this.confirmModalOpen.set(false);
    this.submitting.set(true);
    this.api
      .placeOrder(acc.id, {
        clientOrderId: `web-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
        action: this.orderAction(),
        symbol: this.orderSymbol().trim().toUpperCase(),
        volume: this.orderVolume(),
        price: this.isPendingOrder() ? this.orderPrice() : null,
        stopLoss: this.orderSl(),
        takeProfit: this.orderTp(),
        comment: this.orderComment().trim() || undefined,
        confirmLive: acc.accountType === 'Real' ? this.confirmLive() : false,
      })
      .subscribe({
        next: (cmd) => {
          this.confirmLive.set(false);
          this.submitting.set(false);
          this.blotter.set('log');
          this.toast.set({ tone: 'info', text: `${this.formatAction(cmd.action)} ${cmd.symbol} queued — waiting for MT5...` });
          this.pollCommand(acc.id, cmd.id);
        },
        error: (err) => {
          this.confirmLive.set(false);
          this.submitting.set(false);
          this.toast.set({ tone: 'err', text: err?.error?.message || 'Order rejected by server.' });
        },
      });
  }

  protected openModify(p: OpenPositionDto): void {
    this.modifyTarget.set(p);
    this.modSl.set(p.stopLoss);
    this.modTp.set(p.takeProfit);
  }

  protected submitModify(p: OpenPositionDto): void {
    const acc = this.state.activeAccount();
    if (!acc) return;
    this.modifyTarget.set(null);
    this.api
      .placeOrder(acc.id, {
        clientOrderId: `mod-${Date.now()}`,
        action: 'MODIFY_POSITION',
        symbol: p.symbol,
        targetTicket: p.ticket,
        stopLoss: this.modSl(),
        takeProfit: this.modTp(),
        confirmLive: acc.accountType === 'Real',
      })
      .subscribe({
        next: (cmd) => this.pollCommand(acc.id, cmd.id),
        error: (err) => this.toast.set({ tone: 'err', text: err?.error?.message || 'Modify failed.' }),
      });
  }

  protected openClose(p: OpenPositionDto): void {
    this.closeTarget.set(p);
    this.closeVolume.set(p.volume);
  }

  protected submitClose(p: OpenPositionDto): void {
    const acc = this.state.activeAccount();
    if (!acc) return;
    this.closeTarget.set(null);
    this.api
      .placeOrder(acc.id, {
        clientOrderId: `cls-${Date.now()}`,
        action: 'CLOSE_POSITION',
        symbol: p.symbol,
        targetTicket: p.ticket,
        volume: this.closeVolume(),
        confirmLive: acc.accountType === 'Real',
      })
      .subscribe({
        next: (cmd) => this.pollCommand(acc.id, cmd.id),
        error: (err) => this.toast.set({ tone: 'err', text: err?.error?.message || 'Close failed.' }),
      });
  }

  protected rotateKey(a: Mt5AccountDto): void {
    this.api.update(a.id, { rotateKey: true }).subscribe({
      next: (res) => {
        this.rotatedKey.set(res.apiKey);
        this.state.refreshAccounts(false);
      },
    });
  }

  protected disconnect(a: Mt5AccountDto): void {
    if (!confirm(`Disconnect "${a.nickname}" and revoke its API key?`)) return;
    this.api.disconnect(a.id).subscribe({ next: () => this.state.refreshAccounts(true) });
  }

  protected runAiReview(): void {
    const acc = this.state.activeAccount();
    if (!acc) return;
    this.analyzing.set(true);
    this.coachWarning.set(null);
    this.coachCards.set([]);
    this.api.analyzeAccount(acc.id, 180).subscribe({
      next: (res) => {
        const out = res.output_payload;
        this.coachCards.set(out?.cards ?? []);
        this.coachWarning.set(
          out?.coverage_warning ||
            (res.status === 'degraded_unavailable' ? 'AI summary temporarily unavailable.' : null),
        );
        this.analyzing.set(false);
      },
      error: () => {
        this.coachWarning.set('Could not run AI trade review right now.');
        this.analyzing.set(false);
      },
    });
  }

  private pollCommand(accountId: string, commandId: string): void {
    let attempts = 0;
    const handle = setInterval(() => {
      attempts++;
      this.api.getOrderStatus(accountId, commandId).subscribe({
        next: (cmd: TradeCommandDto) => {
          if (cmd.status === 'Executed') {
            clearInterval(handle);
            this.toast.set({
              tone: 'ok',
              text: `Executed ${this.formatAction(cmd.action)} ${cmd.symbol} · Ticket #${cmd.mt5Ticket ?? '—'} @ ${cmd.executedPrice ?? 'market'}`,
            });
            this.state.refreshOverview(accountId);
          } else if (cmd.status === 'Failed' || cmd.status === 'Expired') {
            clearInterval(handle);
            this.toast.set({ tone: 'err', text: `${cmd.status}: ${this.formatDetails(cmd)}` });
            this.state.refreshOverview(accountId);
          } else if (attempts >= 20) {
            clearInterval(handle);
          }
        },
        error: () => {
          if (attempts >= 20) clearInterval(handle);
        },
      });
    }, 1000);
  }
}
