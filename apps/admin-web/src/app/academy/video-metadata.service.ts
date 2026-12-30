import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class VideoMetadataService {
  readDuration(file: File): Promise<number> {
    return new Promise((resolve) => {
      if (typeof document === 'undefined' || typeof URL === 'undefined') {
        resolve(0);
        return;
      }
      const url = URL.createObjectURL(file);
      const video = document.createElement('video');
      const cleanup = () => {
        URL.revokeObjectURL(url);
        video.remove();
      };
      video.preload = 'metadata';
      video.onloadedmetadata = () => {
        const duration = Number.isFinite(video.duration) ? Math.max(0, Math.round(video.duration)) : 0;
        cleanup();
        resolve(duration);
      };
      video.onerror = () => {
        cleanup();
        resolve(0);
      };
      video.src = url;
    });
  }
}
