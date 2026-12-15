import type { CSSProperties } from 'react';
import { MapPin, Trophy } from 'lucide-react';
import type { BracketMatch, TournamentBracket } from '../../api/tournamentBracketApi';
import { Button } from '../ui';

const CARD_H = 184;
const UNIT = CARD_H + 32;

/** "2026-12-12T18:30:00" (giờ Việt Nam, máy chủ gửi) → "18:30 · 12/12"; đọc chuỗi trực tiếp để không lệch múi giờ. */
function scheduleLabel(value?: string | null): string | null {
  const m = value?.match(/^(\d{4})-(\d{2})-(\d{2})[T ](\d{2}):(\d{2})/);
  return m ? `${m[4]}:${m[5]} · ${m[3]}/${m[2]}` : null;
}

export default function BracketView({ bracket, onScore, onAcceptFlagged, ratingMatchId }: {
  bracket: TournamentBracket;
  onScore?: (match: BracketMatch) => void;
  /** Chỉ ADMIN: chấp nhận trận bị gắn cờ bất thường để tính điểm trình độ. */
  onAcceptFlagged?: (match: BracketMatch) => void;
  ratingMatchId?: number | null;
}) {
  const rounds = Math.max(0, ...bracket.matches.map((match) => match.roundNumber));
  const firstRoundCount = bracket.matches.filter((match) => match.roundNumber === 1).length;
  const top = (match: BracketMatch) => (2 ** (match.roundNumber - 1) - 1) * (UNIT / 2) + (match.matchOrder - 1) * UNIT * 2 ** (match.roundNumber - 1);
  const left = (match: BracketMatch) => (match.roundNumber - 1) * 280;
  const isRoundRobin = bracket.tournamentType === 'RoundRobin';
  const roundLabel = (round: number) => isRoundRobin ? `Lượt ${round}` : round === rounds ? 'Chung kết' : round === rounds - 1 ? 'Bán kết' : round === rounds - 2 ? 'Tứ kết' : `Vòng ${round}`;
  const renderCard = (match: BracketMatch, style: CSSProperties) => {
    const ready = match.team1Id != null && match.team2Id != null && !['Completed', 'Walkover', 'Forfeit'].includes(match.status);
    const rated = match.status === 'Completed' && match.ratingFlagged === true;
    const when = scheduleLabel(match.scheduledStartTime);
    const waitingFor = [1, 2]
      .filter((slot) => (slot === 1 ? match.team1Id : match.team2Id) == null)
      .map((slot) => bracket.matches.find(
        (candidate) => candidate.nextMatchId === match.id && candidate.nextSlot === slot,
      ))
      .filter((source): source is BracketMatch => source !== undefined);
    const waitingSummary = (source: BracketMatch) => {
      const sourceName = `Trận ${source.matchOrder}, vòng ${source.roundNumber}`;
      if (source.status === 'InProgress') {
        return `${sourceName} đang đấu (${source.sets.length} set; cần thắng 2 set)`;
      }
      if (source.status === 'Completed' || source.status === 'Walkover' || source.status === 'Forfeit') {
        return `${sourceName} đã xong; cần tải lại nhánh`;
      }
      return `Chờ ${sourceName} hoàn tất`;
    };
    return <article key={match.id} aria-label={`${roundLabel(match.roundNumber)}, trận ${match.matchOrder}`}
      className="flex flex-col justify-between gap-2 rounded-control border border-border bg-surface-raised p-3 text-sm shadow-design-sm"
      style={style}>
      <div className="flex justify-between gap-2 text-xs text-muted"><span>Trận {match.matchOrder}</span><span>{match.status === 'Walkover' ? 'BYE' : match.status === 'Forfeit' ? 'Bỏ thi / xử thua' : match.status === 'Completed' ? 'Kết thúc' : match.status === 'InProgress' ? 'Đang đấu' : 'Chờ thi đấu'}</span></div>
      {[1, 2].map((slot) => {
        const id = slot === 1 ? match.team1Id : match.team2Id;
        const name = slot === 1 ? match.team1Name : match.team2Name;
        const source = bracket.matches.find((candidate) => candidate.nextMatchId === match.id && candidate.nextSlot === slot);
        return <div key={slot} className={`flex items-center justify-between gap-2 ${id != null && id === match.winnerTeamId ? 'font-semibold text-success' : 'text-foreground'}`}>
          <span className="min-w-0 truncate" title={name ?? undefined}>{name ?? (isRoundRobin ? 'Chưa xác định' : match.roundNumber === 1 ? 'BYE' : `Thắng trận ${source?.matchOrder ?? '?'}, vòng ${match.roundNumber - 1}`)}</span>
          <span className="flex shrink-0 gap-2 font-mono" aria-label={`Điểm các set của ${name ?? 'đội chưa xác định'}`}>{match.sets.map((set) => <span key={set.setNumber}>{slot === 1 ? set.team1Points : set.team2Points}</span>)}</span>
        </div>;
      })}
      {match.status === 'Forfeit' && match.scoreSummary && (
        <p className="text-xs font-medium text-warning">{match.scoreSummary}</p>
      )}
      {match.status !== 'Walkover' && (match.courtName || when) ? (
        <p className="flex min-w-0 items-center gap-1 text-xs text-muted">
          <MapPin size={12} aria-hidden="true" className="shrink-0" />
          <span className="truncate" title={[match.courtName, when].filter(Boolean).join(' · ')}>
            {match.courtName ?? 'Chưa xếp sân'}{when ? ` · ${when}` : ''}
          </span>
        </p>
      ) : <p className="text-xs text-muted">{match.status === 'Walkover' ? 'Miễn đấu' : 'Chưa xếp sân, giờ'}</p>}
      {onScore && ready ? <Button size="sm" variant="outline" onClick={() => onScore(match)}>Nhập set {match.sets.length + 1}</Button>
        : onAcceptFlagged && rated ? <Button size="sm" variant="ghost" loading={ratingMatchId === match.id} disabled={ratingMatchId != null && ratingMatchId !== match.id} onClick={() => onAcceptFlagged(match)}>Chấp nhận trận gắn cờ</Button>
        : <div className="text-xs text-muted">
          {match.winnerTeamId
            ? 'Đã xác định đội thắng'
            : ready
              ? 'Chờ cập nhật điểm'
              : waitingFor.length > 0
                ? <><span className="font-semibold">Chưa thể nhập tỉ số:</span> {waitingFor.map(waitingSummary).join('; ')}.</>
                : 'Chờ đội từ vòng trước'}
        </div>}
    </article>;
  };
  if (isRoundRobin) {
    const standings = bracket.standings ?? [];
    return (
      <div className="space-y-4">
        {bracket.championTeamName && <p role="status" className="flex items-center gap-2 break-words rounded-control bg-success/10 p-3 font-semibold text-success"><Trophy size={20} aria-hidden="true" className="shrink-0" /> <span className="min-w-0">Vô địch: {bracket.championTeamName}</span></p>}
        <p className="text-xs text-muted">Thể thức vòng tròn: mỗi cặp đội gặp nhau một lần, thắng 2 trong 3 set. Xếp hạng theo số trận thắng, hiệu số set, hiệu số điểm.</p>
        {standings.length > 0 && (
          <div className="overflow-x-auto rounded-card border border-border">
            <table className="w-full min-w-[520px] text-sm">
              <caption className="sr-only">Bảng xếp hạng {bracket.name}</caption>
              <thead className="bg-surface text-left text-xs text-muted">
                <tr>
                  <th scope="col" className="px-3 py-2">Hạng</th>
                  <th scope="col" className="px-3 py-2">Đội</th>
                  <th scope="col" className="px-3 py-2 text-center">Trận</th>
                  <th scope="col" className="px-3 py-2 text-center">Thắng</th>
                  <th scope="col" className="px-3 py-2 text-center">Thua</th>
                  <th scope="col" className="px-3 py-2 text-center">Hiệu số set</th>
                  <th scope="col" className="px-3 py-2 text-center">Hiệu số điểm</th>
                </tr>
              </thead>
              <tbody>
                {standings.map((row) => (
                  <tr key={row.teamId} className="border-t border-border">
                    <td className="px-3 py-2 font-semibold">{row.rank}</td>
                    <td className="max-w-[14rem] truncate px-3 py-2" title={row.teamName}>{row.teamName}</td>
                    <td className="px-3 py-2 text-center">{row.played}</td>
                    <td className="px-3 py-2 text-center font-semibold text-success">{row.wins}</td>
                    <td className="px-3 py-2 text-center">{row.losses}</td>
                    <td className="px-3 py-2 text-center">{row.setsWon - row.setsLost}</td>
                    <td className="px-3 py-2 text-center">{row.pointsFor - row.pointsAgainst}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <div role="region" aria-label={`Lịch thi đấu ${bracket.name}`} tabIndex={0}
          className="overflow-x-auto overscroll-contain rounded-card border border-border bg-surface p-3 [-webkit-overflow-scrolling:touch] sm:p-4 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/25">
          <div className="flex gap-4">
            {Array.from({ length: rounds }, (_, index) => (
              <section key={index} className="w-60 shrink-0 space-y-3">
                <h3 className="text-sm font-semibold text-primary">{roundLabel(index + 1)}</h3>
                {bracket.matches.filter((match) => match.roundNumber === index + 1).map((match) => renderCard(match, { minHeight: CARD_H - 40 }))}
              </section>
            ))}
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-3">
      {bracket.championTeamName && <p role="status" className="flex items-center gap-2 break-words rounded-control bg-success/10 p-3 font-semibold text-success"><Trophy size={20} aria-hidden="true" className="shrink-0" /> <span className="min-w-0">Vô địch: {bracket.championTeamName}</span></p>}
      <p className="text-xs text-muted">Thắng 2 trong 3 set · BYE: miễn đấu · Vuốt / cuộn ngang để xem các vòng tiếp theo.</p>
      <div role="region" aria-label={`Sơ đồ nhánh đấu ${bracket.name}`} tabIndex={0}
        className="overflow-x-auto overflow-y-hidden overscroll-x-contain rounded-card border border-border bg-surface p-3 [-webkit-overflow-scrolling:touch] sm:p-4 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/25">
        <div className="relative" style={{ width: Math.max(240, rounds * 280 - 40), height: Math.max(CARD_H, firstRoundCount * UNIT - 32) + 48 }}>
          {Array.from({ length: rounds }, (_, index) => <h3 key={index} className="absolute text-sm font-semibold text-primary" style={{ left: index * 280, top: 0 }}>{roundLabel(index + 1)}</h3>)}
          <svg aria-hidden="true" className="pointer-events-none absolute left-0 top-12 h-full w-full overflow-visible text-border">
            {bracket.matches.map((match) => {
              const next = bracket.matches.find((candidate) => candidate.id === match.nextMatchId);
              if (!next) return null;
              const x = left(match) + 240, y = top(match) + CARD_H / 2, parentY = top(next) + CARD_H / 2;
              return <path key={match.id} d={`M ${x} ${y} H ${x + 20} V ${parentY} H ${left(next)}`} fill="none" stroke="currentColor" strokeWidth="2" />;
            })}
          </svg>
          {bracket.matches.map((match) => renderCard(match, { position: 'absolute', left: left(match), top: top(match) + 48, width: 240, height: CARD_H }))}
        </div>
      </div>
    </div>
  );
}
