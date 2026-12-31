import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DomSanitizer } from '@angular/platform-browser';
import { EmbedFrameComponent } from './embed-frame.component';

describe('EmbedFrameComponent retry behavior', () => {
  let fixture: ComponentFixture<EmbedFrameComponent>;
  let component: EmbedFrameComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [EmbedFrameComponent] }).compileComponents();
    fixture = TestBed.createComponent(EmbedFrameComponent);
    component = fixture.componentInstance;
    const sanitizer = TestBed.inject(DomSanitizer);
    fixture.componentRef.setInput('url', 'https://copy.mymaamarkets.com/token');
    fixture.componentRef.setInput(
      'trustedUrl',
      sanitizer.bypassSecurityTrustResourceUrl('https://copy.mymaamarkets.com/token'),
    );
    fixture.componentRef.setInput('title', 'Social Trading');
    fixture.componentRef.setInput('sandbox', 'allow-scripts');
    fixture.detectChanges();
  });

  function frameKeys(): readonly number[] {
    return (component as unknown as { frameKeys: () => readonly number[] }).frameKeys();
  }

  function clickRetry(): void {
    (component as unknown as { retry: () => void }).retry();
    fixture.detectChanges();
  }

  it('recreates the frame on retry by default', () => {
    const before = frameKeys();
    clickRetry();
    expect(frameKeys()).not.toEqual(before);
  });

  it('emits retryRequested instead of recreating the frame when deferRetry is true', () => {
    fixture.componentRef.setInput('deferRetry', true);
    fixture.detectChanges();
    const emitted = jasmine.createSpy('retryRequested');
    component.retryRequested.subscribe(emitted);
    const before = frameKeys();

    clickRetry();

    expect(emitted).toHaveBeenCalledTimes(1);
    expect(frameKeys()).toEqual(before);
  });

  it('recreates the frame when the parent bumps reloadToken after a deferred retry', () => {
    fixture.componentRef.setInput('deferRetry', true);
    fixture.detectChanges();
    const before = frameKeys();

    fixture.componentRef.setInput('reloadToken', 1);
    fixture.detectChanges();

    expect(frameKeys()).not.toEqual(before);
  });
});
