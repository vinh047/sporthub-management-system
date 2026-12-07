import { useEffect, useState } from 'react';
import { Bell, RefreshCw } from 'lucide-react';
import { useNotificationStore } from '../store/notificationStore';

export default function NotificationBell() {
  const [isOpen, setIsOpen] = useState(false);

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

  // Esc để đóng danh sách thông báo
  useEffect(() => {
    if (!isOpen) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setIsOpen(false);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [isOpen]);

  return (
    <div className="notification-wrapper">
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
          <div className="notification-backdrop" aria-hidden="true" onClick={() => setIsOpen(false)} />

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
                    onClick={() => {
                      if (!item.isRead) {
                        void handleRead(item.id);
                      }
                    }}
                    onKeyDown={(event) => {
                      if ((event.key === 'Enter' || event.key === ' ') && !item.isRead) {
                        event.preventDefault();
                        void handleRead(item.id);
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
    </div>
  );
}
