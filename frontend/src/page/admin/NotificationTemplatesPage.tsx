import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import { Bell, LoaderCircle, Megaphone, Plus, Save, Search, Send, X } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { systemAdminApi } from '../../api/systemAdminApi';
import type { NotificationRecipient, NotificationTemplate } from '../../api/systemAdminApi';
import { ErrorState } from '../../components/shared';
import { firstError, hasErrors, maxLength, required } from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';

export default function NotificationTemplatesPage() {
  const [templates, setTemplates] = useState<NotificationTemplate[]>([]);
  const [drafts, setDrafts] = useState<Record<number, { titlePattern: string; bodyPattern: string }>>({});
  const [loading, setLoading] = useState(true);
  const [savingId, setSavingId] = useState<number | null>(null);
  const [creating, setCreating] = useState(false);
  const [createForm, setCreateForm] = useState({ templateCode: '', titlePattern: '', bodyPattern: '' });
  const [recipientMode, setRecipientMode] = useState<'AllActiveUsers' | 'SelectedUsers'>('AllActiveUsers');
  const [recipientQuery, setRecipientQuery] = useState('');
  const [recipientMatches, setRecipientMatches] = useState<NotificationRecipient[]>([]);
  const [selectedRecipients, setSelectedRecipients] = useState<NotificationRecipient[]>([]);
  const [searchingRecipients, setSearchingRecipients] = useState(false);
  const [sendingAnnouncement, setSendingAnnouncement] = useState(false);
  const [announcement, setAnnouncement] = useState({ templateCode: 'ADMIN_ANNOUNCEMENT', title: '', content: '' });
  const [announceErrors, setAnnounceErrors] = useState<FieldErrors<'title' | 'content' | 'recipients'>>({});
  const [createErrors, setCreateErrors] = useState<FieldErrors<'templateCode' | 'titlePattern' | 'bodyPattern'>>({});
  const [draftErrors, setDraftErrors] = useState<Record<number, string | undefined>>({});
  const [loadError, setLoadError] = useState('');

  const loadTemplates = useCallback(async () => {
    try {
      const rows = await systemAdminApi.getNotificationTemplates();
      setTemplates(rows);
      setDrafts(Object.fromEntries(rows.map((template) => [
        template.id,
        { titlePattern: template.titlePattern, bodyPattern: template.bodyPattern },
      ])));
      setLoadError('');
    } catch (error) {
      setLoadError(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void loadTemplates(); }, [loadTemplates]);

  useEffect(() => {
    const keyword = recipientQuery.trim();
    if (recipientMode !== 'SelectedUsers' || keyword.length < 2) {
      setRecipientMatches([]);
      setSearchingRecipients(false);
      return;
    }

    let active = true;
    const timer = window.setTimeout(async () => {
      setSearchingRecipients(true);
      try {
        const matches = await systemAdminApi.searchNotificationRecipients(keyword);
        if (active) setRecipientMatches(matches);
      } catch (error) {
        if (active) toast.error(getErrorMessage(error));
      } finally {
        if (active) setSearchingRecipients(false);
      }
    }, 300);

    return () => {
      active = false;
      window.clearTimeout(timer);
    };
  }, [recipientMode, recipientQuery]);

  const save = async (template: NotificationTemplate) => {
    const draft = drafts[template.id];
    if (!draft || savingId !== null) return;
    const draftError = firstError(
      required(draft.titlePattern, 'tiêu đề'),
      maxLength(draft.titlePattern, 200, 'Tiêu đề'),
      required(draft.bodyPattern, 'nội dung'),
      maxLength(draft.bodyPattern, 2000, 'Nội dung'),
    );
    setDraftErrors((current) => ({ ...current, [template.id]: draftError }));
    if (draftError) return;
    setSavingId(template.id);
    try {
      const updated = await systemAdminApi.updateNotificationTemplate(template.templateCode, {
        titlePattern: draft.titlePattern.trim(),
        bodyPattern: draft.bodyPattern.trim(),
      });
      setTemplates((current) => current.map((item) => item.id === updated.id ? updated : item));
      setDrafts((current) => ({ ...current, [updated.id]: { titlePattern: updated.titlePattern, bodyPattern: updated.bodyPattern } }));
      toast.success(`Đã cập nhật mẫu ${updated.templateCode}.`);
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setSavingId(null);
    }
  };

  const create = async (event: FormEvent) => {
    event.preventDefault();
    if (creating) return;
    const code = createForm.templateCode.trim().toUpperCase();
    const nextErrors = {
      templateCode: firstError(
        required(code, 'mã mẫu'),
        maxLength(code, 64, 'Mã mẫu'),
        /^[A-Z0-9_-]+$/.test(code) ? undefined : 'Mã mẫu chỉ gồm chữ không dấu, số, "-" hoặc "_".',
      ),
      titlePattern: firstError(required(createForm.titlePattern, 'tiêu đề'), maxLength(createForm.titlePattern, 200, 'Tiêu đề')),
      bodyPattern: firstError(required(createForm.bodyPattern, 'nội dung'), maxLength(createForm.bodyPattern, 2000, 'Nội dung')),
    };
    setCreateErrors(nextErrors);
    if (hasErrors(nextErrors)) return;
    setCreating(true);
    try {
      await systemAdminApi.createNotificationTemplate({
        ...createForm,
        templateCode: createForm.templateCode.trim().toUpperCase(),
        titlePattern: createForm.titlePattern.trim(),
        bodyPattern: createForm.bodyPattern.trim(),
      });
      setCreateForm({ templateCode: '', titlePattern: '', bodyPattern: '' });
      toast.success('Đã tạo mẫu thông báo.');
      await loadTemplates();
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setCreating(false);
    }
  };

  const addRecipient = (recipient: NotificationRecipient) => {
    setSelectedRecipients((current) =>
      current.some((selected) => selected.id === recipient.id)
        ? current
        : [...current, recipient],
    );
    setRecipientQuery('');
    setRecipientMatches([]);
  };

  const sendAnnouncement = async (event: FormEvent) => {
    event.preventDefault();
    if (sendingAnnouncement) return;
    const isAdminAnnouncement = announcement.templateCode === 'ADMIN_ANNOUNCEMENT';
    const nextErrors = {
      title: isAdminAnnouncement
        ? firstError(required(announcement.title, 'tiêu đề'), maxLength(announcement.title, 150, 'Tiêu đề'))
        : undefined,
      content: isAdminAnnouncement
        ? firstError(required(announcement.content, 'nội dung'), maxLength(announcement.content, 2000, 'Nội dung'))
        : undefined,
      recipients: recipientMode === 'SelectedUsers' && selectedRecipients.length === 0 ? 'Vui lòng chọn ít nhất một người nhận.' : undefined,
    };
    setAnnounceErrors(nextErrors);
    if (hasErrors(nextErrors)) return;
    const recipientCount = recipientMode === 'AllActiveUsers'
      ? 'tất cả tài khoản đang hoạt động'
      : `${selectedRecipients.length} tài khoản đã chọn`;
    if (!window.confirm(`Gửi thông báo "${announcement.title.trim()}" đến ${recipientCount}?`)) return;

    setSendingAnnouncement(true);
    try {
      const result = await systemAdminApi.sendAnnouncement({
        templateCode: announcement.templateCode,
        title: announcement.title.trim(),
        content: announcement.content.trim(),
        recipientMode,
        recipientIds: recipientMode === 'SelectedUsers'
          ? selectedRecipients.map((recipient) => recipient.id)
          : [],
      });
      toast.success(`Đã gửi và lưu thông báo cho ${result.recipientCount} tài khoản.`);
      setAnnouncement({ templateCode: 'ADMIN_ANNOUNCEMENT', title: '', content: '' });
      setSelectedRecipients([]);
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setSendingAnnouncement(false);
    }
  };

  return (
    <div className="space-y-6 animate-fade-in">
      <header>
        <p className="text-sm font-medium text-red-700">CRM · Trung tâm thông báo</p>
        <h2 className="mt-1 text-xl font-bold sm:text-2xl">Thông báo & CRM</h2>
        <p className="mt-1 text-sm text-gray-500">Quản lý nội dung mẫu được dùng trong thông báo và các job chăm sóc khách hàng tự động.</p>
      </header>

      <form onSubmit={sendAnnouncement} noValidate className="space-y-5 rounded-2xl border border-red-100 bg-white p-4 shadow-sm sm:p-5 md:p-6">
        <div className="flex items-center gap-3">
          <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-red-50 text-red-700"><Megaphone size={19} /></span>
          <div><h3 className="font-semibold">Gửi thông báo bảo trì / hệ thống</h3><p className="text-xs text-gray-500">Thông báo được lưu vào hộp thư trong app và đẩy tức thời cho người nhận đang trực tuyến.</p></div>
        </div>

        <Field label="Mẫu thông báo">
          <select
            value={announcement.templateCode}
            onChange={(event) => {
              const templateCode = event.target.value;
              setAnnouncement((current) => ({
                ...current,
                templateCode,
                title: '',
                content: '',
              }));
            }}
            className={inputClass}
          >
            {templates.map((template) => (
              <option key={template.id} value={template.templateCode}>
                {template.templateCode}
              </option>
            ))}
            {!templates.some((template) => template.templateCode === 'ADMIN_ANNOUNCEMENT') && (
              <option value="ADMIN_ANNOUNCEMENT">ADMIN_ANNOUNCEMENT</option>
            )}
          </select>
        </Field>

        <div className="grid gap-3 sm:grid-cols-2">
          <label className={`cursor-pointer rounded-xl border p-4 ${recipientMode === 'AllActiveUsers' ? 'border-red-300 bg-red-50' : 'border-gray-200'}`}>
            <span className="flex items-start gap-3">
              <input type="radio" name="recipientMode" checked={recipientMode === 'AllActiveUsers'} onChange={() => setRecipientMode('AllActiveUsers')} className="mt-1 accent-red-700" />
              <span><span className="block text-sm font-semibold">Tất cả tài khoản hoạt động</span><span className="mt-1 block text-xs text-gray-500">Gồm người chơi, nhân viên và quản trị viên.</span></span>
            </span>
          </label>
          <label className={`cursor-pointer rounded-xl border p-4 ${recipientMode === 'SelectedUsers' ? 'border-red-300 bg-red-50' : 'border-gray-200'}`}>
            <span className="flex items-start gap-3">
              <input type="radio" name="recipientMode" checked={recipientMode === 'SelectedUsers'} onChange={() => setRecipientMode('SelectedUsers')} className="mt-1 accent-red-700" />
              <span><span className="block text-sm font-semibold">Chọn người nhận</span><span className="mt-1 block text-xs text-gray-500">Tìm theo tên hoặc số điện thoại.</span></span>
            </span>
          </label>
        </div>

        {recipientMode === 'SelectedUsers' && (
          <div className="space-y-3">
            <label className="relative block">
              <Search size={17} className="absolute left-3 top-1/2 -translate-y-1/2 text-gray-400" />
              <input
                value={recipientQuery}
                onChange={(event) => setRecipientQuery(event.target.value)}
                placeholder="Nhập ít nhất 2 ký tự để tìm tài khoản..."
                className={`${inputClass} pl-10`}
              />
            </label>
            {searchingRecipients && <p className="flex items-center gap-2 text-xs text-gray-500"><LoaderCircle size={14} className="animate-spin" />Đang tìm người nhận...</p>}
            {recipientMatches.length > 0 && (
              <ul className="max-h-56 divide-y divide-gray-100 overflow-y-auto rounded-xl border border-gray-200">
                {recipientMatches.map((recipient) => (
                  <li key={recipient.id}>
                    <button type="button" onClick={() => addRecipient(recipient)} className="flex w-full items-center justify-between gap-3 px-4 py-3 text-left hover:bg-gray-50">
                      <span className="min-w-0"><span className="block truncate text-sm font-medium">{recipient.fullName}</span><span className="text-xs text-gray-500">{recipient.phoneNumber} · {roleLabel(recipient.roleCode)}</span></span>
                      <Plus size={16} className="shrink-0 text-red-700" />
                    </button>
                  </li>
                ))}
              </ul>
            )}
            {selectedRecipients.length > 0 && (
              <div className="flex flex-wrap gap-2">
                {selectedRecipients.map((recipient) => (
                  <span key={recipient.id} className="inline-flex max-w-full items-center gap-2 rounded-full bg-gray-100 py-1 pl-3 pr-1 text-xs">
                    <span className="truncate">{recipient.fullName}</span>
                    <button type="button" onClick={() => setSelectedRecipients((current) => current.filter((item) => item.id !== recipient.id))} aria-label={`Bỏ ${recipient.fullName}`} className="grid h-8 w-8 shrink-0 place-items-center rounded-full hover:bg-gray-200"><X size={14} /></button>
                  </span>
                ))}
              </div>
            )}
            <p className="text-xs text-gray-500">Đã chọn {selectedRecipients.length} người nhận. Có thể chọn tối đa 500 tài khoản mỗi lần gửi.</p>
            {announceErrors.recipients && <p role="alert" className="text-sm text-red-600">{announceErrors.recipients}</p>}
          </div>
        )}

        {announcement.templateCode === 'ADMIN_ANNOUNCEMENT' ? (
          <div className="grid gap-4 md:grid-cols-2">
            <Field label="Tiêu đề" error={announceErrors.title}><input required maxLength={150} value={announcement.title} onChange={(event) => setAnnouncement((current) => ({ ...current, title: event.target.value }))} placeholder="VD: Lịch bảo trì hệ thống" className={inputClass} /></Field>
            <Field label="Nội dung" error={announceErrors.content}><textarea required maxLength={2000} rows={3} value={announcement.content} onChange={(event) => setAnnouncement((current) => ({ ...current, content: event.target.value }))} placeholder="Nêu thời gian bảo trì và dịch vụ bị ảnh hưởng..." className={inputClass} /></Field>
          </div>
        ) : (
          (() => {
            const selectedTemplate = templates.find((template) => template.templateCode === announcement.templateCode);
            return selectedTemplate ? (
              <div className="rounded-xl border border-dashed border-gray-200 bg-gray-50 p-4">
                <p className="mb-2 text-xs font-semibold uppercase text-gray-500">Nội dung mẫu sẽ được áp dụng</p>
                <p className="break-words font-semibold text-gray-900">{selectedTemplate.titlePattern}</p>
                <p className="mt-1 whitespace-pre-wrap break-words text-sm text-gray-600">{selectedTemplate.bodyPattern}</p>
              </div>
            ) : null;
          })()
        )}

        {announcement.templateCode === 'ADMIN_ANNOUNCEMENT' && (announcement.title || announcement.content) && (
          <div className="rounded-xl border border-dashed border-gray-200 bg-gray-50 p-4">
            <p className="mb-2 text-xs font-semibold uppercase text-gray-500">Xem trước</p>
            <p className="break-words font-semibold text-gray-900">{announcement.title || 'Tiêu đề thông báo'}</p>
            <p className="mt-1 whitespace-pre-wrap break-words text-sm text-gray-600">{announcement.content || 'Nội dung thông báo'}</p>
          </div>
        )}

        <button type="submit" disabled={sendingAnnouncement || (recipientMode === 'SelectedUsers' && selectedRecipients.length === 0)} className="inline-flex min-h-10 w-full items-center sm:w-auto justify-center gap-2 rounded-xl bg-red-700 px-5 py-3 text-sm font-semibold text-white hover:bg-red-800 disabled:cursor-not-allowed disabled:opacity-50">
          {sendingAnnouncement ? <LoaderCircle size={16} className="animate-spin" /> : <Send size={16} />}
          Gửi thông báo
        </button>
      </form>

      <form onSubmit={create} noValidate className="space-y-4 rounded-2xl border border-gray-100 bg-white p-4 shadow-sm sm:p-5 md:p-6">
        <h3 className="flex items-center gap-2 font-semibold"><Plus size={18} className="text-red-700" />Tạo mẫu thông báo</h3>
        <div className="grid gap-4 md:grid-cols-2">
          <Field label="Mã mẫu" error={createErrors.templateCode}><input required maxLength={64} pattern="[A-Za-z0-9_-]+" value={createForm.templateCode} onChange={(event) => setCreateForm((form) => ({ ...form, templateCode: event.target.value.toUpperCase() }))} placeholder="VD: SOCIAL_REMINDER" className={inputClass} /></Field>
          <Field label="Tiêu đề" error={createErrors.titlePattern}><input required maxLength={200} value={createForm.titlePattern} onChange={(event) => setCreateForm((form) => ({ ...form, titlePattern: event.target.value }))} className={inputClass} /></Field>
          <div className="md:col-span-2"><Field label="Nội dung" error={createErrors.bodyPattern}><textarea required maxLength={2000} rows={3} value={createForm.bodyPattern} onChange={(event) => setCreateForm((form) => ({ ...form, bodyPattern: event.target.value }))} className={inputClass} /></Field></div>
        </div>
        <button type="submit" disabled={creating} className="inline-flex min-h-10 items-center gap-2 rounded-xl bg-red-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-red-800 disabled:opacity-50">
          {creating ? <LoaderCircle size={16} className="animate-spin" /> : <Plus size={16} />}Tạo mẫu
        </button>
      </form>

      <section className="space-y-4">
        <div className="flex items-center gap-3">
          <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-red-50 text-red-700"><Bell size={19} /></span>
          <div><h3 className="font-semibold">Mẫu hiện có</h3><p className="text-xs text-gray-500">Mã mẫu không thể đổi hoặc xóa để giữ nguyên liên kết với các nghiệp vụ tự động.</p></div>
        </div>
        {loading ? <Loading /> : loadError ? <ErrorState message={loadError} action={<button type="button" onClick={() => { setLoading(true); void loadTemplates(); }} className="min-h-10 rounded-xl border border-red-200 bg-white px-4 text-sm font-semibold text-red-700 hover:bg-red-50">Thử lại</button>} /> : templates.length === 0
          ? <div className="rounded-2xl border border-dashed border-gray-200 bg-white p-8 text-center text-sm text-gray-500">Chưa có mẫu thông báo.</div>
          : <div className="grid gap-4 xl:grid-cols-2">
            {templates.map((template) => {
              const draft = drafts[template.id] ?? { titlePattern: template.titlePattern, bodyPattern: template.bodyPattern };
              const changed = draft.titlePattern !== template.titlePattern || draft.bodyPattern !== template.bodyPattern;
              return (
                <article key={template.id} className="min-w-0 space-y-4 rounded-2xl border border-gray-100 bg-white p-4 shadow-sm sm:p-5">
                  <div><p className="break-all font-mono text-xs font-semibold text-red-700">{template.templateCode}</p><p className="mt-1 text-xs text-gray-400">Có thể dùng biến dạng {'{FullName}'}, {'{PromoCode}'} tùy luồng gửi.</p></div>
                  <Field label="Tiêu đề"><input maxLength={200} value={draft.titlePattern} onChange={(event) => setDrafts((current) => ({ ...current, [template.id]: { ...draft, titlePattern: event.target.value } }))} className={inputClass} /></Field>
                  <Field label="Nội dung"><textarea rows={3} maxLength={2000} value={draft.bodyPattern} onChange={(event) => setDrafts((current) => ({ ...current, [template.id]: { ...draft, bodyPattern: event.target.value } }))} className={inputClass} /></Field>
                  {draftErrors[template.id] && <p role="alert" className="text-sm text-red-600">{draftErrors[template.id]}</p>}
                  <button type="button" disabled={!changed || savingId === template.id} onClick={() => void save(template)} className="inline-flex min-h-10 items-center gap-2 rounded-xl bg-red-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-red-800 disabled:cursor-not-allowed disabled:opacity-40">
                    {savingId === template.id ? <LoaderCircle size={16} className="animate-spin" /> : <Save size={16} />}Lưu thay đổi
                  </button>
                </article>
              );
            })}
          </div>}
      </section>
    </div>
  );
}

const inputClass = 'w-full rounded-xl border border-gray-200 bg-white px-3 py-2.5 text-sm focus:border-red-600 focus:outline-none focus:ring-4 focus:ring-red-600/10';

function Field({ label, error, children }: { label: string; error?: string; children: React.ReactNode }) {
  return (
    <label className="block min-w-0 space-y-1.5">
      <span className="text-sm font-medium text-gray-700">{label}</span>
      {children}
      {error && <span role="alert" className="block text-sm text-red-600">{error}</span>}
    </label>
  );
}

function Loading() {
  return <div className="flex items-center gap-2 rounded-xl bg-white p-5 text-sm text-gray-500"><LoaderCircle size={16} className="animate-spin" />Đang tải dữ liệu...</div>;
}

function roleLabel(roleCode: string) {
  switch (roleCode) {
    case 'ADMIN': return 'Quản trị';
    case 'STAFF': return 'Nhân viên';
    case 'PLAYER': return 'Người chơi';
    default: return roleCode;
  }
}
