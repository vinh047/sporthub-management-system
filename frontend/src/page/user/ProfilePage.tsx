import { useEffect, useState, type FormEvent, type ChangeEvent } from 'react';
import toast from 'react-hot-toast';
import { UserRound, Save, Camera, Trash2 } from 'lucide-react';
import { authApi } from '../../api/authApi';
import { avatarApi } from '../../api/avatarApi';
import { getErrorMessage } from '../../api/errors';
import { playerProfileApi } from '../../api/playerProfileApi';
import { useAuthStore } from '../../store/authStore';
import { ErrorState, LoadingState } from '../../components/shared';
import {
  firstError,
  hasErrors,
  maxLength,
  normalizePhone,
  required,
  todayIso,
  validatePhone,
} from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';

type ProfileField = 'fullName' | 'phoneNumber' | 'dateOfBirth';

const inputClass = (error?: string) =>
  `min-h-10 w-full rounded-xl border px-4 py-3 text-base outline-none focus:border-red-500 focus:ring-2 focus:ring-red-100 sm:text-sm ${
    error ? 'border-red-500' : 'border-gray-300'
  }`;

function FieldError({ id, message }: { id: string; message?: string }) {
  if (!message) return null;
  return (
    <p id={id} role="alert" className="mt-1.5 text-sm text-red-600">
      {message}
    </p>
  );
}

const API_BASE_URL = (import.meta.env.VITE_API_URL || 'http://localhost:5000').replace(/\/$/, '');

function getAvatarSrc(url?: string | null) {
  if (!url) return '';

  if (url.startsWith('http://') || url.startsWith('https://')) {
    return url;
  }

  return `${API_BASE_URL}/${url.replace(/^\/+/, '')}`;
}

