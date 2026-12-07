import { useEffect, useRef, useState } from 'react';
import { Bell, RefreshCw } from 'lucide-react';
import { useNotificationStore } from '../store/notificationStore';
import Dialog from './ui/Dialog';

export default function NotificationBell() {
  const [isOpen, setIsOpen] = useState(false);
  const [selectedNotificationId, setSelectedNotificationId] = useState<number | null>(null);
  const wrapperRef = useRef<HTMLDivElement>(null);

  const { notifications, unreadCount, isLoading, error, fetchNotifications, markAsRead, markAllAsRead } =
    useNotificationStore();

  useEffect(() => {
    void fetchNotifications();
  }, [fetchNotifications]);

  const handleToggle = () => {
    setIsOpen((previous) => !previous);
  };

  const handleRead = async (id: number) => {
    await markAsRead(id);
  };
  const selectedNotification = notifications.find((item) => item.id === selectedNotificationId) ?? null;

  const handleSelectNotification = (id: number) => {
    setSelectedNotificationId(id);
    void handleRead(id);
  };

  // Esc để đóng danh sách thông báo
  useEffect(() => {
    if (!isOpen) return;
    const onPointerDown = (event: PointerEvent) => {
      if (event.target instanceof Node && !wrapperRef.current?.contains(event.target)) {
        setIsOpen(false);
      }
    };
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setIsOpen(false);
    };
    document.addEventListener('pointerdown', onPointerDown);
    window.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('pointerdown', onPointerDown);
      window.removeEventListener('keydown', onKey);
    };
  }, [isOpen]);

  return (
    <div ref={wrapperRef} className="notification-wrapper">
      <button
        type="button"
        className="notification-bell"
        onClick={handleToggle}
        aria-label="Thông báo"
        aria-expanded={isOpen}
      >
        <span className="notification-bell-icon">
          <Bell size={19} aria-hidden="true" />
        </span>

        {unreadCount > 0 && (
          <span className="notification-badge">{unreadCount > 99 ? '99+' : unreadCount}</span>
        )}
      </button>

      {isOpen && (
        <>
          <div className="notification-dropdown" role="dialog" aria-label="Thông báo">
            <div className="notification-header">
              <div>
                <h3>Thông báo</h3>
                <span>{unreadCount} thông báo chưa đọc</span>
              </div>

              {unreadCount > 0 && (
                <button
                  type="button"
                  onClick={() => void markAllAsRead()}
                  title="Đánh dấu tất cả đã đọc"
                  className="notification-read-all"
                >
                  Đọc tất cả
                </button>
              )}
              <button
                type="button"
                onClick={() => void fetchNotifications()}
                title="Làm mới"
                aria-label="Làm mới thông báo"
              >
                <RefreshCw size={18} aria-hidden="true" />
              </button>
            </div>

            <div className="notification-list">
              {isLoading && notifications.length === 0 ? (
                <p className="notification-empty">Đang tải thông báo...</p>
              ) : error && notifications.length === 0 ? (
                <p className="notification-empty">{error}</p>
              ) : notifications.length === 0 ? (
                <p className="notification-empty">Bạn chưa có thông báo nào.</p>
              ) : (
                notifications.map((item) => (
                  <div
                    key={item.id}
                    role="button"
                    tabIndex={0}
                    aria-label={`${item.isRead ? '' : 'Chưa đọc: '}${item.title}`}
                    className={`notification-item ${item.isRead ? 'is-read' : 'is-unread'}`}
                    onClick={() => handleSelectNotification(item.id)}
                    onKeyDown={(event) => {
                      if (event.key === 'Enter' || event.key === ' ') {
                        event.preventDefault();
                        handleSelectNotification(item.id);
                      }
                    }}
                  >
                    <div className="notification-item-icon">
                      <Bell size={18} aria-hidden="true" />
                    </div>

                    <div className="notification-item-content">
                      <strong>{item.title}</strong>

                      <p>{item.content}</p>

                      <small>{new Date(item.createdAt).toLocaleString('vi-VN')}</small>
                    </div>

                    {!item.isRead && <span className="notification-unread-dot" />}
                  </div>
                ))
              )}
            </div>
          </div>
        </>
      )}
      <Dialog
        open={selectedNotification !== null}
        title={selectedNotification?.title ?? 'Thông báo'}
        description={selectedNotification ? new Date(selectedNotification.createdAt).toLocaleString('vi-VN') : undefined}
        onOpenChange={(open) => { if (!open) setSelectedNotificationId(null); }}
      >
        <p className="whitespace-pre-wrap break-words text-sm leading-6 text-gray-700">
          {selectedNotification?.content}
        </p>
      </Dialog>
    </div>
  );
}
