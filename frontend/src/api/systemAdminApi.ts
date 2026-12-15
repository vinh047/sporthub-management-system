import { axiosInstance } from './axiosInstance';
import { requestData } from './apiResponse';
import type { ApiResponse } from './checkHealth';

export interface SystemSetting {
  id: number;
  paramKey: string;
  paramValue: string;
  description: string | null;
  isRuntimeApplied: boolean;
}

export interface SystemAuditLog {
  id: number;
  userId: number;
  userName: string;
  actionCode: string;
  targetTable: string;
  recordId: number;
  ipAddress: string | null;
  timestamp: string;
}

export interface NotificationTemplate {
  id: number;
  templateCode: string;
  titlePattern: string;
  bodyPattern: string;
}

export interface NotificationRecipient {
  id: number;
  fullName: string;
  phoneNumber: string;
  roleCode: string;
}

export interface AnnouncementSentResult {
  recipientCount: number;
  sentAt: string;
}

export const systemAdminApi = {
  getSettings: () =>
    requestData(axiosInstance.get<ApiResponse<SystemSetting[]>>('/system-settings')),
  updateSetting: (key: string, paramValue: string) =>
    requestData(axiosInstance.put<ApiResponse<SystemSetting>>(
      `/system-settings/${encodeURIComponent(key)}`,
      { paramValue },
    )),
  getAuditLogs: (limit = 100) =>
    requestData(axiosInstance.get<ApiResponse<SystemAuditLog[]>>(
      '/system-audit-logs',
      { params: { limit } },
    )),
  getNotificationTemplates: () =>
    requestData(axiosInstance.get<ApiResponse<NotificationTemplate[]>>('/notification-templates')),
  createNotificationTemplate: (body: Pick<NotificationTemplate, 'templateCode' | 'titlePattern' | 'bodyPattern'>) =>
    requestData(axiosInstance.post<ApiResponse<NotificationTemplate>>('/notification-templates', body)),
  updateNotificationTemplate: (
    code: string,
    body: Pick<NotificationTemplate, 'titlePattern' | 'bodyPattern'>,
  ) =>
    requestData(axiosInstance.put<ApiResponse<NotificationTemplate>>(
      `/notification-templates/${encodeURIComponent(code)}`,
      body,
    )),
  searchNotificationRecipients: (keyword: string) =>
    requestData(axiosInstance.get<ApiResponse<NotificationRecipient[]>>(
      '/admin-notifications/recipients',
      { params: { q: keyword } },
    )),
  sendAnnouncement: (body: {
    templateCode: string;
    title: string;
    content: string;
    recipientMode: 'AllActiveUsers' | 'SelectedUsers';
    recipientIds: number[];
  }) =>
    requestData(axiosInstance.post<ApiResponse<AnnouncementSentResult>>(
      '/admin-notifications/announcements',
      body,
    )),
};
