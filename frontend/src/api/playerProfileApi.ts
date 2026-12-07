
import { axiosInstance } from './axiosInstance';
import { requestData } from './apiResponse';

// Dữ liệu hồ sơ người chơi từ Backend
export interface PlayerProfile {
    userId: number;
    fullName: string;
    phoneNumber: string;
    dateOfBirth: string | null;
    reputationScore: number;
    numericSkillRating: number;
    skillLevel: string;
    totalMatchesPlayed: number;
    totalNoShows: number;
    loyaltyPoints: number;
    currentTier: string;
    avatarUrl: string | null;
}

// Dữ liệu gửi lên khi cập nhật hồ sơ
export interface UpdatePlayerProfileRequest {
    skillLevel: string;
    dateOfBirth: string | null;
}

export const playerProfileApi = {
    // Lấy hồ sơ của người đang đăng nhập
    getMyProfile: () =>
        requestData<PlayerProfile>(
            axiosInstance.get('/PlayerProfiles/me')
        ),

    // Cập nhật trình độ và ngày sinh
    updateMyProfile: (data: UpdatePlayerProfileRequest) =>
        requestData<PlayerProfile>(
            axiosInstance.put('/PlayerProfiles/me', data)
        ),

    // Admin xem hồ sơ người chơi theo UserId
    getByUserId: (userId: number) =>
        requestData<PlayerProfile>(
            axiosInstance.get(`/PlayerProfiles/${userId}`)
        ),
};
