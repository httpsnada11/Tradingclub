import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, ViewEncapsulation, computed, input, output, signal } from '@angular/core';

interface GuideStepMeta {
  num: number;
  short: string;
}

const GUIDE_STEPS: readonly GuideStepMeta[] = [
  { num: 1, short: 'Open Data Folder' },
  { num: 2, short: 'Paste .ex5' },
  { num: 3, short: 'Tools → Options' },
  { num: 4, short: 'Allow WebRequest' },
  { num: 5, short: 'Navigator EA' },
  { num: 6, short: 'Common Tab' },
  { num: 7, short: 'Inputs (API Key)' },
];

@Component({
  selector: 'app-mt5-setup-guide',
  standalone: true,
  imports: [CommonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
  // .mt5g-scoped stylesheet is imported in src/styles.css to avoid per-component style budget bloat.
  template: `
    <section class="mt5g guide-shell" [class.no-hl]="!showHighlights()">
      <header class="guide-head">
        <div>
          <h2>Visual MT5 Setup Guide</h2>
          <p>Follow these 7 exact MetaTrader 5 screens — your generated URL and API key fill in automatically below.</p>
        </div>
        <div class="guide-toggles">
          <button type="button" class="g-pill" [class.on]="showHighlights()" (click)="showHighlights.set(!showHighlights())">
            {{ showHighlights() ? '● Highlights ON' : '○ Highlights OFF' }}
          </button>
          <button type="button" class="g-pill" [class.on]="algoOn()" (click)="algoOn.set(!algoOn())">
            Algo Trading: {{ algoOn() ? 'ON (Green)' : 'OFF (Red)' }}
          </button>
          <button type="button" class="g-pill" [class.on]="showAll()" (click)="showAll.set(!showAll())">
            {{ showAll() ? 'Step-by-Step View' : 'Show All 7 Steps' }}
          </button>
        </div>
      </header>

      <nav class="step-tabs" aria-label="MT5 setup steps">
        @for (s of steps; track s.num) {
          <button
            type="button"
            class="s-tab"
            [class.active]="!showAll() && activeStep() === s.num"
            (click)="selectStep(s.num)"
          >
            <span class="n">{{ s.num }}</span>
            <span>{{ s.short }}</span>
          </button>
        }
      </nav>

      <div class="cards-grid" [class.all]="showAll()">
        <!-- STEP 1 -->
        @if (isVisible(1)) {
          <article class="s-card">
            <div class="s-head">
              <div class="s-head-left">
                <div class="s-num">1</div>
                <div>
                  <h3>Open the MT5 Data Folder</h3>
                  <p>In MetaTrader 5, click <code>File</code> → <code>Open Data Folder</code> (<code>Ctrl+Shift+D</code>).</p>
                </div>
              </div>
            </div>
            <div class="stage">
              <div class="mt5">
                <div class="mt5-tb">
                  <div class="mt5-tl"><span class="mt5-logo">5</span><span>MetaTrader 5 — Hedge</span></div>
                  <div class="mt5-wc"><span>─</span><span>□</span><span>×</span></div>
                </div>
                <div class="mt5-mb">
                  <span class="on">File</span><span>View</span><span>Insert</span><span>Charts</span><span>Tools</span><span>Window</span><span>Help</span>
                </div>
                <div class="s1-grid">
                  <div class="dd">
                    <div class="mi"><b>New Chart</b><em>▸</em></div>
                    <div class="mi dis"><b>Open Deleted</b><em>▸</em></div>
                    <div class="mi"><b>Profiles</b><em>▸</em></div>
                    <div class="mi"><b>Close</b><em>Ctrl+F4</em></div>
                    <div class="mi"><b>Save</b><em>Ctrl+S</em></div>
                    <div class="mi"><b>New AI Assistant</b><em>Alt+/</em></div>
                    <div class="msep"></div>
                    <div class="mi on ring" style="margin:0 2px">
                      <b style="font-weight:700">Open Data Folder</b><em>Ctrl+Shift+D</em>
                      <span class="tag" style="right:-4px;top:-15px">Click here</span>
                    </div>
                    <div class="msep"></div>
                    <div class="mi"><b>Print</b><em>Ctrl+P</em></div>
                    <div class="mi"><b>Login to Trade Account</b></div>
                    <div class="mi"><b>Login to Web Trader</b></div>
                    <div class="msep"></div>
                    <div class="mi"><b>Exit</b></div>
                  </div>
                  <div class="s1-ch">
                    <div class="mt5-bar">
                      <button type="button" class="algo" [class.on]="algoOn()" (click)="algoOn.set(!algoOn())">
                        <i></i><span>Algo Trading</span>
                      </button>
                    </div>
                    <div class="s1-ch-box">
                      <strong>EURUSD,H1</strong>
                      <span>Euro vs US Dollar</span>
                    </div>
                  </div>
                </div>
              </div>
            </div>
          </article>
        }

        <!-- STEP 2 -->
        @if (isVisible(2)) {
          <article class="s-card">
            <div class="s-head">
              <div class="s-head-left">
                <div class="s-num">2</div>
                <div>
                  <h3>Paste <code>TradingClubBridge.ex5</code> into <code>MQL5\Experts\</code></h3>
                  <p>Open <code>MQL5</code> → <code>Experts</code> and drop the downloaded file there (not <code>Services</code>).</p>
                </div>
              </div>
            </div>
            <div class="stage">
              <div class="mt5">
                <div class="mt5-tb">
                  <div class="mt5-tl"><span>📁 Experts</span></div>
                  <div class="mt5-wc"><span>─</span><span>□</span><span>×</span></div>
                </div>
                <div class="we-addr">
                  <span style="color:#9a9aa2">← → ↑</span>
                  <div class="we-path ring">
                    Terminal &gt; <strong>MQL5</strong> &gt; <strong>Experts</strong>
                    <span class="tag" style="right:6px;top:-15px">Paste inside Experts</span>
                  </div>
                </div>
                <div class="we-body">
                  <div class="we-side">
                    <div>📁 MQL5</div>
                    <div class="act" style="padding-left:16px">📁 Experts</div>
                    <div style="padding-left:16px">📁 Indicators</div>
                    <div style="padding-left:16px">📁 Scripts</div>
                    <div style="padding-left:16px;opacity:.5">📁 Services</div>
                  </div>
                  <div class="we-list">
                    <div class="we-r hd"><span>Name</span><span>Type</span><span>Size</span></div>
                    <div class="we-r"><span>📁 Advisors</span><span style="color:#96969f">Folder</span><span>—</span></div>
                    <div class="we-r"><span>📁 Examples</span><span style="color:#96969f">Folder</span><span>—</span></div>
                    <div class="we-r"><span>📁 Free Robots</span><span style="color:#96969f">Folder</span><span>—</span></div>
                    <div class="we-r hl ring">
                      <span><span class="ex5-tag">EX5</span>TradingClubBridge.ex5</span>
                      <span>EX5 File</span>
                      <span>85 KB</span>
                      <span class="tag" style="right:8px;bottom:-14px">Drop file here</span>
                    </div>
                  </div>
                </div>
              </div>
            </div>
          </article>
        }

        <!-- STEP 3 -->
        @if (isVisible(3)) {
          <article class="s-card">
            <div class="s-head">
              <div class="s-head-left">
                <div class="s-num">3</div>
                <div>
                  <h3>Open MT5 Options &amp; Enable Algo Trading</h3>
                  <p>Click <code>Algo Trading</code> so it turns green, then open <code>Tools</code> → <code>Options</code> (<code>Ctrl+O</code>).</p>
                </div>
              </div>
            </div>
            <div class="stage">
              <div class="mt5 s2-wrap">
                <div class="mt5-tb">
                  <div class="mt5-tl"><span class="mt5-logo">5</span><span>MetaTrader 5 — Options</span></div>
                  <div class="mt5-wc"><span>─</span><span>□</span><span>×</span></div>
                </div>
                <div class="mt5-mb"><span>Charts</span><span class="on">Tools</span><span>Window</span><span>Help</span></div>
                <div class="mt5-bar">
                  <span style="color:#38a5ff;font-weight:800;font-size:10.5px">IDE</span>
                  <span class="sep"></span>
                  <button type="button" class="algo ring" [class.on]="algoOn()" (click)="algoOn.set(!algoOn())">
                    <i></i><span>Algo Trading</span>
                  </button>
                </div>
                <div class="s2-bg">
                  <div style="border-right:1px solid #2d2d32;background:#18181b"></div>
                  <div></div>
                </div>
                <div class="dd s2-dd">
                  <div class="mi"><b>New Order</b><em>F9</em></div>
                  <div class="msep"></div>
                  <div class="mi"><b>Strategy Tester Agents Manager</b><em>F6</em></div>
                  <div class="mi"><b>MetaQuotes Language Editor</b><em>F4</em></div>
                  <div class="mi"><b>Task Manager</b><em>F2</em></div>
                  <div class="mi"><b>Global Variables</b><em>F3</em></div>
                  <div class="msep"></div>
                  <div class="mi"><b>MQL5 Market</b></div>
                  <div class="mi"><b>MQL5 Signals</b></div>
                  <div class="msep"></div>
                  <div class="mi on ring" style="margin:0 2px">
                    <b style="font-weight:700">Options</b><em>Ctrl+O</em>
                    <span class="tag" style="right:-4px;top:-15px">Click Options</span>
                  </div>
                </div>
              </div>
            </div>
          </article>
        }

        <!-- STEP 4 -->
        @if (isVisible(4)) {
          <article class="s-card">
            <div class="s-head">
              <div class="s-head-left">
                <div class="s-num">4</div>
                <div>
                  <h3>Allow Algorithmic Trading &amp; WebRequest</h3>
                  <p>Open <code>Experts</code>, check both highlighted boxes, add <code>{{ resolvedUrl() }}</code> (no trailing <code>/</code>), and click <strong>OK</strong>.</p>
                </div>
              </div>
              <button type="button" class="g-pill" (click)="copyValue.emit({ value: resolvedUrl(), kind: 'url' })">
                Copy URL
              </button>
            </div>
            <div class="stage">
              <div class="mt5">
                <div class="mt5-tb"><div class="mt5-tl"><span>Options</span></div><div class="mt5-wc"><span>─</span><span>□</span><span>×</span></div></div>
                <div class="tabs-top"><span>MCP</span><span>Community</span><span>Signals</span></div>
                <div class="dlg-tabs">
                  <span>Server</span><span>Charts</span><span>Trade</span><span class="on">Experts</span><span>GPU</span><span>Events</span><span>Notifications</span>
                </div>
                <div class="dlg-b">
                  <div class="chk ring" style="width:fit-content;padding:1px 6px 1px 1px">
                    <span class="cb on">✓</span><span>Allow algorithmic trading</span>
                    <span class="tag" style="right:-80px;top:0">1. Check</span>
                  </div>
                  <div class="chk in"><span class="cb on">✓</span><span>Disable algorithmic trading when the account has been changed</span></div>
                  <div class="chk in"><span class="cb on">✓</span><span>Disable algorithmic trading when the profile has been changed</span></div>
                  <div class="chk in"><span class="cb"></span><span>Disable algorithmic trading via external Python API</span></div>
                  <div class="chk" style="opacity:.75"><span class="cb"></span><span>Allow DLL imports (not needed)</span></div>
                  <div class="chk"><span class="cb on">✓</span><span>Allow WebRequest for listed URL:</span></div>
                  <div class="url-b ring">
                    <div class="url-r"><span>🌐</span><strong>{{ resolvedUrl() }}</strong></div>
                    <div class="url-r add"><span style="color:#4ade80;font-weight:800">+</span><span>add new URL like 'https://www.mql5.com'</span></div>
                    <span class="tag" style="right:6px;top:-15px">2. Exact URL (no /)</span>
                  </div>
                </div>
                <div class="dlg-f"><span class="mbtn ok">OK</span><span class="mbtn">Cancel</span><span class="mbtn">Help</span></div>
              </div>
            </div>
          </article>
        }

        <!-- STEP 5 -->
        @if (isVisible(5)) {
          <article class="s-card">
            <div class="s-head">
              <div class="s-head-left">
                <div class="s-num">5</div>
                <div>
                  <h3>Refresh Navigator &amp; Drag onto Chart</h3>
                  <p>Right-click <code>Expert Advisors</code> → <code>Refresh</code>, then drag <code>TradingClubBridge</code> onto any open chart (e.g. <code>EURUSD,H1</code>).</p>
                </div>
              </div>
            </div>
            <div class="stage">
              <div class="nav-box">
                <div class="nav-h"><span>Navigator</span><span>×</span></div>
                <div class="nav-t">
                  <div class="nn l1"><span>🟢</span><span>MetaQuotes-Demo</span></div>
                  <div class="nn l2"><span>👤</span><span>Demo Account</span></div>
                  <div class="nn"><span>›</span><span>Indicators</span></div>
                  <div class="nn"><span>⌄</span><span>🎓 <strong>Expert Advisors</strong></span></div>
                  <div class="nn l1"><span>›</span><span>📁 Advisors</span></div>
                  <div class="nn l1"><span>›</span><span>📁 Examples</span></div>
                  <div class="nn l1"><span>›</span><span>📁 Free Robots</span></div>
                  <div class="nn sel ring">
                    <span>🎓 TradingClubBridge</span>
                    <span class="tag" style="right:-90px;top:1px">Drag to chart</span>
                  </div>
                  <div class="nn"><span>›</span><span>📜 Scripts</span></div>
                  <div class="nn" style="opacity:.6"><span>›</span><span>⚙ Services</span></div>
                </div>
                <div class="nav-ft"><span class="on">Common</span><span>Favorites</span><span>Chats</span></div>
              </div>
            </div>
          </article>
        }

        <!-- STEP 6 -->
        @if (isVisible(6)) {
          <article class="s-card">
            <div class="s-head">
              <div class="s-head-left">
                <div class="s-num">6</div>
                <div>
                  <h3>Check “Allow Algo Trading” (Common Tab)</h3>
                  <p>Tick <strong>Allow Algo Trading</strong> on the <code>Common</code> tab, then switch to <code>Inputs</code>.</p>
                </div>
              </div>
            </div>
            <div class="stage">
              <div class="mt5">
                <div class="mt5-tb"><div class="mt5-tl"><span>TradingClubBridge 1.10 (EURUSD,H1)</span></div><div class="mt5-wc"><span>─</span><span>□</span><span>×</span></div></div>
                <div class="dlg-tabs"><span class="on">Common</span><span>Inputs</span></div>
                <div class="dlg-b">
                  <div class="com-g">
                    <svg width="46" height="54" viewBox="0 0 48 60" aria-hidden="true">
                      <path d="M24 4L4 13l20 9 20-9L24 4z" fill="#38bdf8"/>
                      <path d="M40 16v12" stroke="#38bdf8" stroke-width="2"/>
                      <circle cx="24" cy="24" r="6" fill="#0b5fb8"/>
                      <path d="M12 36c0-5 5-8 12-8s12 3 12 8v10c0 5-5 8-12 8s-12-3-12-8V36z" fill="#1d4ed8"/>
                    </svg>
                    <div>
                      <div style="font-size:13.5px;font-weight:700;margin-bottom:4px">TradingClubBridge 1.10</div>
                      <div style="font-size:12px;color:#d6d6dc;margin-bottom:6px">TradingClub / X-Markets</div>
                      <div style="font-size:11.5px;color:#cfcfd6;line-height:1.4">
                        Syncs MT5 account, positions, pending orders, quotes, H1 bars, and deals; executes web trade commands.
                      </div>
                    </div>
                  </div>
                  <div class="chk" style="margin-left:70px"><span class="cb on">✓</span><span>Allow modification of Signals settings</span></div>
                  <div class="chk ring" style="margin-left:70px;width:fit-content;padding:1px 7px 1px 1px">
                    <span class="cb on">✓</span><strong>Allow Algo Trading</strong>
                    <span class="tag" style="right:-86px;top:0">Must check</span>
                  </div>
                </div>
                <div class="dlg-f"><span class="mbtn ok">OK</span><span class="mbtn">Cancel</span><span class="mbtn">Reset</span></div>
              </div>
            </div>
          </article>
        }

        <!-- STEP 7 -->
        @if (isVisible(7)) {
          <article class="s-card" [class.wide]="showAll()">
            <div class="s-head">
              <div class="s-head-left">
                <div class="s-num">7</div>
                <div>
                  <h3>Paste Your API Key in <code>Inputs</code> &amp; Click OK</h3>
                  <p>
                    Double-click the Value cell next to <code>Per-account tc_mt5_... key</code>, paste your key, keep the defaults, and click <strong>OK</strong>.
                    Status turns green (<strong>Running</strong>) within 5–15 seconds.
                  </p>
                </div>
              </div>
              @if (apiKey()) {
                <button type="button" class="g-pill on" (click)="copyValue.emit({ value: apiKey()!, kind: 'key' })">
                  Copy Generated Key
                </button>
              }
            </div>
            <div class="stage">
              <div class="mt5">
                <div class="mt5-tb"><div class="mt5-tl"><span>TradingClubBridge 1.10 (EURUSD,H1)</span></div><div class="mt5-wc"><span>─</span><span>□</span><span>×</span></div></div>
                <div class="dlg-tabs"><span>Common</span><span class="on">Inputs</span></div>
                <div class="dlg-b">
                  <div class="inp-g">
                    <div class="inp-t">
                      <div class="inp-h"><div>Variable</div><div>Value</div></div>
                      <div class="inp-r"><div><span class="ab">ab</span>No trailing slash</div><div>{{ resolvedUrl() }}</div></div>
                      <div class="inp-r on ring" style="margin:0 1px">
                        <div><span class="ab">ab</span>Per-account tc_mt5_... key</div>
                        <div>{{ displayApiKey() }}</div>
                        <span class="tag" style="right:10px;top:-15px">Paste key here</span>
                      </div>
                      <div class="inp-r"><div><span class="n01">01</span>Poll interval for web commands</div><div>2</div></div>
                      <div class="inp-r"><div><span class="n01">01</span>Periodic account/position/deal sync</div><div>15</div></div>
                      <div class="inp-r"><div><span class="n01">01</span>Interval for H1 OHLCV bar sync</div><div>60</div></div>
                      <div class="inp-r"><div><span class="bl">↱</span>Sync real H1 bars for AI regime engine</div><div>true</div></div>
                      <div class="inp-r"><div><span class="ab">ab</span>Quotes &amp; bars watchlist</div><div>XAUUSD,EURUSD,GBPUSD,USDJPY,BTCUSD</div></div>
                      <div class="inp-r"><div><span class="n01">01</span>Initial deal history backfill window</div><div>30</div></div>
                    </div>
                    <div class="inp-btns">
                      <span class="mbtn" style="width:100%">Load</span>
                      <span class="mbtn" style="width:100%">Save</span>
                    </div>
                  </div>
                </div>
                <div class="dlg-f">
                  <span class="mbtn ok ring">OK<span class="tag" style="left:50%;transform:translateX(-50%);top:-19px">Finish</span></span>
                  <span class="mbtn">Cancel</span>
                  <span class="mbtn">Reset</span>
                </div>
              </div>
            </div>
          </article>
        }
      </div>

      @if (!showAll()) {
        <div class="stepper-nav">
          <button type="button" class="nav-btn" [disabled]="activeStep() === 1" (click)="prevStep()">← Previous</button>
          <span class="counter">Step {{ activeStep() }} of {{ steps.length }}</span>
          <button type="button" class="nav-btn primary" [disabled]="activeStep() === steps.length" (click)="nextStep()">Next Step →</button>
        </div>
      }
    </section>
  `,
})
export class Mt5SetupGuideComponent {
  readonly webRequestUrl = input<string>('http://127.0.0.1:5280');
  readonly apiKey = input<string | null>(null);
  readonly copyValue = output<{ value: string; kind: 'key' | 'url' }>();

  protected readonly steps = GUIDE_STEPS;
  protected readonly activeStep = signal(1);
  protected readonly showAll = signal(false);
  protected readonly showHighlights = signal(true);
  protected readonly algoOn = signal(false);

  protected readonly resolvedUrl = computed(() => {
    const raw = (this.webRequestUrl() || '').trim();
    return raw ? raw.replace(/\/+$/, '') : 'http://127.0.0.1:5280';
  });

  protected readonly displayApiKey = computed(() => {
    const key = (this.apiKey() || '').trim();
    if (!key) return 'tc_mt5_generate_your_key_above...';
    return key.length > 36 ? `${key.slice(0, 33)}...` : key;
  });

  protected isVisible(stepNum: number): boolean {
    return this.showAll() || this.activeStep() === stepNum;
  }

  protected selectStep(stepNum: number): void {
    this.showAll.set(false);
    this.activeStep.set(stepNum);
  }

  protected prevStep(): void {
    this.activeStep.update((n) => Math.max(1, n - 1));
  }

  protected nextStep(): void {
    this.activeStep.update((n) => Math.min(this.steps.length, n + 1));
  }
}
