import { useCallback, useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import { LoaderCircle, Save, Settings2 } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { systemAdminApi } from '../../api/systemAdminApi';
import type { SystemSetting } from '../../api/systemAdminApi';
import { ErrorState } from '../../components/shared';

type SettingGroup = 'Đặt sân' | 'Hủy đơn' | 'Tích điểm' | 'Giá sân' | 'Tài khoản' | 'Khác';

type SettingPresentation = {
  group: SettingGroup;
  label: string;
  description: string;
  inputType: 'number' | 'time' | 'text';
  unit?: string;
  min?: number;
  max?: number;
};

const settingGroups: { id: SettingGroup; description: string }[] = [
  { id: 'Đặt sân', description: 'Thời gian giữ chỗ và các giới hạn khi tạo đơn.' },
  { id: 'Hủy đơn', description: 'Các mốc thời gian dùng để tính mức hoàn tiền khi hủy đơn.' },
  { id: 'Tích điểm', description: 'Quy tắc cộng điểm thành viên theo số tiền thanh toán.' },
  { id: 'Giá sân', description: 'Mốc giờ cao điểm lưu trong cấu hình hệ thống.' },
  { id: 'Tài khoản', description: 'Thời hạn các loại mã xác thực sau khi đăng nhập.' },
  { id: 'Khác', description: 'Các cấu hình bổ sung của hệ thống.' },
];

const settingPresentations: Record<string, SettingPresentation> = {
  HOLD_DURATION_MINUTES: {
    group: 'Đặt sân',
    label: 'Thời gian giữ chỗ',
    description: 'Thời gian đơn được giữ để khách hoàn tất thanh toán; hết hạn, hệ thống sẽ hủy giữ chỗ.',
    inputType: 'number',
    unit: 'phút',
    min: 1,
    max: 60,
  },
  MIN_REPUTATION_BOOKING: {
    group: 'Đặt sân',
    label: 'Điểm uy tín tối thiểu để đặt sân',
    description: 'Ngưỡng điểm uy tín cấu hình cho điều kiện đặt sân.',
    inputType: 'number',
    unit: 'điểm',
    min: 0,
    max: 100,
  },
  MAX_BOOKING_DAYS_AHEAD: {
    group: 'Đặt sân',
    label: 'Số ngày được đặt trước tối đa',
    description: 'Khoảng thời gian xa nhất khách có thể chọn ngày chơi tính từ hôm nay.',
    inputType: 'number',
    unit: 'ngày',
    min: 1,
    max: 365,
  },
  MAX_SLOTS_PER_BOOKING: {
    group: 'Đặt sân',
    label: 'Số khung giờ tối đa trong một đơn',
    description: 'Giới hạn số khung giờ khách có thể chọn trong một lần đặt sân.',
    inputType: 'number',
    unit: 'khung giờ',
    min: 1,
    max: 24,
  },
  CANCELLATION_FREE_HOURS: {
    group: 'Hủy đơn',
    label: 'Mốc hoàn tiền đầy đủ',
    description: 'Hủy đơn trước giờ chơi từ mốc này trở lên thì đủ điều kiện hoàn 100% tiền.',
    inputType: 'number',
    unit: 'giờ trước giờ chơi',
    min: 2,
    max: 168,
  },
  CANCELLATION_PENALTY_50PCT: {
    group: 'Hủy đơn',
    label: 'Mốc hoàn 50% tiền',
    description: 'Mốc hủy đơn để áp dụng mức hoàn 50%; phải nhỏ hơn mốc hoàn tiền đầy đủ.',
    inputType: 'number',
    unit: 'giờ trước giờ chơi',
    min: 1,
    max: 168,
  },
  LOYALTY_POINTS_PER_100K: {
    group: 'Tích điểm',
    label: 'Điểm tích lũy trên mỗi 100.000 đồng',
    description: 'Số điểm thành viên được cộng cho mỗi 100.000 đồng khách thanh toán thành công.',
    inputType: 'number',
    unit: 'điểm',
    min: 0,
    max: 100,
  },
  PEAK_HOURS_START: {
    group: 'Giá sân',
    label: 'Bắt đầu giờ cao điểm',
    description: 'Mốc giờ bắt đầu. Tham số này chưa điều khiển giá hiện tại; hãy cấu hình giờ cao điểm tại mục Bảng giá.',
    inputType: 'time',
  },
  PEAK_HOURS_END: {
    group: 'Giá sân',
    label: 'Kết thúc giờ cao điểm',
    description: 'Mốc giờ kết thúc. Tham số này chưa điều khiển giá hiện tại; hãy cấu hình giờ cao điểm tại mục Bảng giá.',
    inputType: 'time',
  },
  JWT_EXPIRY_MINUTES: {
    group: 'Tài khoản',
    label: 'Thời hạn mã truy cập (Access Token)',
    description: 'Thời gian mã truy cập có hiệu lực sau khi đăng nhập.',
    inputType: 'number',
    unit: 'phút',
    min: 5,
    max: 1440,
  },
  REFRESH_TOKEN_EXPIRY_DAYS: {
    group: 'Tài khoản',
    label: 'Thời hạn mã làm mới (Refresh Token)',
    description: 'Thời gian mã làm mới có hiệu lực để cấp lại mã truy cập.',
    inputType: 'number',
    unit: 'ngày',
    min: 1,
    max: 365,
  },
};

function getSettingPresentation(setting: SystemSetting): SettingPresentation {
  return settingPresentations[setting.paramKey] ?? {
    group: 'Khác',
    label: 'Cấu hình bổ sung',
    description: setting.description || 'Chưa có mô tả cho cấu hình này.',
    inputType: /^\d+$/.test(setting.paramValue) ? 'number' : 'text',
  };
}

function validateSetting(
  value: string,
  isTime: boolean,
  isNumeric: boolean,
  min?: number,
  max?: number,
): string | undefined {
  if (!value) return 'Vui lòng nhập giá trị.';
  if (value.length > 100) return 'Giá trị tối đa 100 ký tự.';
  if (isTime && !/^\d{2}:\d{2}(:\d{2})?$/.test(value)) return 'Giờ không hợp lệ (HH:mm).';
  if (isNumeric && !/^\d+$/.test(value)) return 'Giá trị phải là số nguyên không âm.';
  if (isNumeric && min !== undefined && Number(value) < min) return `Giá trị tối thiểu là ${min}.`;
  if (isNumeric && max !== undefined && Number(value) > max) return `Giá trị tối đa là ${max}.`;
  return undefined;
}

export default function SystemSettingsPage() {
  const [settings, setSettings] = useState<SystemSetting[]>([]);
  const [drafts, setDrafts] = useState<Record<string, string>>({});
  const [loading, setLoading] = useState(true);
  const [savingKey, setSavingKey] = useState<string | null>(null);
  const [errors, setErrors] = useState<Record<string, string | undefined>>({});
  const [loadError, setLoadError] = useState('');

  const loadSettings = useCallback(async () => {
    try {
      const rows = await systemAdminApi.getSettings();
      setSettings(rows);
      setDrafts(Object.fromEntries(rows.map((setting) => [setting.paramKey, setting.paramValue])));
      setLoadError('');
    } catch (error) {
      setLoadError(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void loadSettings(); }, [loadSettings]);

  const save = async (setting: SystemSetting) => {
    if (savingKey) return;
    const value = drafts[setting.paramKey]?.trim() ?? '';
    const presentation = getSettingPresentation(setting);
    const isTime = presentation.inputType === 'time';
    const isNumeric = presentation.inputType === 'number';
    const error = validateSetting(value, isTime, isNumeric, presentation.min, presentation.max);
    setErrors((current) => ({ ...current, [setting.paramKey]: error }));
    if (error) return;
    setSavingKey(setting.paramKey);
    try {
      const updated = await systemAdminApi.updateSetting(setting.paramKey, value);
      setSettings((current) => current.map((item) => item.id === updated.id ? updated : item));
      setDrafts((current) => ({ ...current, [updated.paramKey]: updated.paramValue }));
      toast.success(`Đã cập nhật ${getSettingPresentation(updated).label}.`);
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setSavingKey(null);
    }
  };

  return (
    <div className="space-y-6 animate-fade-in">
      <header>
        <p className="text-sm font-medium text-red-700">Quản trị hệ thống</p>
        <h2 className="mt-1 text-xl font-bold sm:text-2xl">Cấu hình hệ thống</h2>
        <p className="mt-1 text-sm text-gray-500">Điều chỉnh các thông số vận hành và xem rõ thông số nào đang ảnh hưởng đến hệ thống.</p>
      </header>

      <section className="overflow-hidden rounded-2xl border border-gray-100 bg-white shadow-sm">
        <div className="flex items-center gap-3 border-b border-gray-100 p-5">
          <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-red-50 text-red-700"><Settings2 size={19} /></span>
          <div><h3 className="font-semibold">Thông số vận hành</h3><p className="text-xs text-gray-500">Giá trị được kiểm tra theo phạm vi cho phép trước khi lưu.</p></div>
        </div>
        <p className="border-b border-amber-100 bg-amber-50 px-5 py-3 text-sm text-amber-900">
          Chỉ thông số có nhãn <strong>Đang áp dụng</strong> mới tác động đến quy trình hiện tại. Các thông số còn lại chỉ được lưu, chưa tự thay đổi hoạt động của hệ thống.
        </p>
        {loading ? <Loading /> : loadError ? <div className="p-4"><ErrorState message={loadError} action={<button type="button" onClick={() => { setLoading(true); void loadSettings(); }} className="min-h-10 rounded-xl border border-red-200 bg-white px-4 text-sm font-semibold text-red-700 hover:bg-red-50">Thử lại</button>} /></div> : settings.length === 0
          ? <p className="p-6 text-sm text-gray-500">Chưa có cấu hình nào được khởi tạo trong cơ sở dữ liệu.</p>
          : <div className="divide-y divide-gray-100">
            {settingGroups.map((group) => {
              const groupSettings = settings.filter((setting) => getSettingPresentation(setting).group === group.id);
              if (groupSettings.length === 0) return null;
              return (
                <section key={group.id} aria-label={group.id}>
                  <div className="bg-gray-50 px-5 py-3">
                    <h4 className="text-sm font-semibold text-gray-900">{group.id}</h4>
                    <p className="mt-0.5 text-xs text-gray-500">{group.description}</p>
                  </div>
                  <div className="divide-y divide-gray-100">
                    {groupSettings.map((setting) => {
                      const value = drafts[setting.paramKey] ?? '';
                      const changed = value !== setting.paramValue;
                      const presentation = getSettingPresentation(setting);
                      const isTime = presentation.inputType === 'time';
                      const isNumeric = presentation.inputType === 'number';
                      const inputId = `system-setting-${setting.id}`;
                      return (
                        <div key={setting.id} className="grid gap-3 p-4 md:grid-cols-[minmax(0,1fr)_220px_auto] md:items-start md:px-5">
                          <div className="min-w-0">
                            <div className="flex flex-wrap items-center gap-2">
                              <h5 className="font-semibold text-gray-900">{presentation.label}</h5>
                              <span className={`rounded-full px-2 py-0.5 text-[10px] font-semibold ${setting.isRuntimeApplied ? 'bg-green-50 text-green-700' : 'bg-amber-100 text-amber-800'}`}>
                                {setting.isRuntimeApplied ? 'Đang áp dụng' : 'Chưa áp dụng tự động'}
                              </span>
                            </div>
                            <p className="mt-1 text-sm leading-5 text-gray-600">{presentation.description}</p>
                            <p className="mt-2 break-all font-mono text-xs text-gray-400">{setting.paramKey}</p>
                          </div>
                          <div className="space-y-1.5">
                            <label htmlFor={inputId} className="flex items-center justify-between gap-2 text-xs font-medium text-gray-600">
                              <span>Giá trị</span>
                              {presentation.unit && <span className="text-gray-400">{presentation.unit}</span>}
                            </label>
                            <input
                              id={inputId}
                              aria-invalid={errors[setting.paramKey] ? true : undefined}
                              type={isTime ? 'time' : isNumeric ? 'number' : 'text'}
                              min={isNumeric ? presentation.min : undefined}
                              max={isNumeric ? presentation.max : undefined}
                              step={isNumeric ? 1 : undefined}
                              value={value}
                              onChange={(event) => {
                                setDrafts((current) => ({ ...current, [setting.paramKey]: event.target.value }));
                                setErrors((current) => ({ ...current, [setting.paramKey]: undefined }));
                              }}
                              className={`min-h-10 w-full rounded-xl border px-3 py-2.5 text-sm focus:border-red-600 focus:outline-none focus:ring-4 focus:ring-red-600/10 ${errors[setting.paramKey] ? 'border-red-500' : 'border-gray-200'}`}
                            />
                            {errors[setting.paramKey] && <p role="alert" className="text-sm text-red-600">{errors[setting.paramKey]}</p>}
                            {isNumeric && presentation.min !== undefined && presentation.max !== undefined && (
                              <p className="text-xs text-gray-400">Cho phép từ {presentation.min} đến {presentation.max}.</p>
                            )}
                          </div>
                          <button
                            type="button"
                            disabled={!changed || savingKey === setting.paramKey}
                            onClick={() => void save(setting)}
                            className="inline-flex min-h-10 items-center justify-center gap-2 rounded-xl bg-red-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-red-800 disabled:cursor-not-allowed disabled:opacity-40"
                          >
                            {savingKey === setting.paramKey ? <LoaderCircle size={16} className="animate-spin" /> : <Save size={16} />}
                            Lưu thay đổi
                          </button>
                        </div>
                      );
                    })}
                  </div>
                </section>
              );
            })}
          </div>}
      </section>
    </div>
  );
}

function Loading() {
  return <div className="flex items-center gap-2 p-6 text-sm text-gray-500"><LoaderCircle size={16} className="animate-spin" />Đang tải cấu hình...</div>;
}
