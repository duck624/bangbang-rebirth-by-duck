namespace BangBang.Domain;

/// <summary>Local source Time Hunter: absolute rewind, one wormhole explosion and interruptible ten-pulse channel.</summary>
public sealed class TimeHunterSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 325100, [1] = 325201, [2] = 325601, [10] = 325501 };
    private sealed record Rewind(uint Id, MapPoint Position, SourceDecimal Hp, long Begin);
    private sealed class Worm(uint timer, uint warning, MapPoint position, SourceDecimal power, long begin) { public readonly uint Timer = timer, Warning = warning; public uint Npc; public readonly MapPoint Position = position; public readonly SourceDecimal Power = power; public readonly long Begin = begin; public bool Used; }
    private sealed class CastState(int slot, MapPoint destination, SourceDecimal power, uint id = 0) { public readonly int Slot = slot; public readonly MapPoint Destination = destination; public readonly SourceDecimal Power = power; public readonly uint Id = id; public Dictionary<int, (ActorLife Life, SourceMotion? Motion)> Pulls = []; }
    private sealed record RewindTick(Rewind Cast, bool Phase) : SourceKitEvent;
    private sealed record WormTick(Worm Cast, int Phase) : SourceKitEvent;
    private sealed record Warp(CastState Cast) : SourceKitEvent;
    private sealed record PulseTick(CastState Cast, int Index) : SourceKitEvent;
    private Rewind? _rewind; private Worm? _worm; private CastState? _ready, _channel; private long _passiveAt;
    internal bool BotReady => _ready is not null;
    internal bool BotChannel => _channel is not null;
    internal bool BotRewind => _rewind is not null;
    internal (MapPoint Position, long Begin, bool Used)? BotWorm => _worm is { } w ? (w.Position, w.Begin, w.Used) : null;
    public override bool CastLocked => _ready is not null || _channel is not null;
    public override bool WalkingLocked => CastLocked;
    public override bool AcceptsOutsideAim(int slot, long now) => slot is 1 or 2 || slot == 10 && CanWarp(now);
    private bool CanWarp(long now) => _worm is { Used: false } && Self.HasBuff(325502, now);
    public override SkillStatus Status(int slot, long now) => new(slot == 10 && CanWarp(now) ? 325701 : Slots[slot], slot, -1, slot == 10 && CanWarp(now) ? _worm!.Begin + 300 : Self.Cooldowns[slot], 0);
    private void WormSlot(long now) { Cooldown(10, now, true); Cooldown(10, now); }
    public override void Spawn(long now) { Self.Buff(325401, now); Cooldown(10, now, true); }
    public override bool RejectBuff(SourceActorState caster, int template) { var row = Arena.Data.Row("BuffTemplate_table", ("nBuffId", template)); return _rewind is { } r && Arena.Now < r.Begin + 2000 && caster.Camp != Self.Camp && (row.Int("nEffectType") == 35 || row.Int("nEffectType") == 66 && (row.Int("fEffectValB", 31) & 30) != 0); }
    private bool Silenced(long now) => Self.Buffs.Active(now).Any(b => b.Caster != Self.Id && Silence(b.Template));
    private bool Silence(int template) { var row = Arena.Data.Row("BuffTemplate_table", ("nBuffId", template)); return row.Int("nEffectType") is 35 or 66 && (row.Int("fEffectValB") == 0 || (row.Int("fEffectValB") & 30) != 0); }
    private void EndRewind(long now) { var cast = _rewind; _rewind = null; if (cast is null) return; Arena.RemoveObject(cast.Id); foreach (int buff in new[] { 325201, 325202, 325211, 325212, 325213 }) Self.RemoveBuff(buff, now); }
    public override void Interrupt(long now)
    {
        var cast = _channel ?? _ready; _channel = _ready = null; if (cast is not null)
        {
            int skill = cast.Slot == 10 ? 325701 : 325601; Arena.Emit(new InterruptFact(Self.Id, skill)); if (cast.Slot == 2)
            {
                Arena.RemoveObject(cast.Id); foreach (int buff in new[] { 325611, 325612, 325613, 325605 }) Self.RemoveBuff(buff, now); Self.Buff(325621, now);
                foreach (var target in Arena.Actors.ToArray()) { if (target.Buffs.LastCaster(325607) != Self.Id) continue; if (target.HasBuff(325607, now) && target.Motion?.Kind == 1 && cast.Pulls.TryGetValue(target.Id, out var held) && target.Life == held.Life && target.Motion == held.Motion) { target.Position = target.PositionAt(now); target.Motion = null; target.ForcedUntil = now; Arena.Emit(new PositionFact(target.Id, target.Position)); } foreach (int buff in new[] { 325601, 325603, 325604, 325607 }) if (target.Buffs.LastCaster(buff) == Self.Id) target.RemoveBuff(buff, now); }
            }
        }
        if (!Self.Alive) EndRewind(now); Self.SyncSpeed(now);
    }
    public override void Update(long now) { if (_rewind is { } r && now >= r.Begin + 2000 && Silenced(now)) EndRewind(now); if (CastLocked && Silenced(now)) Interrupt(now); }
    public override void BasicDamageReceived(SourceActorState source, SourceHit hit, long now)
    { if (!Self.Alive || now < _passiveAt) return; _passiveAt = now + 1000; Self.Buff(325412, now); var pos = Self.PositionAt(now); var power = Self.Stat("iEgAtk", now); foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 192).ToArray()) { Self.Damage(target, power * D("1.5"), now, school: "energy"); Self.Buff(325413, now, target); } }
    private void Pulse(CastState cast, int index, long now)
    {
        var pos = Self.PositionAt(now); Self.Buff(325605, now); Self.Buff(325613, now);
        foreach (var target in Arena.Actors.ToArray())
        {
            double distance = SourceBattleMap.Distance(pos, target.PositionAt(now)); if (!target.Alive || target.Camp == Self.Camp || distance > 264) continue;
            if (index > 0) Self.Damage(target, cast.Power * (D("1.26") - D(".63") * D(distance.ToString("R", System.Globalization.CultureInfo.InvariantCulture)) / 264), now, school: "energy", periodic: true);
            if (!target.Alive || target.Kit.CcImmune(false) || Arena.Controls.CcImmune(target.ControlState(), now) || index == 10) continue;
            foreach (int buff in new[] { 325601, 325603, 325604, 325607 }) Self.Buff(buff, now, target, duration: 300);
            if (distance > 72) { var (start, _) = SourceMeleeRules.PrepareDisplacement(target, now); double remaining = SourceBattleMap.Distance(start, pos); var dest = SourceGeometry.PointAt(start, pos, Math.Min(27, Math.Max(0, remaining - 72)) / Math.Max(1, remaining)); target.SetMotion(start, dest, 90, now, 1); target.ForcedUntil = target.Motion!.Value.End; cast.Pulls[target.Id] = (target.Life, target.Motion); Arena.Emit(new PositionFact(target.Id, target.Motion.Value.Destination, 90, 1)); }
        }
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case RewindTick r:
                if (!ReferenceEquals(_rewind, r.Cast) || !Self.Alive) return; if (Silenced(now)) { EndRewind(now); return; }
                if (r.Phase) Self.Buff(325213, now); else { Self.Position = Self.BlinkDestination(Self.PositionAt(now), r.Cast.Position); Self.Motion = null; Self.ForcedUntil = now; Self.CommitFormHealth(SourceDecimal.Min(Self.MaxHp, r.Cast.Hp), now); Arena.Emit(new PositionFact(Self.Id, Self.Position)); EndRewind(now); }
                break;
            case WormTick { Phase: 0 } w: w.Cast.Npc = Arena.AddSourceObject(Self, 325511, w.Cast.Position, 5, 1, 325511, 325512); Arena.RemoveObject(w.Cast.Warning); break;
            case WormTick { Phase: 1 } w: if (ReferenceEquals(_worm, w.Cast)) { w.Cast.Used = true; Self.RemoveBuff(325502, now); WormSlot(now); } break;
            case WormTick w:
                Arena.RemoveObject(w.Cast.Timer); Arena.RemoveObject(w.Cast.Npc, true); if (ReferenceEquals(_worm, w.Cast)) _worm = null; foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(w.Cast.Position, a.PositionAt(now)) <= 192).ToArray()) { Self.Damage(target, w.Cast.Power * D("3.24"), now, school: "energy"); Self.Buff(325522, now, target); }
                break;
            case Warp w:
                if (!ReferenceEquals(_ready, w.Cast)) return; if (!Self.Alive || Silenced(now)) { Interrupt(now); return; }
                _ready = null; var start = Self.PositionAt(now); Self.Position = Self.BlinkDestination(start, w.Cast.Destination); Self.Motion = null; Self.ForcedUntil = now; Arena.Emit(new SkillFact(Self.Id, 325701, start, Self.Position)); Arena.Emit(new PositionFact(Self.Id, Self.Position)); Self.SyncSpeed(now); break;
            case PulseTick tick:
                if (!ReferenceEquals(_ready ?? _channel, tick.Cast) || !Self.Alive) return; if (Silenced(now) || Arena.Controls.Types(Self.ControlState(), now).Contains(30)) { Interrupt(now); return; }
                _ready = null; _channel = tick.Cast; if (tick.Index == 0) { var pos = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, 325601, pos, pos, Self.Id)); }
                Pulse(tick.Cast, tick.Index, now); if (tick.Index == 10) Interrupt(now); else Arena.Schedule(now + 300, new KitTickEvent(Self.Id, new PulseTick(tick.Cast, tick.Index + 1))); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "energy", basic: true, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now)) return; bool warp = slot == 10 && CanWarp(now); if (!warp && Self.Cooldowns[slot] > now || slot == 0 && (!Arena.Map.Inside(dest) || dest == start) || slot == 10 && (warp ? SourceBattleMap.Distance(start, _worm!.Position) > 600 : !Arena.Map.Inside(dest) || SourceBattleMap.Distance(start, dest) > 480)) return;
        var power = Self.Stat("iEgAtk", now);
        if (warp) { _ready = new(10, _worm!.Position, power); _worm.Used = true; Self.RemoveBuff(325502, now); WormSlot(now); Arena.Schedule(now + 50, new KitTickEvent(Self.Id, new Warp(_ready))); Arena.Emit(new SkillFact(Self.Id, 325701, start, _ready.Destination, Ready: 1)); Self.SyncSpeed(now); return; }
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, 2 => 30000, _ => 8000 }, slot);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true);
        else
        {
            Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: slot == 2 ? 1 : 0)); if (slot == 1) { _rewind = new(Arena.AddObject(Self, 325221, start), start, Self.Hp, now); Arena.Schedule(now + 2000, new KitTickEvent(Self.Id, new RewindTick(_rewind, true))); Arena.Schedule(now + 3500, new KitTickEvent(Self.Id, new RewindTick(_rewind, false))); foreach (int buff in new[] { 325201, 325202, 325211, 325212 }) Self.Buff(buff, now); }
            else if (slot == 10) { uint warning = Arena.AddObject(Self, 325501, dest), timer = Arena.AddObject(Self, 325504, dest); _worm = new(timer, warning, dest, power, now); Arena.Schedule(now + 300, new KitTickEvent(Self.Id, new WormTick(_worm, 0))); Arena.Schedule(now + 3500, new KitTickEvent(Self.Id, new WormTick(_worm, 1))); Arena.Schedule(now + 3800, new KitTickEvent(Self.Id, new WormTick(_worm, 2))); Self.Buff(325502, now); Self.Buff(325503, now); Cooldown(10, now, true); }
            else { uint id = Arena.AddObject(Self, 325614, start); _ready = new(2, start, power, id); Arena.Schedule(now + 200, new KitTickEvent(Self.Id, new PulseTick(_ready, 0))); Self.Position = start; Self.Motion = null; foreach (int buff in new[] { 325611, 325612, 325613 }) Self.Buff(buff, now, duration: 3200); }
        }
        Cooldown(slot, now); Self.SyncSpeed(now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
