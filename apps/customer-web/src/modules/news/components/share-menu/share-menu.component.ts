import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, EventEmitter, HostListener, Input, Output } from '@angular/core';
import { ShareMenuTarget } from '../../services/share.service';

@Component({
  selector: 'app-news-share-menu',
  standalone: true,
  imports: [CommonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './share-menu.component.html',
  styleUrl: './share-menu.component.css',
})
export class NewsShareMenuComponent {
  @Input() open = false;
  @Input() label = '';
  @Input() targets: ShareMenuTarget[] = [];
  @Input() resolveLabel: (key: string) => string = (key) => key;
  @Output() action = new EventEmitter<ShareMenuTarget>();
  @Output() close = new EventEmitter<boolean>();

  targetLabel(target: ShareMenuTarget): string {
    return this.resolveLabel(target.labelKey);
  }

  focusFirst(): void {
    this.items()[0]?.focus();
  }

  onKeydown(event: KeyboardEvent): void {
    const items = this.items();
    if (items.length === 0) return;
    const current = items.findIndex((item) => item === document.activeElement);
    let next = current;
    if (event.key === 'ArrowDown') next = (current + 1 + items.length) % items.length;
    else if (event.key === 'ArrowUp') next = (current - 1 + items.length) % items.length;
    else if (event.key === 'Home') next = 0;
    else if (event.key === 'End') next = items.length - 1;
    else if (event.key === 'Escape') {
      event.preventDefault();
      this.close.emit(true);
      return;
    } else if (event.key === 'Tab') {
      event.preventDefault();
      next = event.shiftKey ? (current <= 0 ? items.length - 1 : current - 1) : (current + 1) % items.length;
    } else {
      return;
    }
    event.preventDefault();
    items[next]?.focus();
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!this.open) return;
    const target = event.target as Node | null;
    const panel = document.querySelector('.share-menu__panel');
    const trigger = document.querySelector('.news-action--share[aria-expanded="true"]');
    if (panel?.contains(target) || trigger?.contains(target)) return;
    this.close.emit(false);
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.open) this.close.emit(true);
  }

  private items(): HTMLElement[] {
    return Array.from(document.querySelectorAll<HTMLElement>('[data-share-menu-item]'));
  }
}
