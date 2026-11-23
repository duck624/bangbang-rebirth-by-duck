namespace BangBang.Domain;

/// <summary>Shared mechanics only for explicitly registered source kits; no generic tank fallback.</summary>
public abstract class SourceBatchKit(SourceActorState self) : SourceBattleKit(self)
{
    protected static SourceDecimal D(string s) => SourceDecimal.Parse(s);
    protected static SourceDecimal Pow(SourceDecimal n, int count) { SourceDecimal r = 1; for (int i = 0; i < count; i++) r *= n; return r; }
    protected IEnumerable<SourceActorState> Enemies(bool area = true) => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && (area ? a.Kit.AreaTargetable : !a.Untargetable)).ToArray();
    protected IEnumerable<SourceActorState> AllEnemies() => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp).ToArray();
    protected bool ImmuneCc(SourceActorState a, long now) => a.Kit.CcImmune(false) || Arena.Controls.CcImmune(a.ControlState(), now, false);
    protected void Queue(long due, SourceKitEvent e) => Arena.Schedule(due, new KitTickEvent(Self.Id, e));
    protected void Buffs(long now, params int[] ids) { foreach (int id in ids) Self.Buff(id, now); }
    protected void Remove(long now, params int[] ids) { foreach (int id in ids) Self.RemoveBuff(id, now); }
    protected MapPoint Stop(long now, MapPoint start) { var (pos, changed) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); Self.Position = changed ? pos : start; Self.Motion = null; return Self.Position; }
    protected void Skill(int template, MapPoint start, MapPoint dest, int ready = 0, int target = 0) => Arena.Emit(new SkillFact(Self.Id, template, start, dest, target, ready));
    protected void Move(SourceActorState a, MapPoint start, MapPoint dest, double speed, long now, int kind) { a.SetMotion(start, dest, speed, now, kind); a.ForcedUntil = a.Motion!.Value.End; Arena.Emit(new PositionFact(a.Id, a.Motion.Value.Destination, (int)Math.Round(speed, MidpointRounding.ToEven), kind)); }
    protected bool Blocked(SourceFlight f, SourceActorState target, long now) { if (target.Kit.AvoidProjectile(f, now) || target.Kit.TryReflectProjectile(f, now)) return true; if (target.HasBuff(351401, now)) { target.Kit.Reflect(f, now); return true; } return new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)); }
    protected bool Sweep(SourceFlight f, long now, double radius, Action<SourceActorState> hit, bool walls = false, bool pierce = true)
    {
        var p = f.Path; var start = SourceGeometry.PointAt(p.Start, p.Destination, (double)(p.Previous - p.Begin) / (p.Finish - p.Begin)); var end = SourceGeometry.PointAt(p.Start, p.Destination, Math.Min(1, (double)(now - p.Begin) / (p.Finish - p.Begin)));
        double? wall = walls ? Arena.Map.WallContact(start, end) : null;
        var contacts = Enemies(false).Where(a => !f.Hits.Contains(a.Life)).Select(a => (A: a, H: SourceProjectileRules.ActorContact(start, end, new(a.Life, a.Camp, true, a.PositionAt(p.Previous), a.PositionAt(now),MapRectangle:a.Info.MapNpc?.Rectangle), radius))).Where(x => x.H.HasValue && (!wall.HasValue || x.H < wall)).OrderBy(x => x.H).ThenBy(x => x.A.Id).ToArray();
        foreach (var (a, _) in contacts) { if (Blocked(f, a, now)) { Arena.EndFlight(f.Id, false); return true; } f.Hits.Add(a.Life); hit(a); if(!pierce){Arena.EndFlight(f.Id,true);return true;} }
        if (wall.HasValue || now >= p.Finish) Arena.EndFlight(f.Id, wall.HasValue); else { f.Path = p with { Previous = now }; Arena.Schedule(Math.Min(now + 20, p.Finish), new ProjectileTickEvent(f.Id)); }
        return true;
    }
    protected IReadOnlyDictionary<string, SourceDecimal> CapturedStats(long now)
    { var stats = new[] { "iHp", "iAttack", "iEgAtk", "iArmor", "iEgArmor", "iCentesis", "iEgCtsis", "iSpeed", "iFireInterv", "iMp" }.ToDictionary(k => k, Self.BaseStat); foreach (string k in new[] { "iAttack", "iEgAtk", "iArmor", "iEgArmor", "iCentesis", "iEgCtsis" }) stats[k] = Self.Stat(k, now); return stats; }
    protected void HostileCleanse(long now)
    { Self.Cleanse(now); foreach (var b in Self.Buffs.Active(now).ToArray()) { var owner = Arena.Actor(b.Caster); if (owner is not null && owner.Camp != Self.Camp && Arena.Data.Row("BuffTemplate_table", ("nBuffId", b.Template)).Int("nEffectType") is 30 or 35 or 36 or 39 or 62 or 66) Self.RemoveBuff(b.Template, now); } }
    protected sealed record class WallPush(ActorLife Target, SourceMotion Motion, int Buff, int Generation, SourceDecimal Power, bool Wall) : SourceKitEvent
    { public SourceMotion Current = Motion; public SourceMotion? Origin; public long End = Motion.End; public bool HitWall = Wall; }
    protected WallPush? PushWall(SourceActorState target, MapPoint dest, double speed, int buff, long now, SourceDecimal power = default, bool priorWall = false, bool bindDuration = false, double epsilon = .0001)
    {
        if (!target.Alive || ImmuneCc(target, now)) return null; var current = target.PositionAt(now); var start = target.StopPosition(now); var wall = Arena.Map.WallContact(start, dest, 36); if (wall.HasValue) dest = SourceGeometry.PointAt(start, dest, Math.Max(0, wall.Value - epsilon)); var requested = dest;
        if (current != start) { target.Position = start; target.Motion = null; }
        target.Kit.Interrupt(now); if (current != start) target.StopAt(start, now); Move(target, start, dest, speed, now, 1); Self.Buff(buff, now, target, duration: bindDuration ? (int)(target.Motion!.Value.End - now) : null);
        var c = new WallPush(target.Life, target.Motion ?? SourceMotion.Create(start, start, 1, now, 1), buff, Self.Generation, power, priorWall || wall.HasValue || SourceBattleMap.Distance(requested, target.Motion?.Destination ?? start) > .1); Queue(now + Math.Min(20, Math.Max(1, c.End - now)), c); return c;
    }
    protected bool FinishWall(WallPush c, long now, out SourceActorState target)
    {
        target = Arena.Actor(c.Target.ObjectId)!; if (target?.Alive != true || target.Life != c.Target) return false;
        if (target.Motion != c.Current) { if (target.Motion is { } m && m.Kind == 1 && m.End <= c.End && target.HasBuff(c.Buff, now) && target.WaterMotionGeneration == target.Generation && target.WaterReclippedMotion == m && target.WaterMotionOrigin == (c.Origin ?? c.Motion)) { c.Origin = target.WaterMotionOrigin; c.Current = m; c.End = m.End; c.HitWall = true; } else { target.RemoveBuff(c.Buff, now); return false; } }
        if (now < c.End) { Queue(Math.Min(now + 20, c.End), c); return false; }
        target.RemoveBuff(c.Buff, now); return true;
    }
    public override void Resource(int delta, long now) { if(Self.TryBorrowResource(delta,now))return; if (Self.Stasis) return; int old = Self.Mp; Self.Mp = Math.Clamp(Self.Mp + delta, 0, (int)Self.BaseStat("iMp").TruncateInt64()); if (Self.Mp != old) Arena.Emit(new MpFact(Self.Id, Self.Mp)); }
    public override bool Piercing(SourceFlight f) => false;
    public override void Hit(SourceFlight f, SourceActorState target, long now) => Self.Damage(target, f.Raw, now, f.School, basic: f.Basic, lifesteal: Self.Life == f.SourceLife ? f.Lifesteal : 0, attackKey: f.AttackKey, attackerAttack: f.AttackerAttack);
}
