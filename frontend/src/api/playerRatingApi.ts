import { axiosInstance } from './axiosInstance';

export interface SkillHistory { id: number; oldRating: number; newRating: number; delta: number; changeReason: string; tournamentMatchId: number | null; createdAt: string }
export interface ReputationHistory { id: number; scoreDelta: number; reason: string; relatedBookingId: number | null; createdAt: string }
export interface PlayerRatingDashboard {
  userId: number; numericSkillRating: number; skillLevel: string;
  totalMatchesPlayed: number; reputationScore: number; totalNoShows: number;
  skillHistory: SkillHistory[]; reputationHistory: ReputationHistory[];
}
export interface MatchRatingChange { userId: number; oldRating: number; newRating: number; delta: number; skillLevel: string }
export interface MatchRatingResult { matchId: number; changes: MatchRatingChange[] }
export const playerRatingApi = {
  mine: async (signal?: AbortSignal) => (await axiosInstance.get<PlayerRatingDashboard>('/player-ratings/mine', { signal })).data,
  /** ADMIN: tính điểm trình độ cho trận giải; `acceptFlagged` để chấp nhận trận đang bị gắn cờ bất thường. */
  calculateTournamentMatch: async (matchId: number, acceptFlagged = false) =>
    (await axiosInstance.post<MatchRatingResult>(`/player-ratings/tournament-matches/${matchId}/calculate`, null, {
      params: acceptFlagged ? { acceptFlagged: true } : undefined,
    })).data,
};
