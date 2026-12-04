namespace SportHub.Application.DTOs.Staff;

// Thông tin quyền của nhân viên
public record StaffPermissionResponse(
    int PermissionId,
    string Resource,
    string Action,
    string Description,
    bool IsDefaultGranted,
    bool? OverrideIsGranted,
    bool EffectiveIsGranted
);

// Admin cấp hoặc từ chối quyền riêng
public record UpdateStaffPermissionRequest(
    int PermissionId,
    bool IsGranted
);