export default function ProfilePage() {
  const { user, updateUser } = useAuthStore();

  const [fullName, setFullName] = useState(user?.fullName ?? '');
  const [phoneNumber, setPhoneNumber] = useState(user?.phoneNumber ?? '');
  const [avatarUrl, setAvatarUrl] = useState(user?.avatarUrl ?? null);
  const [avatarLoadFailed, setAvatarLoadFailed] = useState(false);
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [previewUrl, setPreviewUrl] = useState('');
  const [loading, setLoading] = useState(false);
  const [avatarLoading, setAvatarLoading] = useState(false);
  const [dateOfBirth, setDateOfBirth] = useState('');
  const [skillLevel, setSkillLevel] = useState('Beginner');
  const [profileLoading, setProfileLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  const [errors, setErrors] = useState<FieldErrors<ProfileField>>({});
  const maxDate = todayIso();

  useEffect(() => {
    let active = true;
    const loadProfile = async () => {
      setProfileLoading(true);
      setLoadError(null);
      try {
        const data = await playerProfileApi.getMyProfile();
        if (!active) return;
        setFullName(data.fullName ?? '');
        setPhoneNumber(data.phoneNumber ?? '');
        setDateOfBirth(data.dateOfBirth ?? '');
        setSkillLevel(data.skillLevel ?? 'Beginner');
        setAvatarUrl(data.avatarUrl ?? null);
        updateUser({ avatarUrl: data.avatarUrl ?? null });
      } catch (error) {
        // Không cho lưu khi chưa tải được hồ sơ, tránh ghi đè trình độ / ngày sinh bằng giá trị mặc định
        if (active) setLoadError(getErrorMessage(error, 'Không thể tải thông tin cá nhân.'));
      } finally {
        if (active) setProfileLoading(false);
      }
    };

    void loadProfile();
    return () => {
      active = false;
    };
  }, [reloadKey, updateUser]);

  useEffect(() => {
    setAvatarLoadFailed(false);
  }, [avatarUrl, previewUrl]);

  useEffect(() => {
    return () => {
      if (previewUrl) {
        URL.revokeObjectURL(previewUrl);
      }
    };
  }, [previewUrl]);

  const handleChooseAvatar = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];

    if (!file) return;

    if (!file.type.startsWith('image/')) {
      toast.error('Vui lòng chọn một tệp hình ảnh.');
      event.target.value = '';
      return;
    }

    if (file.size > 5 * 1024 * 1024) {
      toast.error('Ảnh không được vượt quá 5 MB.');
      event.target.value = '';
      return;
    }

    setSelectedFile(file);
    setPreviewUrl(URL.createObjectURL(file));
  };

  const handleUploadAvatar = async () => {
    if (!selectedFile) {
      toast.error('Vui lòng chọn ảnh trước.');
      return;
    }

    try {
      setAvatarLoading(true);

      const response = await avatarApi.upload(selectedFile);

      if (response?.success === false) {
        toast.error(response.message || 'Tải ảnh lên thất bại.');
        return;
      }

      // API cần trả về data.avatarUrl, data.url hoặc data là URL.
      const data = response?.data;
      const newAvatarUrl = typeof data === 'string' ? data : (data?.avatarUrl ?? data?.url);

      if (!newAvatarUrl) {
        toast.error('Máy chủ chưa trả về địa chỉ ảnh mới. Vui lòng thử lại.');
        return;
      }

      setAvatarUrl(newAvatarUrl);
      updateUser({ avatarUrl: newAvatarUrl });

      setSelectedFile(null);
      setPreviewUrl('');

      toast.success('Cập nhật ảnh đại diện thành công!');
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setAvatarLoading(false);
    }
  };

  const handleDeleteAvatar = async () => {
    if (!avatarUrl) return;

    if (!window.confirm('Bạn có chắc muốn xóa ảnh đại diện?')) {
      return;
    }

    try {
      setAvatarLoading(true);

      const response = await avatarApi.delete();

      if (response?.success === false) {
        toast.error(response.message || 'Xóa ảnh thất bại.');
        return;
      }

      setAvatarUrl(null);
      updateUser({ avatarUrl: null });
      setSelectedFile(null);
      setPreviewUrl('');

      toast.success('Đã xóa ảnh đại diện.');
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setAvatarLoading(false);
    }
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (loading || profileLoading || loadError) return;

    const nextErrors: FieldErrors<ProfileField> = {
      fullName: firstError(required(fullName, 'họ và tên'), maxLength(fullName, 100, 'Họ và tên')),
      phoneNumber: validatePhone(phoneNumber),
      dateOfBirth:
        dateOfBirth && dateOfBirth > maxDate
          ? 'Ngày sinh không được lớn hơn ngày hiện tại.'
          : dateOfBirth && dateOfBirth < '1900-01-01'
            ? 'Ngày sinh không hợp lệ.'
            : undefined,
    };
    setErrors(nextErrors);
    if (hasErrors(nextErrors)) return;

    try {
      setLoading(true);

      // Cập nhật họ tên và số điện thoại
      const accountResponse = await authApi.updateAccount({
        fullName: fullName.trim().replace(/\s+/g, ' '),
        phoneNumber: normalizePhone(phoneNumber),
      });

      if (!accountResponse.success || !accountResponse.data) {
        toast.error(accountResponse.message || 'Cập nhật thông tin thất bại.');
        return;
      }

      // Cập nhật ngày sinh và trình độ người chơi
      await playerProfileApi.updateMyProfile({
        skillLevel,
        dateOfBirth: dateOfBirth || null,
      });

      updateUser({
        fullName: accountResponse.data.fullName,
        phoneNumber: accountResponse.data.phoneNumber,
      });

      setFullName(accountResponse.data.fullName);
      setPhoneNumber(accountResponse.data.phoneNumber);

      toast.success('Cập nhật thông tin cá nhân thành công!');
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  };

  const displayedAvatar = previewUrl || getAvatarSrc(avatarUrl);

  const clearError = (field: ProfileField) => {
    if (errors[field]) setErrors((prev) => ({ ...prev, [field]: undefined }));
  };

  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <div>
        <p className="text-sm font-medium uppercase text-red-600">Tài khoản người chơi</p>
        <h1 className="mt-1 text-2xl font-bold text-gray-900">Hồ sơ cá nhân</h1>
        <p className="mt-2 text-sm text-gray-500">Quản lý thông tin cá nhân và thông tin liên hệ của bạn.</p>
      </div>

      {profileLoading && <LoadingState label="Đang tải hồ sơ..." />}
      {loadError && (
        <ErrorState
          message={loadError}
          action={
            <button
              type="button"
              onClick={() => setReloadKey((k) => k + 1)}
              className="min-h-10 rounded-xl border border-red-300 bg-white px-4 text-sm font-semibold text-red-700"
            >
              Thử lại
            </button>
          }
        />
      )}

      <section className="rounded-2xl border border-gray-200 bg-white p-4 shadow-sm sm:p-6">
        <div className="flex flex-col gap-5 border-b border-gray-100 pb-6 sm:flex-row sm:items-center">
          <div className="relative h-24 w-24 shrink-0">
            {displayedAvatar && !avatarLoadFailed ? (
              <img
                src={displayedAvatar}
                alt="Ảnh đại diện"
                width={96}
                height={96}
                className="h-24 w-24 rounded-full border border-gray-200 object-cover"
                onError={() => setAvatarLoadFailed(true)}
              />
            ) : (
              <div className="flex h-24 w-24 items-center justify-center rounded-full bg-red-50 text-red-600">
                <UserRound size={42} />
              </div>
            )}

            <label
              htmlFor="avatarFile"
              className="absolute bottom-0 right-0 flex h-10 w-10 cursor-pointer items-center justify-center rounded-full border-2 border-white bg-red-600 text-white shadow transition hover:bg-red-700 focus-within:ring-2 focus-within:ring-red-300"
              title="Chọn ảnh đại diện"
            >
              <Camera size={17} aria-hidden="true" />
              <span className="sr-only">Chọn ảnh đại diện</span>
            </label>

            <input
              id="avatarFile"
              type="file"
              accept="image/jpeg,image/png,image/webp,.jfif"
              onChange={handleChooseAvatar}
              className="sr-only"
            />
          </div>

          <div className="min-w-0 flex-1">
            <h2 className="break-words font-bold text-gray-900">{user?.fullName}</h2>
            <p className="mt-1 text-sm text-gray-500">Ảnh đại diện tài khoản</p>
            <p className="mt-2 text-xs text-gray-500">
              Chọn ảnh JPG/JPEG, PNG hoặc WEBP. Dung lượng tối đa 5 MB.
            </p>

            {selectedFile && (
              <p className="mt-2 truncate text-sm text-green-700">Đã chọn: {selectedFile.name}</p>
            )}

            <div className="mt-3 flex flex-wrap gap-2">
              <button
                type="button"
                onClick={handleUploadAvatar}
                disabled={!selectedFile || avatarLoading}
                className="min-h-10 rounded-lg bg-red-600 px-4 py-2 text-sm font-semibold text-white transition hover:bg-red-700 disabled:cursor-not-allowed disabled:opacity-50"
              >
                {avatarLoading ? 'Đang xử lý...' : 'Lưu ảnh đại diện'}
              </button>

              {avatarUrl && (
                <button
                  type="button"
                  onClick={handleDeleteAvatar}
                  disabled={avatarLoading}
                  className="flex min-h-10 items-center gap-2 rounded-lg border border-gray-300 px-4 py-2 text-sm font-medium text-gray-700 transition hover:bg-gray-50 disabled:opacity-50"
                >
                  <Trash2 size={16} />
                  Xóa ảnh
                </button>
              )}
            </div>
          </div>
        </div>

        <form onSubmit={handleSubmit} noValidate className="mt-6 space-y-5">
          <div>
            <label htmlFor="fullName" className="mb-2 block text-sm font-medium text-gray-700">
              Họ và tên
            </label>
            <input
              id="fullName"
              type="text"
              value={fullName}
              onChange={(event) => {
                setFullName(event.target.value);
                clearError('fullName');
              }}
              placeholder="Nhập họ và tên"
              autoComplete="name"
              maxLength={100}
              aria-invalid={errors.fullName ? true : undefined}
              aria-describedby={errors.fullName ? 'fullName-error' : undefined}
              className={inputClass(errors.fullName)}
            />
            <FieldError id="fullName-error" message={errors.fullName} />
          </div>

          <div>
            <label htmlFor="phoneNumber" className="mb-2 block text-sm font-medium text-gray-700">
              Số điện thoại
            </label>
            <input
              id="phoneNumber"
              type="tel"
              value={phoneNumber}
              onChange={(event) => {
                setPhoneNumber(event.target.value);
                clearError('phoneNumber');
              }}
              placeholder="VD: 0912345678"
              inputMode="tel"
              autoComplete="tel"
              maxLength={15}
              aria-invalid={errors.phoneNumber ? true : undefined}
              aria-describedby={errors.phoneNumber ? 'phoneNumber-error' : undefined}
              className={inputClass(errors.phoneNumber)}
            />
            <FieldError id="phoneNumber-error" message={errors.phoneNumber} />
          </div>

          <div>
            <label htmlFor="dateOfBirth" className="mb-2 block text-sm font-medium text-gray-700">
              Ngày sinh
            </label>

            <input
              id="dateOfBirth"
              type="date"
              value={dateOfBirth}
              min="1900-01-01"
              max={maxDate}
              onChange={(event) => {
                setDateOfBirth(event.target.value);
                clearError('dateOfBirth');
              }}
              aria-invalid={errors.dateOfBirth ? true : undefined}
              aria-describedby={errors.dateOfBirth ? 'dateOfBirth-error' : undefined}
              className={inputClass(errors.dateOfBirth)}
            />
            <FieldError id="dateOfBirth-error" message={errors.dateOfBirth} />
          </div>

          <div className="flex justify-end border-t border-gray-100 pt-5">
            <button
              type="submit"
              disabled={loading || profileLoading || Boolean(loadError)}
              className="flex min-h-10 w-full items-center justify-center gap-2 rounded-xl bg-red-600 px-5 py-3 sm:w-auto text-sm font-semibold text-white transition hover:bg-red-700 disabled:cursor-not-allowed disabled:opacity-50"
            >
              <Save size={17} />
              {loading ? 'Đang lưu...' : 'Lưu thay đổi'}
            </button>
          </div>
        </form>
      </section>
    </div>
  );
}
