import { useEffect, useRef } from 'react';
import type { CourtAvailability, SlotAvailability } from '../api/bookingApi';

interface CourtTimeGridProps {
  courts: CourtAvailability[];
  selectedCourtId: number | null;
  selectedSlotIds: ReadonlySet<number>;
  isSlotInPast: (slot: SlotAvailability) => boolean;
  onToggleSlot: (court: CourtAvailability, slot: SlotAvailability) => void;
  onDragSelect: (court: CourtAvailability, startSlotId: number, endSlotId: number) => void;
}

const statusClass: Record<string, string> = {
  Available: 'bg-green-100 text-green-900 hover:bg-green-200',
  Held: 'bg-yellow-300 text-yellow-950',
  Confirmed: 'bg-red-400 text-red-950',
  Social: 'bg-purple-300 text-purple-950',
  Tournament: 'bg-purple-400 text-purple-950',
  Maintenance: 'bg-gray-400 text-gray-950',
  InUse: 'bg-red-500 text-red-950',
  Closed: 'bg-gray-300 text-gray-600',
  Unavailable: 'bg-gray-200 text-gray-700',
  Past: 'bg-gray-200 text-gray-500',
};

const statusLabel: Record<string, string> = {
  Available: 'Trống',
  Held: 'Đang giữ chỗ',
  Confirmed: 'Đã đặt',
  Social: 'Social',
  Tournament: 'Giải đấu',
  Maintenance: 'Bảo trì',
  InUse: 'Đang sử dụng',
  Closed: 'Ngoài giờ mở cửa',
  Unavailable: 'Không khả dụng',
  Past: 'Đã qua',
};

const DEFAULT_HEADER_SLOTS: SlotAvailability[] = Array.from({ length: 17 }, (_, index) => {
  const startHour = 6 + index;
  const endHour = startHour + 1;
  const isPeakHour = startHour >= 17 && endHour <= 22;
  return {
    timeSlotId: index + 1,
    startTime: `${String(startHour).padStart(2, '0')}:00:00`,
    endTime: `${String(endHour).padStart(2, '0')}:00:00`,
    isAvailable: true,
    isPeakHour,
    price: isPeakHour ? 120000 : 100000,
    status: 'Available',
  };
});

