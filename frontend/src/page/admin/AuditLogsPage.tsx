import { useCallback, useEffect, useState } from 'react';
import { LoaderCircle, ScrollText } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { systemAdminApi } from '../../api/systemAdminApi';
import type { SystemAuditLog } from '../../api/systemAdminApi';
import { ErrorState } from '../../components/shared';

const ACTION_LABELS: Record<string, string> = {
  CREATE: 'Tạo mới',
  UPDATE: 'Cập nhật',
  DELETE: 'Xóa',
  EXECUTE: 'Thao tác',
};

export default function AuditLogsPage() {
  const [logs, setLogs] = useState<SystemAuditLog[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');

  const loadLogs = useCallback(async () => {
    try {
      setLogs(await systemAdminApi.getAuditLogs());
      setLoadError('');
    } catch (error) {
      setLoadError(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void loadLogs(); }, [loadLogs]);

  return (
    <div className="space-y-6 animate-fade-in">
      <header>
        <p className="text-sm font-medium text-red-700">Quản trị hệ thống</p>
        <h2 className="mt-1 text-xl font-bold sm:text-2xl">Nhật ký thao tác</h2>
        <p className="mt-1 text-sm text-gray-500">100 thao tác ghi dữ liệu thành công gần nhất của nhân viên và quản trị viên.</p>
      </header>

      <section className="overflow-hidden rounded-2xl border border-gray-100 bg-white shadow-sm">
        <div className="flex items-center gap-3 border-b border-gray-100 p-5">
          <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-red-50 text-red-700"><ScrollText size={19} /></span>
          <div><h3 className="font-semibold">Lịch sử gần đây</h3><p className="text-xs text-gray-500">Không lưu nội dung yêu cầu để tránh ghi lại dữ liệu cá nhân hoặc thông tin nhạy cảm.</p></div>
        </div>
        {loading ? <Loading /> : loadError ? <div className="p-4"><ErrorState message={loadError} action={<button type="button" onClick={() => { setLoading(true); void loadLogs(); }} className="min-h-10 rounded-xl border border-red-200 bg-white px-4 text-sm font-semibold text-red-700 hover:bg-red-50">Thử lại</button>} /></div> : logs.length === 0
          ? <p className="p-6 text-sm text-gray-500">Chưa có thao tác nào được ghi nhận.</p>
          : <div className="scroll-x">
            <table className="w-full min-w-[760px] text-left text-sm">
              <thead className="bg-gray-50 text-xs uppercase text-gray-500">
                <tr><th className="px-5 py-3 font-semibold">Thời gian</th><th className="px-5 py-3 font-semibold">Người thao tác</th><th className="px-5 py-3 font-semibold">Hành động</th><th className="px-5 py-3 font-semibold">Đối tượng</th><th className="px-5 py-3 font-semibold">Mã bản ghi</th><th className="px-5 py-3 font-semibold">IP</th></tr>
              </thead>
              <tbody className="divide-y divide-gray-100">
                {logs.map((log) => (
                  <tr key={log.id} className="text-gray-700">
                    <td className="whitespace-nowrap px-5 py-3">{new Date(log.timestamp).toLocaleString('vi-VN')}</td>
                    <td className="max-w-[220px] break-words px-5 py-3 font-medium">{log.userName} <span className="text-xs text-gray-400">#{log.userId}</span></td>
                    <td className="px-5 py-3">{ACTION_LABELS[log.actionCode] ?? log.actionCode}</td>
                    <td className="px-5 py-3">{log.targetTable}</td>
                    <td className="max-w-[160px] break-all px-5 py-3">{log.recordId || '—'}</td>
                    <td className="whitespace-nowrap px-5 py-3">{log.ipAddress || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>}
      </section>
    </div>
  );
}

function Loading() {
  return <div className="flex items-center gap-2 p-6 text-sm text-gray-500"><LoaderCircle size={16} className="animate-spin" />Đang tải nhật ký...</div>;
}
