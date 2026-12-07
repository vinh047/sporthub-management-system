import { useCallback, useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import { LoaderCircle, Save, Settings2 } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { systemAdminApi } from '../../api/systemAdminApi';
import type { SystemSetting } from '../../api/systemAdminApi';
import { ErrorState } from '../../components/shared';

/** Kiểm giá trị cấu hình theo kiểu suy ra từ khoá / giá trị hiện tại (máy chủ kiểm lại) */
function validateSetting(value: string, isTime: boolean, isNumeric: boolean): string | undefined {
  if (!value) return 'Vui lòng nhập giá trị.';
  if (value.length > 100) return 'Giá trị tối đa 100 ký tự.';
  if (isTime && !/^\d{2}:\d{2}(:\d{2})?$/.test(value)) return 'Giờ không hợp lệ (HH:mm).';
  if (isNumeric && !/^\d+$/.test(value)) return 'Giá trị phải là số nguyên không âm.';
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
    const isTime = setting.paramKey.startsWith('PEAK_HOURS_');
    const isNumeric = !isTime && /^\d+$/.test(setting.paramValue);
    const error = validateSetting(value, isTime, isNumeric);
    setErrors((current) => ({ ...current, [setting.paramKey]: error }));
    if (error) return;
    setSavingKey(setting.paramKey);
    try {
      const updated = await systemAdminApi.updateSetting(setting.paramKey, value);
      setSettings((current) => current.map((item) => item.id === updated.id ? updated : item));
      setDrafts((current) => ({ ...current, [updated.paramKey]: updated.paramValue }));
      toast.success(`Đã cập nhật ${updated.paramKey}.`);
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
        <p className="mt-1 text-sm text-gray-500">Chỉnh các tham số vận hành đã được khởi tạo trong cơ sở dữ liệu.</p>
      </header>

      <section className="overflow-hidden rounded-2xl border border-gray-100 bg-white shadow-sm">
        <div className="flex items-center gap-3 border-b border-gray-100 p-5">
          <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-red-50 text-red-700"><Settings2 size={19} /></span>
          <div><h3 className="font-semibold">Tham số vận hành</h3><p className="text-xs text-gray-500">Giá trị được kiểm tra theo từng loại cấu hình trước khi lưu.</p></div>
        </div>
        {loading ? <Loading /> : loadError ? <div className="p-4"><ErrorState message={loadError} action={<button type="button" onClick={() => { setLoading(true); void loadSettings(); }} className="min-h-10 rounded-xl border border-red-200 bg-white px-4 text-sm font-semibold text-red-700 hover:bg-red-50">Thử lại</button>} /></div> : settings.length === 0
          ? <p className="p-6 text-sm text-gray-500">Chưa có cấu hình nào được khởi tạo trong cơ sở dữ liệu.</p>
          : <div className="divide-y divide-gray-100">
            {settings.map((setting) => {
              const value = drafts[setting.paramKey] ?? '';
              const changed = value !== setting.paramValue;
              const isTime = setting.paramKey.startsWith('PEAK_HOURS_');
              const isNumeric = !isTime && /^\d+$/.test(setting.paramValue);
              return (
                <div key={setting.id} className="grid gap-3 p-4 md:grid-cols-[minmax(0,1fr)_220px_auto] md:items-start md:px-5">
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <p className="break-all font-mono text-sm font-semibold text-gray-900">{setting.paramKey}</p>
                      <span className={`rounded-full px-2 py-0.5 text-[10px] font-semibold ${setting.isRuntimeApplied ? 'bg-green-50 text-green-700' : 'bg-gray-100 text-gray-500'}`}>
                        {setting.isRuntimeApplied ? 'Đang áp dụng' : 'Chưa áp dụng khi chạy'}
                      </span>
                    </div>
                    <p className="mt-1 text-sm text-gray-500">{setting.description || 'Không có mô tả.'}</p>
                  </div>
                  <div className="space-y-1">
                  <input
                    aria-label={setting.paramKey}
                    aria-invalid={errors[setting.paramKey] ? true : undefined}
                    type={isTime ? 'time' : isNumeric ? 'number' : 'text'}
                    min={isNumeric ? 0 : undefined}
                    value={value}
                    onChange={(event) => setDrafts((current) => ({ ...current, [setting.paramKey]: event.target.value }))}
                    className={`min-h-10 w-full rounded-xl border px-3 py-2.5 text-sm focus:border-red-600 focus:outline-none focus:ring-4 focus:ring-red-600/10 ${errors[setting.paramKey] ? 'border-red-500' : 'border-gray-200'}`}
                  />
                  {errors[setting.paramKey] && <p role="alert" className="text-sm text-red-600">{errors[setting.paramKey]}</p>}
                  </div>
                  <button
                    type="button"
                    disabled={!changed || savingKey === setting.paramKey}
                    onClick={() => void save(setting)}
                    className="inline-flex min-h-10 items-center justify-center gap-2 rounded-xl bg-red-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-red-800 disabled:cursor-not-allowed disabled:opacity-40"
                  >
                    {savingKey === setting.paramKey ? <LoaderCircle size={16} className="animate-spin" /> : <Save size={16} />}
                    Lưu
                  </button>
                </div>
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
