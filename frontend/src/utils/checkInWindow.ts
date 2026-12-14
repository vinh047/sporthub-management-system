/** Số phút mở Check-in sớm trước giờ bắt đầu khung giờ. */
export const CHECK_IN_EARLY_MINUTES = 30;

export type CheckInWindowState = 'open' | 'too-early' | 'past';

export interface CheckInWindow {
  state: CheckInWindowState;
  opensAt: Date;
  closesAt: Date;
}

const parseLocalDateTime = (playDate: string, time: string): Date | null => {
  const [year, month, day] = playDate.split('-').map(Number);
  const [hour, minute] = time.slice(0, 5).split(':').map(Number);
  if (!year || !month || !day || Number.isNaN(hour) || Number.isNaN(minute)) return null;
  return new Date(year, month - 1, day, hour, minute, 0, 0);
};

export function getCheckInWindow(
  playDate: string,
  startTime: string,
  endTime: string,
  now: Date = new Date(),
): CheckInWindow | null {
  const start = parseLocalDateTime(playDate, startTime);
  const end = parseLocalDateTime(playDate, endTime);
  if (!start || !end) return null;
  const opensAt = new Date(start.getTime() - CHECK_IN_EARLY_MINUTES * 60_000);
  const state: CheckInWindowState = now < opensAt ? 'too-early' : now > end ? 'past' : 'open';
  return { state, opensAt, closesAt: end };
}

export const formatHHmm = (date: Date) =>
  `${String(date.getHours()).padStart(2, '0')}:${String(date.getMinutes()).padStart(2, '0')}`;
