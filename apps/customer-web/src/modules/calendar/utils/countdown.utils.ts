export function formatCountdown(remainingMs: number): string {
  const totalSeconds = Math.max(0, Math.floor(remainingMs / 1000));
  if (totalSeconds <= 0) {
    return '0s';
  }
  const hours = Math.floor(totalSeconds / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const seconds = totalSeconds % 60;
  if (totalSeconds >= 3600) {
    return `${hours}h ${minutes}m`;
  }
  if (totalSeconds >= 60) {
    return `${minutes}m`;
  }
  return `${seconds}s`;
}

export function countdownMinuteBucket(remainingMs: number): number {
  return Math.max(0, Math.ceil(remainingMs / 60_000));
}
