namespace BangBang.Domain;

/// <summary>zoro_actions.py port, staged behind the native-battle gate until complete scenario regression.</summary>
public sealed class ZoroSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override bool BorrowChainPending => _ready is not null;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 351100, [1] = 351201, [2] = 351301, [10] = 351401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 2 };
    private sealed record Blink(MapPoint Start, MapPoint Destination, SourceDecimal Power, int Generation) : SourceKitEvent;
    private sealed record Reflection(int Generation, SourceDecimal Power, long End) : SourceKitEvent;
    private sealed record Mark(int Generation, int TargetGeneration, long End, int Version);
    private Blink? _ready;
    private int _spaceCount = 3, _scatterCount;
    private long _spaceNextCharge;
    private readonly Dictionary<int, Mark> _marks = [];
    private readonly Queue<Reflection> _reflections = [];
    private MapPoint? _botAim;
    private int _botAimGeneration = -1;

    // Chỉ đọc trạng thái thật; không cho AI tự sửa scatter hoặc ready.
    public bool BotReady => _ready is not null;
    public int BotScatterCount => _scatterCount;

    internal void SetBotAim(ActorLife life, MapPoint destination)
    {
        if (Self.Info.Human ||
            Self.Info.Summon is not null ||
            Self.Life != life ||
            !Self.Alive)
        {
            throw new InvalidOperationException(
                "Không thể cập nhật hướng ngắm cho đời bot này.");
        }

        if (!Arena.Map.Inside(destination))
            throw new ArgumentException("Hướng ngắm bot không hợp lệ.");

        _botAim = destination;
        _botAimGeneration = life.Generation;
    }
    public override bool CastLocked => _ready is not null;
    public override bool WalkingLocked => _ready is not null;

    public override IReadOnlyList<SourceStockState> StockState() => [new(2, _spaceCount, _spaceNextCharge)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks) { foreach (var s in stocks) { if (s.Slot == 2) { _spaceCount = s.Count; _spaceNextCharge = s.NextCharge; } } }
    public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 2 ? _spaceCount : -1, Self.Cooldowns[slot], slot == 2 ? _spaceNextCharge : 0);
    public override void Spawn(long now)
    {
        _reflections.Clear();
        _botAim = null;
        _botAimGeneration = -1;
        Self.Buff(351101, now);
    }
    private void ApplyMark(SourceActorState target, long now, int generation)
    {
        if (Self.BorrowExecution is not null) return;
        foreach (int t in new[] { 351111, 351112, 351113 }) Self.Buff(t, now, target);
        if (target.Buffs.Get(351112, now)?.Caster == Self.Id) _marks[target.Id] = new(generation, target.Generation, now + 3000, target.Buffs.Version(351112));
    }
    public override void TargetDied(SourceActorState target, long now)
    {
        if (!_marks.Remove(target.Id, out var mark) || mark.End <= now || mark.Generation != Self.Generation || !Self.Alive || mark.TargetGeneration != target.Generation ||
            target.Buffs.Version(351112) != mark.Version || target.Buffs.LastCaster(351112) != Self.Id) return;
        Self.Cooldowns[1] = now; Cooldown(1, now); var p = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, 351121, p, p));
    }
    public override bool Piercing(SourceFlight flight) => flight.Path.Template != 351100;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    {
        if (flight.Path.Template == 351100)
        {
            _marks.TryGetValue(target.Id, out var mark);
            bool marked = mark is not null && mark.End > now && mark.TargetGeneration == target.Generation && target.Buffs.Get(351112, now)?.Caster == Self.Id;
            Self.Damage(target, flight.Raw, now, basic: true, attackKey: flight.AttackKey);
            if (marked && Self.Alive && Self.Generation == flight.SourceLife.Generation && Self.Generation == mark!.Generation)
            {
                ApplyMark(target, now, mark.Generation); Self.RestoreHp(flight.AttackerAttack * SourceDecimal.Parse(".25"), now);
                foreach (int slot in new[] { 1, 10 }) { Self.Cooldowns[slot] = Math.Max(now, Self.Cooldowns[slot] - 500); Cooldown(slot, now); }
                if (_spaceNextCharge != 0) { _spaceNextCharge = Math.Max(now, _spaceNextCharge - 500); Cooldown(2, now); }
            }
            return;
        }
        var missing = target.MaxHp - target.Hp;
        ApplyMark(target, now, flight.SourceLife.Generation);
        Self.Damage(target, flight.Raw, now, reflected: flight.Reflected, attackKey: flight.AttackKey, sourceLife: flight.SourceLife);
        if (flight.Path.Template == 351301)
        { Self.Damage(target, missing * SourceDecimal.Parse(".05"), now, school: "true", sourceLife: flight.SourceLife); Self.Buff(351303, now, target); }
    }
    public override void Reflect(SourceFlight flight, long now)
    {
        if (!flight.Reflected) Arena.Schedule(now, new KitTickEvent(Self.Id, new Reflection(Self.Generation, Self.Stat("iAttack", now), now + 2000)));
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Reflection r:
                if (!Self.Alive || Self.Generation != r.Generation) return;
                _reflections.Enqueue(r);

                if (Self.Info.Human)
                {
                    Arena.Emit(new AutoBulletFact(), only: Self.Id);
                }
                else
                {
                    // Theo zoro_actions.py: bot dùng hướng đã lưu.
                    // Chưa có hướng hợp lệ thì dùng chính vị trí bản thân;
                    // AutoAim sẽ bỏ yêu cầu thay vì tự nhìn địch mới.
                    var destination =
                        _botAim.HasValue &&
                        _botAimGeneration == Self.Generation
                            ? _botAim.Value
                            : Self.PositionAt(now);

                    AutoAim(destination, now);
                }

                break;
            case Blink cast:
                if (!ReferenceEquals(_ready, cast) || !Self.Alive) return;
                _ready = null; Self.Position = Self.BlinkDestination(cast.Start, cast.Destination); Self.Motion = null;
                Arena.Emit(new PositionFact(Self.Id, Self.Position)); Arena.Emit(new SkillFact(Self.Id, 351201, cast.Start, Self.Position));
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && a.Kit.AreaTargetable).ToArray())
                    if (SourceMeleeRules.InStrip(target.PositionAt(now), cast.Start, Self.Position, Math.Min(432, SourceBattleMap.Distance(cast.Start, Self.Position)), 96))
                    { Self.Buff(351202, now, target); ApplyMark(target, now, cast.Generation); Self.Damage(target, cast.Power * SourceDecimal.Parse("2.07"), now); }
                _scatterCount = 3; foreach (int t in new[] { 351204, 351205, 351206 }) Self.Buff(t, now); Self.SyncSpeed(now); break;
        }
    }
    public override void AutoAim(MapPoint destination, long now)
    {
        if (_reflections.Count == 0) return; var r = _reflections.Dequeue(); var start = Self.PositionAt(now);
        if (!Self.Alive || Self.Generation != r.Generation || r.End < now || start == destination) return;
        Arena.Shoot(Self, 351411, start, destination, r.Power * SourceDecimal.Parse("1.5"), "physical", reflected: true, throughWalls: true);
    }
    public override IReadOnlyList<BattleFactEnvelope> Presentation(long now)
    {
        var facts = new List<BattleFactEnvelope>();
        if (_ready is { } cast && Self.Alive)
            facts.Add(new(new SkillFact(Self.Id, 351201, cast.Start, cast.Destination, Ready: 1)));
        foreach (var reflection in _reflections.Where(r => r.Generation == Self.Generation && r.End >= now && Self.Alive))
            facts.Add(new(new AutoBulletFact(), OnlyViewer: Self.Id));
        return facts;
    }
    public override void Interrupt(long now)
    {
        if (_ready is not null) { _ready = null; Arena.Emit(new InterruptFact(Self.Id, 351201)); }
        Self.RemoveBuff(351401, now); Self.RemoveBuff(351402, now); Self.SyncSpeed(now);
    }
    public override void Update(long now)
    {
        while (_spaceNextCharge != 0 && _spaceNextCharge <= now)
        { _spaceCount = Math.Min(3, _spaceCount + 1); _spaceNextCharge = _spaceCount < 3 ? _spaceNextCharge + Self.SkillCooldown(10000) : 0; Cooldown(2, now); }
        if (_ready is not null && Self.Sealed(1, now) || Self.HasBuff(351401, now) && Self.Sealed(10, now)) Interrupt(now);
        foreach (int key in _marks.Where(p => p.Value.End <= now).Select(p => p.Key).ToArray()) _marks.Remove(key);
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now)
    {
        if (!Slots.ContainsKey(slot) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (slot != 10 && (start == dest || !Arena.Map.Inside(dest)) || slot == 2 && _spaceCount == 0) return;
        var power = Self.Stat("iAttack", now); int duration = slot switch { 0 => Self.FireInterval(now), 1 => 10000, 2 => 1500, _ => 10000 };
        Self.Cooldowns[slot] = now + Self.SkillCooldown(duration, slot);
        if (slot == 2) { _spaceCount--; if (_spaceNextCharge == 0) _spaceNextCharge = now + Self.SkillCooldown(10000); }
        Cooldown(slot, now);
        if (slot == 0)
        {
            bool scatter = Self.HasBuff(351204, now) && _scatterCount > 0;
            if (scatter && --_scatterCount == 0) Self.RemoveBuff(351204, now);
            double angle = Math.Atan2(dest.Y - start.Y, dest.X - start.X); var hits = new HashSet<ActorLife>();
            foreach (int offset in Self.BorrowExecution is not null ? new[] { 0, -15, 15 } : scatter ? new[] { -15, 0, 15 } : new[] { 0 })
            {
                double d = angle + offset * Math.PI / 180;
                var aim = new MapPoint(Math.Round(start.X + (Self.BorrowExecution is null ? 336 : 600) * Math.Cos(d), MidpointRounding.ToEven), Math.Round(start.Y + (Self.BorrowExecution is null ? 336 : 600) * Math.Sin(d), MidpointRounding.ToEven));
                Arena.Shoot(Self, Self.BorrowExecution is null ? 351100 : 330100, start, aim, Self.BorrowExecution is null ? power : Self.Stat("iEgAtk", now), Self.BorrowExecution is null ? "physical" : "energy", basic: true, sharedHits: Self.BorrowExecution is null && scatter ? hits : null);
            }
        }
        else if (slot == 10) { Self.Buff(351401, now); Self.Buff(351402, now); }
        else if (slot == 2) Arena.Shoot(Self, 351301, start, dest, power * SourceDecimal.Parse("3.22"), "physical", throughWalls: true);
        else
        {
            var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false);
            Self.Position = stopped ? body : start; Self.Motion = null;
            _ready = new(start, SourceMeleeRules.Aimed(start, dest, 456, true), power, Self.Generation);
            Arena.Schedule(now + 50, new KitTickEvent(Self.Id, _ready)); Arena.Emit(new SkillFact(Self.Id, 351201, start, _ready.Destination, Ready: 1)); Self.SyncSpeed(now);
        }
    }
}