export default function CourtTimeGrid({
  courts,
  selectedCourtId,
  selectedSlotIds,
  isSlotInPast,
  onToggleSlot,
  onDragSelect,
}: CourtTimeGridProps) {
  const slots = courts[0]?.slots && courts[0].slots.length > 0 ? courts[0].slots : DEFAULT_HEADER_SLOTS;
  const dragStart = useRef<{ courtId: number; timeSlotId: number } | null>(null);
  const dragged = useRef(false);
  const suppressClick = useRef(false);

  useEffect(() => {
    const finishDrag = () => {
      if (!dragStart.current) return;
      dragStart.current = null;
      if (dragged.current) {
        suppressClick.current = true;
        window.setTimeout(() => {
          suppressClick.current = false;
        }, 0);
      }
      dragged.current = false;
    };

    window.addEventListener('pointerup', finishDrag);
    window.addEventListener('pointercancel', finishDrag);
    return () => {
      window.removeEventListener('pointerup', finishDrag);
      window.removeEventListener('pointercancel', finishDrag);
    };
  }, []);

  return (
    <div
      role="region"
      aria-label="Lịch sân theo khung giờ (cuộn ngang để xem thêm)"
      tabIndex={0}
      className="scroll-x rounded-2xl border border-gray-200 bg-white shadow-sm focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-red-600/25"
    >
      <table className="w-full min-w-[720px] border-separate border-spacing-0 text-sm sm:min-w-[880px]">
        <thead>
          <tr className="bg-gray-50 text-left text-gray-600">
            <th scope="col" className="sticky left-0 z-20 w-24 min-w-24 bg-gray-50 px-3 py-3 shadow-[1px_0_0_0_rgb(229_231_235)] sm:w-32 sm:min-w-32 sm:px-4">Sân</th>
            {slots.map((slot) => (
              <th key={slot.timeSlotId} scope="col" className="min-w-[4.5rem] whitespace-nowrap px-1 py-3 text-center font-medium sm:min-w-24 sm:px-2">
                  <span className="block">{slot.startTime.slice(0, 5)}</span>
                  <span className="mt-0.5 block text-[10px] font-normal text-gray-500">
                    đến {slot.endTime.slice(0, 5)}
                  </span>
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {courts.map((court) => (
            <tr key={court.courtId}>
              <th
                scope="row"
                title={court.courtName}
                className="sticky left-0 z-10 w-24 min-w-24 max-w-24 break-words border-t border-gray-100 bg-white px-3 py-3 text-left font-semibold shadow-[1px_0_0_0_rgb(229_231_235)] sm:w-32 sm:min-w-32 sm:max-w-32 sm:px-4"
              >
                {court.courtName}
              </th>
              {court.slots.map((slot) => {
                const past = isSlotInPast(slot);
                const available = slot.status === 'Available' && slot.isAvailable && !past;
                const selected =
                  court.courtId === selectedCourtId && selectedSlotIds.has(slot.timeSlotId) && available;
                const label = past ? statusLabel.Past : (statusLabel[slot.status] ?? slot.status);
                return (
                  <td
                    key={slot.timeSlotId}
                    className="border-t border-gray-100 p-1 sm:p-1.5"
                    onPointerDown={(event) => {
                      if (!available || (event.button !== 0 && event.pointerType !== 'touch')) return;
                      dragStart.current = { courtId: court.courtId, timeSlotId: slot.timeSlotId };
                      dragged.current = false;
                    }}
                    onPointerEnter={() => {
                      const start = dragStart.current;
                      if (!start || start.courtId !== court.courtId || start.timeSlotId === slot.timeSlotId)
                        return;
                      dragged.current = true;
                      onDragSelect(court, start.timeSlotId, slot.timeSlotId);
                    }}
                  >
                    <button
                      type="button"
                      disabled={!available}
                      title={
                        available
                          ? `${selected ? 'Bỏ chọn' : 'Chọn'} ${court.courtName} - ${slot.startTime.slice(0, 5)} đến ${slot.endTime.slice(0, 5)}`
                          : label
                      }
                      aria-label={`${court.courtName}, ${slot.startTime.slice(0, 5)}–${slot.endTime.slice(0, 5)}: ${selected ? 'Đã chọn' : label}${slot.isPeakHour ? ', giờ cao điểm' : ''}, ${slot.price.toLocaleString('vi-VN')} đồng`}
                      aria-pressed={selected}
                      onClick={() => {
                        if (suppressClick.current) {
                          suppressClick.current = false;
                          return;
                        }
                        onToggleSlot(court, slot);
                      }}
                      className={`min-h-11 w-full touch-manipulation rounded-lg px-1 py-2.5 sm:px-2 sm:py-3 text-center text-xs font-semibold transition disabled:cursor-not-allowed ${selected ? 'bg-green-500 text-white ring-2 ring-green-700 ring-offset-1' : (statusClass[slot.status] ?? statusClass.Unavailable)}`}
                    >
                      {available ? (
                        <>
                          <span className="block">{(slot.price / 1000).toFixed(0)}k</span>
                          {slot.isPeakHour && (
                            <span className="mt-1 block text-[10px] font-medium">Cao điểm</span>
                          )}
                        </>
                      ) : (
                        label
                      )}
                    </button>
                  </td>
                );
              })}
            </tr>
          ))}
          {courts.length === 0 && (
            <tr>
              <td colSpan={slots.length + 1} className="px-4 py-12 text-center text-gray-500">
                Không có sân phù hợp với bộ lọc.
              </td>
            </tr>
          )}
        </tbody>
      </table>
    </div>
  );
}
