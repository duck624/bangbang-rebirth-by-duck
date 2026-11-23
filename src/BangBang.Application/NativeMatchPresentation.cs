using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

/// <summary>ABI gốc pk_rules/occupy_rules/map_portals; chỉ tuần tự hóa kết quả đã được domain chốt.</summary>
public static class NativeMatchPresentation
{
    public static SixcubeFrame? Serialize(SourceBattleFact fact, int scene)
    {
        using var w = new NativeWriter();
        switch (fact)
        {
            case BattleLevelFact l: return new(1595, w.U32(l.Owner).U8(l.Level).Bytes());
            case BattleExperienceFact e: return new(1585, w.U16(e.Experience).I16((int)Math.Round(e.Position.X, MidpointRounding.ToEven)).I16((int)Math.Round(e.Position.Y, MidpointRounding.ToEven)).U8(e.Kill ? 1 : 0).Bytes());
            case BattleNoticeFact n: return new(1501, w.U32(0).I32(3996).U16(1).String(n.Text).Bytes());
            case MatchRoundFact r: return new(1734, w.U32(r.Begin / 1000).U32(r.Number).U32(scene).Bytes());
            case MatchRoundWinnerFact r: return new(1735, w.I32(r.Camp).Bytes());
            case MatchAliveFact a: return new(1736, w.U32(a.Camp1).U32(a.Camp2).Bytes());
            case MatchScoreFact s:
                return new(s.Kind == SourcePkKind.Capture ? (ushort)1731 : s.Kind == SourcePkKind.Survival ? (ushort)1733 : (ushort)1710, w.U32(s.Camp1).U32(s.Camp2).Bytes());
            case MatchStatsFact s:
                w.U16(s.Rows.Count);
                foreach (var row in s.Rows) { w.U32(row.Account).U16(21); foreach (int value in row.Stats) w.I32(value); w.U8(row.Level); }
                return new(1561, w.Bytes());
            case MatchKillFact k:
                w.U32(k.Killer).U32(k.Victim).U32(k.Skill).I16((int)Math.Round(k.Position.X, MidpointRounding.ToEven)).I16((int)Math.Round(k.Position.Y, MidpointRounding.ToEven))
                    .U8(k.Multi).U8(k.Streak).U8(k.DeadStreak).U8(k.First ? 1 : 0).U16(k.Assistants.Count);
                foreach (int id in k.Assistants) w.U32(id); return new(1566, w.Bytes());
            case MatchFlagsFact f:
                w.U16(f.Flags.Count); foreach (var flag in f.Flags) w.I32(flag.Index).I32(flag.Camp).I32(flag.Locked).I32(flag.Progress).U32(0); return new(1565, w.Bytes());
            case MatchFlagScoreFact f: return new(1732, w.I32(f.Index).I32(f.Camp).I32(f.Gain).Bytes());
            case MatchPortalsFact p:
                w.U16(p.Portals.Count); foreach (var portal in p.Portals) w.I32(portal.Index).I32(portal.State); return new(1589, w.Bytes());
            case MatchResultFact r:
                w.U32(scene).U32(r.MapId).U32(r.Seconds).U8(2).U8(r.Winner).U8(r.Winner == 0 ? 4 : 1).I16(r.Camp1).I16(r.Camp2).U16(r.Rows.Count);
                foreach (var row in r.Rows)
                {
                    w.U32(row.Account).U32(row.Tank).U16(21); foreach (int value in row.Stats) w.I32(value);
                    for (int i = 0; i < 4; i++) w.I16(0); w.I32(0);
                    w.U8(0).U8(r.Winner == row.Camp ? 1 : 0).U8(row.Human ? 0 : 1).U8(0).U8(row.Level).U8(r.Rows.Count(a => a.Camp == row.Camp)).U8(row.Camp);
                    for (int i = 0; i < 4; i++) w.U16(0); for (int i = 0; i < 5; i++) w.U8(0);
                }
                w.U16(0).F32(1).F32(1).U8(0).U32(0).U32(r.BestKiller).U32(r.BestAssistant).U32(r.Mvp).U32(r.Destroyer).U32(r.Mvp).U32(0).String($"csharp-pk-{scene}");
                return new(1708, w.Bytes());
            default: return null;
        }
    }
}
