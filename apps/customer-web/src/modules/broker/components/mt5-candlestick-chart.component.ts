import { CommonModule } from '@angular/common';
import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  ViewChild,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import {
  ChartLevelDto,
  MarketBarDto,
  OpenPositionDto,
  PendingOrderDto,
  SymbolQuoteDto,
} from '../../../shared/mt5/mt5-api.client';

interface HoverState {
  bar: MarketBarDto;
  x: number;
  y: number;
  price: number;
}

@Component({
  selector: 'app-mt5-candlestick-chart',
  standalone: true,
  imports: [CommonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="chart-shell">
      <div class="chart-hud">
        <div class="hud-left">
          <strong class="hud-sym">{{ symbol() }}</strong>
          <span class="hud-tf">{{ timeframe() }}</span>
          @if (hoverBar(); as h) {
            <span class="ohlc">
              <span>O <b>{{ fmt(h.open) }}</b></span>
              <span>H <b>{{ fmt(h.high) }}</b></span>
              <span>L <b>{{ fmt(h.low) }}</b></span>
              <span [class.up]="h.close >= h.open" [class.dn]="h.close < h.open">C <b>{{ fmt(h.close) }}</b></span>
              <span class="muted">V {{ h.volume }}</span>
              <span class="muted">{{ h.timeUtc | date:'MMM d HH:mm':'UTC' }}</span>
            </span>
          } @else if (lastBar(); as lb) {
            <span class="ohlc">
              <span>O <b>{{ fmt(lb.open) }}</b></span>
              <span>H <b>{{ fmt(lb.high) }}</b></span>
              <span>L <b>{{ fmt(lb.low) }}</b></span>
              <span [class.up]="lb.close >= lb.open" [class.dn]="lb.close < lb.open">C <b>{{ fmt(lb.close) }}</b></span>
              <span class="muted">{{ bars().length }} real MT5 bars</span>
            </span>
          }
        </div>
        <div class="hud-right">
          @if (quote(); as q) {
            <span class="q-chip dn">Bid {{ fmt(q.bid) }}</span>
            <span class="q-chip sp">{{ q.spreadPoints }} pts</span>
            <span class="q-chip up">Ask {{ fmt(q.ask) }}</span>
          }
        </div>
      </div>

      <div class="canvas-wrap" #wrap>
        <canvas
          #canvas
          (mousemove)="onMove($event)"
          (mouseleave)="onLeave()"
          (click)="onClick()"
        ></canvas>

        @if (bars().length === 0) {
          <div class="empty-overlay">
            <strong>No real {{ timeframe() }} bars synced yet for {{ symbol() }}</strong>
            <span>Wait up to 60s for MT5 CopyRates sync, or pick a symbol with bars from Market Watch.</span>
          </div>
        }
      </div>
    </div>
  `,
  styles: [
    `
      .chart-shell { display:flex; flex-direction:column; height:100%; min-height:380px; background:var(--bg-surface); }
      .chart-hud { display:flex; justify-content:space-between; align-items:center; gap:8px; padding:8px 12px; border-bottom:1px solid var(--border-subtle); flex-wrap:wrap; font-size:11.5px; }
      .hud-left, .hud-right, .ohlc { display:flex; align-items:center; gap:8px; flex-wrap:wrap; font-variant-numeric:tabular-nums; }
      .hud-sym { font-size:13.5px; letter-spacing:.01em; }
      .hud-tf { padding:1px 6px; border-radius:4px; font-size:10px; font-weight:700; background:color-mix(in srgb,var(--accent) 14%,transparent); color:var(--accent); }
      .ohlc b { font-weight:700; }
      .up { color:#16a34a; } .dn { color:#dc2626; } .muted { color:var(--text-muted); }
      .q-chip { padding:2px 7px; border-radius:4px; font-size:11px; font-weight:700; background:var(--bg-elevated); border:1px solid var(--border-subtle); font-family:"Cascadia Code",ui-monospace,monospace; }
      .q-chip.sp { color:var(--text-secondary); font-weight:600; }
      .canvas-wrap { position:relative; flex:1; min-height:330px; width:100%; cursor:crosshair; }
      canvas { display:block; width:100%; height:100%; }
      .empty-overlay { position:absolute; inset:0; display:flex; flex-direction:column; align-items:center; justify-content:center; gap:6px; text-align:center; padding:20px; color:var(--text-secondary); font-size:12px; pointer-events:none; }
      .empty-overlay strong { color:var(--text-primary); font-size:13px; }
    `,
  ],
})
export class Mt5CandlestickChartComponent implements AfterViewInit {
  readonly symbol = input.required<string>();
  readonly timeframe = input<string>('H1');
  readonly bars = input<MarketBarDto[]>([]);
  readonly quote = input<SymbolQuoteDto | null>(null);
  readonly positions = input<OpenPositionDto[]>([]);
  readonly pendingOrders = input<PendingOrderDto[]>([]);
  readonly aiLevels = input<ChartLevelDto[]>([]);
  readonly showOverlays = input<boolean>(true);
  readonly priceClicked = output<number>();

  @ViewChild('canvas') private canvasRef?: ElementRef<HTMLCanvasElement>;
  @ViewChild('wrap') private wrapRef?: ElementRef<HTMLDivElement>;

  private readonly destroyRef = inject(DestroyRef);
  private resizeObs: ResizeObserver | null = null;
  private themeObs: MutationObserver | null = null;
  private hover: HoverState | null = null;
  private lastLayout = { top: 14, bottom: 26, right: 72, minP: 0, maxP: 1, h: 300, w: 600 };

  protected readonly hoverBar = signal<MarketBarDto | null>(null);
  protected readonly lastBar = signal<MarketBarDto | null>(null);

  constructor() {
    effect(() => {
      const list = this.bars();
      this.quote();
      this.positions();
      this.pendingOrders();
      this.aiLevels();
      this.showOverlays();
      this.lastBar.set(list.length > 0 ? list[list.length - 1] : null);
      this.draw();
    });
  }

  ngAfterViewInit(): void {
    const wrap = this.wrapRef?.nativeElement;
    if (wrap && typeof ResizeObserver !== 'undefined') {
      this.resizeObs = new ResizeObserver(() => this.draw());
      this.resizeObs.observe(wrap);
    }
    this.themeObs = new MutationObserver(() => this.draw());
    this.themeObs.observe(document.documentElement, { attributes: true, attributeFilter: ['data-theme', 'class'] });
    this.destroyRef.onDestroy(() => {
      this.resizeObs?.disconnect();
      this.themeObs?.disconnect();
    });
    this.draw();
  }

  protected digits(): number {
    const d = this.quote()?.digits;
    if (typeof d === 'number' && d >= 0) return d;
    const s = this.symbol().toUpperCase();
    if (s.includes('JPY')) return 3;
    if (s.includes('XAU') || s.includes('BTC')) return 2;
    return 5;
  }

  protected fmt(val: number): string {
    return Number.isFinite(val) ? val.toFixed(this.digits()) : '—';
  }

  protected onMove(ev: MouseEvent): void {
    const canvas = this.canvasRef?.nativeElement;
    const list = this.bars();
    if (!canvas || list.length === 0) return;

    const rect = canvas.getBoundingClientRect();
    const x = ev.clientX - rect.left;
    const y = ev.clientY - rect.top;
    const plotW = Math.max(10, rect.width - this.lastLayout.right);
    const plotH = Math.max(10, rect.height - this.lastLayout.top - this.lastLayout.bottom);
    const idx = Math.max(0, Math.min(list.length - 1, Math.floor((x / plotW) * list.length)));
    const clampedY = Math.max(this.lastLayout.top, Math.min(this.lastLayout.top + plotH, y));
    const ratio = (clampedY - this.lastLayout.top) / plotH;
    const price = this.lastLayout.maxP - ratio * (this.lastLayout.maxP - this.lastLayout.minP);

    this.hover = { bar: list[idx], x: Math.min(x, plotW), y: clampedY, price };
    this.hoverBar.set(list[idx]);
    this.draw();
  }

  protected onLeave(): void {
    this.hover = null;
    this.hoverBar.set(null);
    this.draw();
  }

  protected onClick(): void {
    if (this.hover && Number.isFinite(this.hover.price)) {
      this.priceClicked.emit(Number(this.hover.price.toFixed(this.digits())));
    }
  }

  private draw(): void {
    const canvas = this.canvasRef?.nativeElement;
    const wrap = this.wrapRef?.nativeElement;
    if (!canvas || !wrap) return;

    const w = Math.max(200, Math.floor(wrap.clientWidth));
    const h = Math.max(240, Math.floor(wrap.clientHeight));
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    if (canvas.width !== w * dpr || canvas.height !== h * dpr) {
      canvas.width = w * dpr;
      canvas.height = h * dpr;
    }

    const ctx = canvas.getContext('2d');
    if (!ctx) return;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    const css = getComputedStyle(document.documentElement);
    const bg = css.getPropertyValue('--bg-surface').trim() || '#141720';
    const grid = css.getPropertyValue('--border-subtle').trim() || 'rgba(148,163,184,0.18)';
    const textMuted = css.getPropertyValue('--text-muted').trim() || '#94a3b8';
    const textPrimary = css.getPropertyValue('--text-primary').trim() || '#e2e8f0';
    const accent = css.getPropertyValue('--accent').trim() || '#3b82f6';
    const bull = '#16a34a';
    const bear = '#dc2626';

    ctx.fillStyle = bg;
    ctx.fillRect(0, 0, w, h);

    const list = this.bars();
    if (list.length === 0) return;

    const rightPad = 76;
    const topPad = 14;
    const bottomPad = 26;
    const plotW = Math.max(40, w - rightPad);
    const plotH = Math.max(40, h - topPad - bottomPad);

    let minP = Infinity;
    let maxP = -Infinity;
    let maxVol = 1;
    for (const b of list) {
      if (b.low < minP) minP = b.low;
      if (b.high > maxP) maxP = b.high;
      if (b.volume > maxVol) maxVol = b.volume;
    }
    const q = this.quote();
    if (q) {
      minP = Math.min(minP, q.bid);
      maxP = Math.max(maxP, q.ask);
    }
    const pad = (maxP - minP || Math.abs(maxP) * 0.001 || 1) * 0.1;
    minP -= pad;
    maxP += pad;
    const span = maxP - minP || 1;
    this.lastLayout = { top: topPad, bottom: bottomPad, right: rightPad, minP, maxP, h, w };

    const yFor = (p: number) => topPad + ((maxP - p) / span) * plotH;

    // Gridlines + Y-axis labels
    ctx.strokeStyle = grid;
    ctx.lineWidth = 1;
    ctx.font = '11px ui-monospace, SFMono-Regular, Menlo, Consolas, monospace';
    ctx.fillStyle = textMuted;
    const rows = 6;
    for (let i = 0; i <= rows; i++) {
      const y = Math.round(topPad + (plotH / rows) * i) + 0.5;
      const p = maxP - (span / rows) * i;
      ctx.beginPath();
      ctx.moveTo(0, y);
      ctx.lineTo(plotW, y);
      ctx.stroke();
      ctx.fillText(this.fmt(p), plotW + 6, y + 4);
    }

    // X-axis separator + vertical ticks
    ctx.beginPath();
    ctx.moveTo(plotW + 0.5, 0);
    ctx.lineTo(plotW + 0.5, h);
    ctx.moveTo(0, topPad + plotH + 0.5);
    ctx.lineTo(w, topPad + plotH + 0.5);
    ctx.stroke();

    const step = plotW / list.length;
    const bodyW = Math.max(2, Math.floor(step * 0.64));
    const timeTicks = Math.max(1, Math.floor(list.length / 5));

    // Volume bars + candles
    for (let i = 0; i < list.length; i++) {
      const b = list[i];
      const cx = Math.floor(i * step + step / 2) + 0.5;
      const isUp = b.close >= b.open;
      const color = isUp ? bull : bear;

      // Subtle volume bar
      const vh = Math.max(1, (b.volume / maxVol) * (plotH * 0.16));
      ctx.fillStyle = isUp ? 'rgba(22,163,74,0.16)' : 'rgba(220,38,38,0.16)';
      ctx.fillRect(cx - bodyW / 2, topPad + plotH - vh, bodyW, vh);

      // Wick
      const yh = yFor(b.high);
      const yl = yFor(b.low);
      ctx.strokeStyle = color;
      ctx.beginPath();
      ctx.moveTo(cx, yh);
      ctx.lineTo(cx, yl);
      ctx.stroke();

      // Body
      const yo = yFor(b.open);
      const yc = yFor(b.close);
      const top = Math.min(yo, yc);
      const bh = Math.max(1.5, Math.abs(yc - yo));
      ctx.fillStyle = color;
      ctx.fillRect(Math.floor(cx - bodyW / 2), top, bodyW, bh);

      if (i % timeTicks === 0 && i > 0) {
        ctx.strokeStyle = grid;
        ctx.beginPath();
        ctx.moveTo(cx, topPad);
        ctx.lineTo(cx, topPad + plotH);
        ctx.stroke();
        const dt = new Date(b.timeUtc);
        const lbl = `${dt.getUTCMonth() + 1}/${dt.getUTCDate()} ${String(dt.getUTCHours()).padStart(2, '0')}:00`;
        ctx.fillStyle = textMuted;
        ctx.fillText(lbl, Math.max(2, cx - 26), h - 8);
      }
    }

    // Helper for horizontal dashed overlay lines + right tag
    const drawLine = (price: number, color: string, label: string, dashed = true) => {
      if (price < minP || price > maxP) return;
      const y = Math.round(yFor(price)) + 0.5;
      ctx.save();
      ctx.strokeStyle = color;
      ctx.lineWidth = 1;
      if (dashed) ctx.setLineDash([4, 3]);
      ctx.beginPath();
      ctx.moveTo(0, y);
      ctx.lineTo(plotW, y);
      ctx.stroke();
      ctx.setLineDash([]);
      ctx.fillStyle = color;
      ctx.fillRect(plotW + 1, y - 9, rightPad - 2, 18);
      ctx.fillStyle = '#fff';
      ctx.font = 'bold 10px ui-monospace, Menlo, monospace';
      ctx.fillText(label, plotW + 5, y + 3.5);
      ctx.restore();
    };

    if (this.showOverlays()) {
      for (const p of this.positions()) {
        drawLine(p.priceOpen, accent, `${p.positionType} ${p.volume}`, false);
        if (p.stopLoss) drawLine(p.stopLoss, bear, `SL ${this.fmt(p.stopLoss)}`);
        if (p.takeProfit) drawLine(p.takeProfit, bull, `TP ${this.fmt(p.takeProfit)}`);
      }
      for (const o of this.pendingOrders()) {
        drawLine(o.priceOpen, '#f59e0b', `${o.orderType.replace('_', ' ')}`);
      }
      for (const lv of this.aiLevels()) {
        const px = Number(lv.price);
        if (!Number.isFinite(px)) continue;
        const c =
          lv.kind === 'support' ? '#0ea5e9' :
          lv.kind === 'resistance' ? '#8b5cf6' :
          lv.kind === 'vwap' ? '#6366f1' :
          lv.kind === 'suggested_sl' ? '#ef4444' : '#10b981';
        drawLine(px, c, lv.label, true);
      }
    }

    if (q) {
      drawLine(q.ask, bull, this.fmt(q.ask));
      drawLine(q.bid, bear, this.fmt(q.bid));
    }

    // Hover crosshair
    if (this.hover) {
      const { x, y, price } = this.hover;
      ctx.save();
      ctx.strokeStyle = textMuted;
      ctx.setLineDash([3, 3]);
      ctx.beginPath();
      ctx.moveTo(x, topPad);
      ctx.lineTo(x, topPad + plotH);
      ctx.moveTo(0, y);
      ctx.lineTo(plotW, y);
      ctx.stroke();
      ctx.setLineDash([]);
      ctx.fillStyle = textPrimary;
      ctx.fillRect(plotW + 1, y - 9, rightPad - 2, 18);
      ctx.fillStyle = bg;
      ctx.font = 'bold 10.5px ui-monospace, Menlo, monospace';
      ctx.fillText(this.fmt(price), plotW + 5, y + 3.5);
      ctx.restore();
    }
  }
}
