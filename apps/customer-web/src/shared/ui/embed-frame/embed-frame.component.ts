import { CommonModule } from '@angular/common';
import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  OnChanges,
  OnInit,
  SimpleChanges,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  viewChildren,
} from '@angular/core';
import { SafeResourceUrl } from '@angular/platform-browser';
import { SkeletonComponent } from '../skeleton/skeleton.component';

@Component({
  selector: 'app-embed-frame',
  standalone: true,
  imports: [CommonModule, SkeletonComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './embed-frame.component.html',
  styleUrl: './embed-frame.component.css',
})
export class EmbedFrameComponent implements OnInit, OnChanges, AfterViewInit {
  private readonly destroyRef = inject(DestroyRef);

  readonly url = input<string | null>(null);
  readonly trustedUrl = input<SafeResourceUrl | null>(null);
  readonly title = input.required<string>();
  readonly sandbox = input.required<string>();
  readonly allow = input<string | null>(null);
  readonly allowFullscreen = input(false);
  readonly referrerPolicy = input('strict-origin-when-cross-origin');
  readonly timeoutMs = input(15000);
  readonly loadingLabel = input('Loading');
  readonly timeoutMessage = input('Content could not load.');
  readonly timeoutDetail = input('');
  readonly retryLabel = input('Retry');
  readonly unavailableLabel = input('Not available.');
  readonly notConfiguredLabel = input('Not configured.');
  readonly notConfigured = input(false);
  readonly reloadToken = input(0);
  readonly deferRetry = input(false);
  readonly retryRequested = output<void>();

  protected readonly frameKeys = signal<number[]>([0]);
  private readonly loaded = signal(false);
  private readonly timedOut = signal(false);
  private loadTimer?: ReturnType<typeof setTimeout>;
  private lastReloadToken = 0;
  private lastUrl: string | null = null;
  private readonly frames = viewChildren<ElementRef<HTMLIFrameElement>>('frameEl');

  protected readonly hasFrame = computed(() => !this.notConfigured() && !!this.url() && !!this.trustedUrl());
  protected readonly isLoading = computed(() => this.hasFrame() && !this.loaded() && !this.timedOut());
  protected readonly showTimeout = computed(() => this.hasFrame() && this.timedOut());

  constructor() {
    this.destroyRef.onDestroy(() => this.clearLoadTimer());
    effect(() => {
      this.applyFrameAttributes(this.frames());
    });
  }

  ngOnInit(): void {
    this.lastReloadToken = this.reloadToken();
    this.lastUrl = this.url();
    this.startLoadTimer();
  }

  ngAfterViewInit(): void {
    this.applyFrameAttributes(this.frames());
    if (!this.loadTimer && !this.loaded() && !this.timedOut()) {
      this.startLoadTimer();
    }
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['reloadToken'] && !changes['reloadToken'].firstChange) {
      const next = this.reloadToken();
      if (next !== this.lastReloadToken) {
        this.lastReloadToken = next;
        this.recreateFrame();
      }
    }
    if (changes['url'] && !changes['url'].firstChange) {
      const nextUrl = this.url();
      if (nextUrl !== this.lastUrl) {
        this.lastUrl = nextUrl;
        this.recreateFrame();
      }
    }
    if (
      changes['sandbox'] ||
      changes['allow'] ||
      changes['allowFullscreen'] ||
      changes['referrerPolicy']
    ) {
      queueMicrotask(() => this.applyFrameAttributes(this.frames()));
    }
  }

  protected onFrameLoad(): void {
    const frame = this.frames()[0]?.nativeElement;
    const src = frame?.getAttribute('src') ?? '';
    if (!src || src === 'about:blank') return;
    this.clearLoadTimer();
    this.loaded.set(true);
    this.timedOut.set(false);
  }

  protected retry(): void {
    if (this.deferRetry()) {
      this.retryRequested.emit();
      return;
    }
    this.recreateFrame();
  }

  private applyFrameAttributes(frames: readonly ElementRef<HTMLIFrameElement>[]): void {
    const sandbox = this.sandbox();
    const allow = this.allow();
    const allowFullscreen = this.allowFullscreen();
    const referrerPolicy = this.referrerPolicy();
    for (const frame of frames) {
      const el = frame.nativeElement;
      el.setAttribute('sandbox', sandbox);
      el.setAttribute('referrerpolicy', referrerPolicy);
      if (allow) el.setAttribute('allow', allow);
      else el.removeAttribute('allow');
      if (allowFullscreen) el.setAttribute('allowfullscreen', '');
      else el.removeAttribute('allowfullscreen');
    }
  }

  private recreateFrame(): void {
    this.loaded.set(false);
    this.timedOut.set(false);
    this.frameKeys.update((keys) => [(keys[0] ?? 0) + 1]);
    this.startLoadTimer();
  }

  private startLoadTimer(): void {
    this.clearLoadTimer();
    if (!this.hasFrame()) return;
    const key = this.frameKeys()[0] ?? 0;
    this.loadTimer = setTimeout(() => {
      this.loadTimer = undefined;
      if ((this.frameKeys()[0] ?? 0) === key && !this.loaded()) {
        this.timedOut.set(true);
      }
    }, this.timeoutMs());
  }

  private clearLoadTimer(): void {
    if (this.loadTimer) clearTimeout(this.loadTimer);
    this.loadTimer = undefined;
  }
}
