import { axiosInstance } from './axiosInstance';
import type { ApiResponse } from './checkHealth';
import { requestData } from './apiResponse';

export interface TournamentSet { setNumber: number; team1Points: number; team2Points: number }
export interface BracketMatch {
  id: number; roundNumber: number; matchOrder: number;
  team1Id: number | null; team1Name: string | null; team2Id: number | null; team2Name: string | null;
  winnerTeamId: number | null; status: string; scoreSummary: string | null;
  nextMatchId: number | null; nextSlot: number | null; sets: TournamentSet[];
  /** Sân và giờ thi đấu do máy chủ tự xếp (giờ Việt Nam). `courtName` có thể null ngay sau khi sinh nhánh. */
  courtId?: number | null; courtName?: string | null; scheduledStartTime?: string | null;
  /** AI Rating đã gắn cờ trận bất thường, chờ Admin chấp nhận. */
  ratingFlagged?: boolean;
}
/** Một dòng bảng xếp hạng thể thức vòng tròn. */
export interface RoundRobinStanding {
  rank: number; teamId: number; teamName: string; played: number; wins: number; losses: number;
  setsWon: number; setsLost: number; pointsFor: number; pointsAgainst: number;
}
/** Cách xếp hạt giống khi sinh nhánh. */
export type SeedingMode = 'Registration' | 'Random' | 'SkillRating';
export const seedingModeLabels: Record<SeedingMode, { label: string; description: string }> = {
  Registration: { label: 'Theo thứ tự đăng ký', description: 'Giữ hạt giống có sẵn, còn lại theo thứ tự đội đăng ký.' },
  Random: { label: 'Bốc thăm ngẫu nhiên', description: 'Máy chủ xáo trộn ngẫu nhiên các đội đủ điều kiện.' },
  SkillRating: { label: 'Theo trình độ AI', description: 'Xếp hạt giống theo điểm trình độ trung bình của đội, đội mạnh tách nhánh.' },
};
export interface TournamentBracket {
  tournamentId: number; name: string; tournamentType: string; status: string; version: number;
  bestOf: number; championTeamId: number | null; championTeamName: string | null; matches: BracketMatch[];
  /** Chỉ có với thể thức vòng tròn. */
  standings?: RoundRobinStanding[] | null;
}
export const tournamentBracketApi = {
  get: (id: number, signal?: AbortSignal) => requestData(axiosInstance.get<ApiResponse<TournamentBracket>>(`/tournaments/${id}/bracket`, { signal })),
  generate: (id: number, seedingMode: SeedingMode = 'Registration') =>
    requestData(axiosInstance.post<ApiResponse<TournamentBracket>>(`/tournaments/${id}/bracket`, { seedingMode })),
  recordSet: (id: number, matchId: number, setNumber: number, team1Points: number, team2Points: number, expectedVersion: number) =>
    requestData(axiosInstance.put<ApiResponse<TournamentBracket>>(`/tournaments/${id}/bracket/matches/${matchId}/sets/${setNumber}`, { team1Points, team2Points, expectedVersion })),
  forfeitMatch: (id: number, matchId: number, forfeitingTeamId: number, expectedVersion: number, reason?: string) =>
    requestData(axiosInstance.put<ApiResponse<TournamentBracket>>(`/tournaments/${id}/bracket/matches/${matchId}/forfeit`, { forfeitingTeamId, expectedVersion, reason })),
  disqualifyTeam: (id: number, teamId: number, reason?: string) =>
    requestData(axiosInstance.post<ApiResponse<TournamentBracket>>(`/tournaments/${id}/bracket/teams/${teamId}/disqualify`, { reason })),
};
