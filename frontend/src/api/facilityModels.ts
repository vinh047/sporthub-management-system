export interface Facility {
  id: number;
  name: string;
  address: string;
  hotline: string;
  openTime: string;
  closeTime: string;
  isActive: boolean;
}

export interface CourtSummary {
  id: number;
  courtName: string;
  sportName: string;
  isActive: boolean;
}

export interface FacilityDetail extends Facility {
  courts: CourtSummary[];
}

export interface Sport {
  id: number;
  sportCode: string;
  sportName: string;
  isActive: boolean;
}

export interface SaveSportRequest {
  sportCode: string;
  sportName: string;
  isActive: boolean;
}

export interface Court {
  id: number;
  facilityId: number;
  sportId: number;
  sportName: string;
  courtName: string;
  isActive: boolean;
}

export interface ConfiguredTimeSlot {
  id: number;
  startTime: string;
  endTime: string;
}

export interface SlotAvailability {
  timeSlotId: number;
  startTime: string;
  endTime: string;
  isAvailable: boolean;
  status: string;
  isPeakHour: boolean;
  price: number;
}

export interface CourtAvailability {
  courtId: number;
  courtName: string;
  slots: SlotAvailability[];
}

export interface CreateFacilityRequest {
  name: string;
  address: string;
  hotline: string;
  openTime: string;
  closeTime: string;
}

export interface UpdateFacilityRequest extends Partial<CreateFacilityRequest> {
  isActive?: boolean;
}

export interface CreateCourtRequest {
  facilityId: number;
  sportId: number;
  courtName: string;
}

export interface CreateCourtsRequest {
  facilityId: number;
  sportId: number;
  namePrefix: string;
  count: number;
}

export interface LockCourtRequest {
  courtId: number;
  maintenanceDate: string;
  startTime: string;
  endTime: string;
  reason: string;
  /** Bắt buộc true khi khung giờ có đơn bị ảnh hưởng (xem trước bằng preview). */
  confirmAffectedBookings?: boolean;
}

export interface MaintenanceAffectedBooking {
  bookingId: number;
  bookingCode: string;
  bookingStatus: string;
  customerName: string;
  customerPhone: string | null;
  startTime: string;
  endTime: string;
  finalAmount: number;
}

export interface CourtMaintenance {
  /** 0 khi chỉ là bản xem trước. */
  id: number;
  courtId: number;
  courtName: string;
  maintenanceDate: string;
  startTime: string;
  endTime: string;
  reason: string;
  affectedBookings: MaintenanceAffectedBooking[];
}

export interface UpsertPricePolicyRequest {
  facilityId: number;
  sportId: number;
  basePrice: number;
  weekendSurchargePercent: number;
  effectiveFrom: string;
  rules: { timeSlotId: number; hourlyRate: number; isPeakHour: boolean }[];
}

export interface PricePolicy {
  facilityId: number;
  sportId: number;
  basePrice: number;
  weekendSurchargePercent: number;
  effectiveFrom: string;
  rules: { timeSlotId: number; hourlyRate: number; isPeakHour: boolean }[];
}

export interface PricePolicyLookup {
  hasPolicy: boolean;
  policy: PricePolicy | null;
}
