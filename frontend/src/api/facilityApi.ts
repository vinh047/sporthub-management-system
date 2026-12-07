import { axiosInstance } from './axiosInstance';
import { requestAction, requestData } from './apiResponse';
import type { ApiResponse } from './checkHealth';
import type {
  Court, CourtAvailability, CourtMaintenance, ConfiguredTimeSlot, Facility, FacilityDetail, PricePolicyLookup, SlotAvailability, Sport,
} from './facilityModels';
import type {
  CreateCourtRequest, CreateCourtsRequest, CreateFacilityRequest, LockCourtRequest,
  SaveSportRequest, UpdateFacilityRequest, UpsertPricePolicyRequest,
} from './facilityModels';

const FALLBACK_SLOT_PRICE = 100000;

const buildFallbackSlots = (): SlotAvailability[] =>
  Array.from({ length: 17 }, (_, index) => {
    const startHour = 6 + index;
    const endHour = startHour + 1;
    const isPeakHour = startHour >= 17 && endHour <= 21;
    return {
      timeSlotId: index + 1,
      startTime: `${String(startHour).padStart(2, '0')}:00:00`,
      endTime: `${String(endHour).padStart(2, '0')}:00:00`,
      isAvailable: true,
      status: 'Available',
      isPeakHour,
      price: FALLBACK_SLOT_PRICE,
    };
  });

const ensureCourtSlots = (courts: CourtAvailability[]): CourtAvailability[] =>
  courts.map((court) => ({
    ...court,
    slots:
      court.slots && court.slots.length > 0
        ? court.slots.map((s) => ({
            ...s,
            status: s.status ?? (s.isAvailable ? 'Available' : 'Confirmed'),
            price: s.price > 0 ? s.price : FALLBACK_SLOT_PRICE,
          }))
        : buildFallbackSlots(),
  }));

export const facilityApi = {
  getFacilities: () => requestData(axiosInstance.get<ApiResponse<Facility[]>>('/facility')),
  /** Admin: lấy cả cơ sở đã ngừng hoạt động (cờ bị bỏ qua với tài khoản khác). */
  getAllFacilities: () =>
    requestData(axiosInstance.get<ApiResponse<Facility[]>>('/facility', { params: { includeInactive: true } })),
  setFacilityActive: (id: number, isActive: boolean) =>
    requestAction(axiosInstance.patch<ApiResponse<unknown>>(`/facility/${id}/active`, { isActive })),
  getFacility: (id: number) =>
    requestData(axiosInstance.get<ApiResponse<FacilityDetail>>(`/facility/${id}`)),
  createFacility: (body: CreateFacilityRequest) =>
    requestData(axiosInstance.post<ApiResponse<Facility>>('/facility', body)),
  updateFacility: (id: number, body: UpdateFacilityRequest) =>
    requestData(axiosInstance.put<ApiResponse<Facility>>(`/facility/${id}`, body)),
  getSports: () =>
    requestData(axiosInstance.get<ApiResponse<Sport[]>>('/sports')),
  getManagedSports: () =>
    requestData(axiosInstance.get<ApiResponse<Sport[]>>('/sports/manage')),
  createSport: (body: SaveSportRequest) =>
    requestData(axiosInstance.post<ApiResponse<Sport>>('/sports', body)),
  updateSport: (id: number, body: SaveSportRequest) =>
    requestData(axiosInstance.put<ApiResponse<Sport>>(`/sports/${id}`, body)),
  deleteSport: (id: number) =>
    requestAction(axiosInstance.delete<ApiResponse<unknown>>(`/sports/${id}`)),
  createCourt: (body: CreateCourtRequest) =>
    requestData(axiosInstance.post<ApiResponse<Court>>('/court', body)),
  createCourts: (body: CreateCourtsRequest) =>
    requestData(axiosInstance.post<ApiResponse<Court[]>>('/court/batch', body)),
  setCourtActive: (id: number, isActive: boolean) =>
    requestAction(axiosInstance.patch<ApiResponse<unknown>>(`/court/${id}/active`, { isActive })),
  getPricePolicy: (facilityId: number, sportId: number, effectiveFrom: string) =>
    requestData(axiosInstance.get<ApiResponse<PricePolicyLookup>>('/pricing/policies', {
      params: { facilityId, sportId, effectiveFrom },
    })),
  getConfiguredTimeSlots: () =>
    requestData(axiosInstance.get<ApiResponse<ConfiguredTimeSlot[]>>('/pricing/time-slots')),
  getAvailability: (facilityId: number, sportId: number, date: string) =>
    requestData(axiosInstance.get<ApiResponse<CourtAvailability[]>>('/court/availability', {
      params: { facilityId, sportId, date },
    })).then(ensureCourtSlots),
  /** Xem trước khách bị ảnh hưởng, chưa ghi gì. */
  previewMaintenance: (body: LockCourtRequest) =>
    requestData(axiosInstance.post<ApiResponse<CourtMaintenance>>('/court/maintenance/preview', body)),
  /** Có đơn bị ảnh hưởng mà `confirmAffectedBookings` = false thì máy chủ trả 409. */
  lockCourt: (body: LockCourtRequest) =>
    requestData(axiosInstance.post<ApiResponse<CourtMaintenance>>('/court/maintenance', body)),
  getMaintenances: (courtId: number, fromDate?: string) =>
    requestData(axiosInstance.get<ApiResponse<CourtMaintenance[]>>(`/court/${courtId}/maintenances`, {
      params: fromDate ? { fromDate } : undefined,
    })),
  unlockMaintenance: (maintenanceId: number) =>
    requestAction(axiosInstance.delete<ApiResponse<unknown>>(`/court/maintenance/${maintenanceId}`)),
  upsertPricePolicy: (body: UpsertPricePolicyRequest) =>
    requestAction(axiosInstance.post<ApiResponse<unknown>>('/pricing/policies', body)),
};
