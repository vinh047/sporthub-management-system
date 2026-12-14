import { useRef, useState } from 'react';
import toast from 'react-hot-toast';
import { seedingModeLabels, tournamentBracketApi } from '../../api/tournamentBracketApi';
import type { BracketMatch, SeedingMode } from '../../api/tournamentBracketApi';
import { playerRatingApi } from '../../api/playerRatingApi';
import { getErrorMessage } from '../../api/errors';
import { useTournamentBracket } from '../../hooks/useTournamentBracket';
import { Badge, Button, Dialog, Input } from '../ui';
import { EmptyState, LoadingState } from '../shared';
import BracketView from './BracketView';

export default function TournamentBracketPanel({ tournamentId, canManage = false, canRate = false }: {
  tournamentId: number;
  canManage?: boolean;
  /** ADMIN: hiện nút chấp nhận trận bị gắn cờ để tính điểm trình độ. */
  canRate?: boolean;
}) {
  const { bracket, error, connected, accept, refresh } = useTournamentBracket(tournamentId);
  const isRoundRobin = bracket?.tournamentType === 'RoundRobin';
  const [selected, setSelected] = useState<{ match: BracketMatch; version: number } | null>(null);
  const [first, setFirst] = useState('');
  const [second, setSecond] = useState('');
  const [saving, setSaving] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const [confirmGenerate, setConfirmGenerate] = useState(false);
  const [seedingMode, setSeedingMode] = useState<SeedingMode>('Registration');
  const [rateTarget, setRateTarget] = useState<BracketMatch | null>(null);
  const [ratingMatchId, setRatingMatchId] = useState<number | null>(null);
  const [rateError, setRateError] = useState<string | null>(null);
  const selectedMatchCompleted = selected?.match.status === 'Completed' || selected?.match.status === 'Forfeit';
  const completedWinnerName = selected?.match.winnerTeamId === selected?.match.team1Id
    ? selected?.match.team1Name
    : selected?.match.team2Name;
  const [forfeitSaving, setForfeitSaving] = useState<number | null>(null);
  const forfeitMatch = async (forfeitingTeamId: number) => {
    if (!selected || forfeitSaving !== null) return;
    setForfeitSaving(forfeitingTeamId); setActionError(null);
    try {
      const result = await tournamentBracketApi.forfeitMatch(tournamentId, selected.match.id, forfeitingTeamId, selected.version);
      accept(result);
      const updatedMatch = result.matches.find((match) => match.id === selected.match.id);
      if (updatedMatch) setSelected({ match: updatedMatch, version: result.version });
      toast.success('Đã xử thua đội bỏ thi; đối thủ đi tiếp.');
    } catch (err) { setActionError(getErrorMessage(err)); refresh(); }
    finally { setForfeitSaving(null); }
  };
  const acceptFlagged = async () => {
    if (!rateTarget || ratingMatchId !== null) return;
    setRatingMatchId(rateTarget.id); setRateError(null);
    try {
      const result = await playerRatingApi.calculateTournamentMatch(rateTarget.id, true);
      toast.success(`Đã tính điểm trình độ cho ${result.changes.length} vận động viên.`);
      setRateTarget(null);
    } catch (err) { setRateError(getErrorMessage(err)); }
    finally { setRatingMatchId(null); }
  };
  const busy = useRef(false);
  const run = async (generate: boolean) => {
    if (busy.current || !bracket) return;
    if (!generate && (!selected || first === '' || second === '' || !Number.isInteger(Number(first)) || !Number.isInteger(Number(second)) || Number(first) < 0 || Number(second) < 0 || Number(first) > 999 || Number(second) > 999 || Number(first) === Number(second))) {
      setActionError('Nhập điểm là số nguyên từ 0 đến 999 cho cả hai đội; set kết thúc không được hòa.'); return;
    }
    busy.current = true; setSaving(true); setActionError(null);
    try {
      const result = generate ? await tournamentBracketApi.generate(tournamentId, seedingMode)
        : await tournamentBracketApi.recordSet(tournamentId, selected!.match.id, selected!.match.sets.length + 1, Number(first), Number(second), selected!.version);
      accept(result);
      if (generate) {
        setConfirmGenerate(false);
      } else {
        const selectedMatch = selected!;
        const updatedMatch = result.matches.find((match) => match.id === selectedMatch.match.id);
        if (!updatedMatch) throw new Error('Không tìm thấy trận đấu vừa cập nhật trong nhánh mới.');
        setSelected({ match: updatedMatch, version: result.version });
        setFirst(''); setSecond('');
        toast.success(updatedMatch.status === 'Completed'
          ? 'Đã chốt trận đấu; kết quả đã cập nhật vào nhánh.'
          : `Đã lưu set ${updatedMatch.sets.length}; nhập set tiếp theo khi trận đấu kết thúc.`);
      }
    } catch (err) { setActionError(getErrorMessage(err)); refresh(); }
    finally { busy.current = false; setSaving(false); }
  };
  return <section className="space-y-4" aria-label="Nhánh đấu trực tiếp">
    <div className="flex flex-wrap items-center justify-between gap-3">
      <div><h2 className="text-xl font-bold text-foreground">Nhánh đấu trực tiếp</h2><p className="mt-1 text-sm text-muted">Điểm từng set và đội đi tiếp được cập nhật tự động.</p></div>
      <div className="flex flex-wrap items-center gap-2"><Badge variant={connected ? 'success' : 'warning'}>{connected ? 'Trực tiếp' : 'Đang kết nối · tự tải lại'}</Badge><Button size="sm" variant="outline" className="min-h-10" onClick={refresh}>Tải lại</Button></div>
    </div>
    {error && <p role="alert" className="text-sm text-error">{error}</p>}
    {!bracket ? <LoadingState label="Đang tải nhánh đấu…" /> : !['SingleElimination', 'RoundRobin'].includes(bracket.tournamentType)
      ? <EmptyState title="Thể thức chưa hỗ trợ" description="Hệ thống hỗ trợ giải loại trực tiếp và đấu vòng tròn." />
      : bracket.matches.length === 0 ? <EmptyState title={isRoundRobin ? 'Chưa có lịch thi đấu' : 'Chưa có nhánh đấu'} description={isRoundRobin ? 'Ban tổ chức sẽ chốt các đội đủ điều kiện và sinh lịch vòng tròn.' : 'Ban tổ chức sẽ chốt các đội đủ điều kiện và sinh nhánh.'}
        action={canManage && bracket.status === 'OpenReg' ? <Button onClick={() => { setActionError(null); setConfirmGenerate(true); }}>{isRoundRobin ? 'Sinh lịch thi đấu' : 'Sinh nhánh đấu'}</Button> : undefined} />
      : <BracketView bracket={bracket} ratingMatchId={ratingMatchId}
        onScore={canManage && bracket.status !== 'Finished' ? (match) => { setSelected({ match, version: bracket.version }); setFirst(''); setSecond(''); setActionError(null); } : undefined}
        onAcceptFlagged={canRate ? (match) => { setRateError(null); setRateTarget(match); } : undefined} />}
    <Dialog open={confirmGenerate} onOpenChange={(open) => { if (!saving) setConfirmGenerate(open); }} title={isRoundRobin ? 'Chốt đội và sinh lịch vòng tròn' : 'Chốt đội và sinh nhánh đấu'}>
      <div className="space-y-4"><p className="text-sm text-muted">{isRoundRobin
        ? 'Chỉ đội đã duyệt và hoàn tất lệ phí được tham gia. Mỗi cặp đội gặp nhau một lần; thao tác này đóng đăng ký và tự xếp sân, giờ thi đấu theo từng lượt; không sinh lại sau khi chốt.'
        : 'Chỉ đội đã duyệt và hoàn tất lệ phí được vào nhánh. Đội chưa đủ điều kiện bị bỏ qua. Thao tác này đóng đăng ký, xếp hạt giống, tự cấp BYE và tự xếp sân, giờ thi đấu; không sinh lại sau khi chốt.'}</p>
        <fieldset className="space-y-2" disabled={saving}>
          <legend className="mb-1 text-sm font-semibold text-foreground">Cách xếp hạt giống</legend>
          {(Object.keys(seedingModeLabels) as SeedingMode[]).map((mode) => (
            <label key={mode} className={`flex min-h-10 cursor-pointer items-start gap-3 rounded-control border p-3 ${seedingMode === mode ? 'border-primary bg-primary/5' : 'border-border'}`}>
              <input type="radio" name={`seeding-${tournamentId}`} value={mode} checked={seedingMode === mode} onChange={() => setSeedingMode(mode)} className="mt-1 accent-red-700" />
              <span className="min-w-0"><span className="block text-sm font-medium text-foreground">{seedingModeLabels[mode].label}</span><span className="block text-xs text-muted">{seedingModeLabels[mode].description}</span></span>
            </label>
          ))}
        </fieldset>
        {actionError && <p role="alert" className="text-error">{actionError}</p>}<Button loading={saving} onClick={() => void run(true)}>Xác nhận sinh nhánh</Button></div>
    </Dialog>
    <Dialog open={rateTarget !== null} onOpenChange={(open) => { if (!open && ratingMatchId === null) setRateTarget(null); }} title="Chấp nhận trận gắn cờ"
      description={rateTarget ? `${rateTarget.team1Name ?? 'Đội 1'} – ${rateTarget.team2Name ?? 'Đội 2'}${rateTarget.scoreSummary ? ` (${rateTarget.scoreSummary})` : ''}` : undefined}>
      <div className="space-y-4">
        <p className="text-sm text-muted">Dùng khi hệ thống gắn cờ tỉ số bất thường và bạn đã kiểm tra lại với trọng tài. Điểm trình độ của các vận động viên sẽ được tính theo tỉ số hiện tại; trận đã tính điểm sẽ bị máy chủ từ chối.</p>
        {rateError && <p role="alert" className="text-sm text-error">{rateError}</p>}
        <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
          <Button type="button" variant="outline" disabled={ratingMatchId !== null} onClick={() => setRateTarget(null)}>Quay lại</Button>
          <Button type="button" loading={ratingMatchId !== null} onClick={() => void acceptFlagged()}>Chấp nhận và tính điểm</Button>
        </div>
      </div>
    </Dialog>
    <Dialog open={selected !== null} onOpenChange={(open) => { if (!open && !saving) setSelected(null); }} title={selectedMatchCompleted ? 'Trận đấu đã hoàn thành' : `Nhập điểm set ${(selected?.match.sets.length ?? 0) + 1}`}>
      <form noValidate className="space-y-4" onSubmit={(event) => { event.preventDefault(); if (!selectedMatchCompleted) void run(false); }}>
        <p className="text-sm text-muted">
          {selectedMatchCompleted
            ? 'Tỉ số trận đấu đã được lưu. Bạn có thể đóng hộp thoại để tiếp tục quản lý các trận khác.'
            : 'Nhập điểm của set vừa kết thúc. Mỗi set không được hòa; điểm đã lưu sẽ khóa. Trận chỉ chốt khi một đội thắng đủ 2 set.'}
        </p>
        {selected && selected.match.sets.length > 0 && (
          <div className="rounded-control border border-border bg-surface p-3 text-sm">
            <p className="mb-2 font-semibold text-foreground">Tỉ số các set đã xác nhận</p>
            <ol className="space-y-1 text-muted">
              {selected.match.sets.map((set) => (
                <li key={set.setNumber} className="flex justify-between gap-3">
                  <span>Set {set.setNumber}</span>
                  <span className="font-mono font-semibold text-foreground">{set.team1Points} – {set.team2Points}</span>
                </li>
              ))}
            </ol>
          </div>
        )}
        {selected && <p className="text-xs text-muted">Trận {selected.match.matchOrder}: {selected.match.team1Name ?? 'Đội 1'} gặp {selected.match.team2Name ?? 'Đội 2'}.</p>}
        {selectedMatchCompleted ? (
          <div className="space-y-3">
            <p role="status" className="rounded-control bg-success/10 p-3 text-sm text-success">
              {selected?.match.status === 'Forfeit'
                ? `${selected.match.scoreSummary ?? 'Trận đấu đã xử thắng do đối thủ bỏ thi.'} – ${completedWinnerName ?? 'Đội thắng'} đi tiếp.`
                : isRoundRobin
                  ? 'Bảng xếp hạng đã được cập nhật.'
                  : `${completedWinnerName ?? 'Đội thắng'} đã được cập nhật vào vị trí tương ứng ở vòng tiếp theo. Trận tiếp theo sẵn sàng khi đã đủ cả hai đội.`}
            </p>
            <Button type="button" variant="outline" onClick={() => setSelected(null)}>Đóng</Button>
          </div>
        ) : (
          <>
            <Input label={`${selected?.match.team1Name ?? 'Đội 1'} · điểm set ${(selected?.match.sets.length ?? 0) + 1}`} inputMode="numeric" type="number" min={0} max={999} step={1} required value={first} onChange={(e) => setFirst(e.target.value)} disabled={saving} placeholder="Ví dụ: 11" />
            <Input label={`${selected?.match.team2Name ?? 'Đội 2'} · điểm set ${(selected?.match.sets.length ?? 0) + 1}`} inputMode="numeric" type="number" min={0} max={999} step={1} required value={second} onChange={(e) => setSecond(e.target.value)} disabled={saving} placeholder="Ví dụ: 8" />
            {selected && bracket && selected.version !== bracket.version && <p role="alert" className="text-warning">Nhánh vừa được cập nhật. Đóng hộp nhập và mở lại trận để lấy dữ liệu mới nhất.</p>}
            {actionError && <p role="alert" className="text-error">{actionError}</p>}
            <Button type="submit" loading={saving} disabled={selected?.version !== bracket?.version}>Xác nhận điểm set</Button>
            {selected && bracket && selected.version === bracket.version && selected.match.team1Id != null && selected.match.team2Id != null && (
              <div className="space-y-2 rounded-control border border-border bg-surface p-3">
                <p className="text-sm font-semibold text-foreground">Đội bỏ thi trận này</p>
                <p className="text-xs text-muted">Đội bỏ thi bị xử thua ({isRoundRobin ? 'cộng 1 trận thua' : 'đối thủ đi tiếp'}), trừ 10 điểm uy tín mỗi vận động viên và nhận thông báo. Không cần nhập tỉ số set.</p>
                <div className="flex flex-wrap gap-2">
                  <Button type="button" variant="outline" size="sm" loading={forfeitSaving === selected.match.team1Id} disabled={forfeitSaving !== null} onClick={() => void forfeitMatch(selected.match.team1Id!)}>
                    {selected.match.team1Name ?? 'Đội 1'} bỏ thi
                  </Button>
                  <Button type="button" variant="outline" size="sm" loading={forfeitSaving === selected.match.team2Id} disabled={forfeitSaving !== null} onClick={() => void forfeitMatch(selected.match.team2Id!)}>
                    {selected.match.team2Name ?? 'Đội 2'} bỏ thi
                  </Button>
                </div>
              </div>
            )}
          </>
        )}
      </form>
    </Dialog>
  </section>;
}
