using System.Collections.ObjectModel;

namespace BangBang.Domain;

/// <summary>Thông tin riêng NPC phụ bản; không phải một người chơi hoặc AI tank PvP.</summary>
public sealed record SourcePveNpcInfo(int Template, int Point, int Rule = -1, bool Loop = false,
    int Remaining = 0, int Logic = 1, bool Unscored = false, bool Hostage = false, bool Trap = false);

/// <summary>Bốn NPC/vũ khí map201 từ PveNpc; chưa tự chạy AI hay mở phòng.</summary>
public sealed class SourcePveNpc201Kit : SourceBattleKit
{
    private readonly SourcePveBalance _balance;
    private readonly SourcePveNpcInfo _npc;
    public int ShotSkill { get; }
    public int FireRange { get; }
    public int NoticeFireRange { get; }
    public SourcePveNpcInfo Definition => _npc;
    private sealed record Burst(int Generation, int Target) : SourceKitEvent;
    private readonly IReadOnlyDictionary<int, int> _slots;
    public override IReadOnlyDictionary<int, int> Slots => _slots;
    public override bool MovableSummon => true;
    public override SourceDecimal PveArmorConstant => _balance.ArmorConstant(_npc.Template);

    public static SourceActorState Spawn(SourceBattleArena arena, SourcePveBalance balance, int template, int point, MapPoint position) =>
        arena.AddPveNpc201(balance, template, point, position);

    private static SourceRow Arms(SourceCombatData data, int template) => data.Row("AINpcArmsTemplate_table",
        ("nTemplateId", data.Row("AINpcTemplate_table", ("nTemplateId", template)).Int("nArmsId")));
    private static void Require(SourcePveBalance balance, int template)
    {
        if (balance.Request.LayoutId != 201 || template is not (1102 or 1109 or 1115 or 1120))
            throw new UnresolvedFormulaException("NPC/vũ khí PvE này chưa được mở bộ xử lý.");
    }
    public static SourceActorInfo CreateInfo(SourceCombatData data, SourcePveBalance balance, int id,
        int template, int point, MapPoint position)
    {
        Require(balance, template);
        if ((uint)id >> 26 != 5) throw new ArgumentException("NPC PvE phải có danh tính native loại5.");
        var arms = Arms(data, template); var values = new Dictionary<string, SourceDecimal>(balance.Stats(template));
        int skill = arms.Int("nSkillId");
        values["iSpeed"] = arms.Int("iSpeed"); values["iFireInterv"] = arms.Int("iFireInterv", 1000);
        values["nFireRange"] = skill == 1000009 ? 360 : arms.Int("iFireRange"); values["iMp"] = 0;
        return new(id, 0, "", 10000019, 1, 0, position, Human: false,
            Summon: new(template, 0, new ReadOnlyDictionary<string, SourceDecimal>(values)), PveNpc: new(template, point));
    }
    public SourcePveNpc201Kit(SourceActorState actor, SourcePveBalance balance) : base(actor)
    {
        _npc = actor.Info.PveNpc ?? throw new ArgumentException("Thiếu thông tin NPC phụ bản.");
        Require(balance, _npc.Template); _balance = balance;
        if (actor.Arena.Map.Id != 201 || actor.Info.Human || actor.Info.AccountId != 0 || actor.Camp != 0)
            throw new ArgumentException("NPC map201 không được thay người chơi hoặc NPC map khác.");
        var arms = Arms(Arena.Data, _npc.Template); ShotSkill = arms.Int("nSkillId");
        NoticeFireRange = checked((int)Self.BaseStat("nFireRange").TruncateInt64());
        FireRange = Math.Min(NoticeFireRange, Arena.Data.Row("SkillTemplate_table", ("nId", ShotSkill)).Int("iRange"));
        _slots = new ReadOnlyDictionary<int, int>(new Dictionary<int, int> { [0] = ShotSkill });
        Self.Cooldowns = new() { [0] = 0 };
    }
    public override ObjectAddedFact? NpcSnapshot(long now) => new((uint)Self.Id, 0, _npc.Template,
        Self.PositionAt(now), Self.Camp, Hp: checked((int)Self.Hp.CeilingInt64()), MaxHp: checked((int)Self.MaxHp.CeilingInt64()));
    public override SourceDecimal OutgoingRaw(SourceActorState target, SourceDecimal raw, bool basic, string school, long now) =>
        raw * _balance.EnemyMultiplier(_npc.Template, Self.Camp, true);
    public override void TauntAttack(SourceActorState target, long now, MapPoint start, MapPoint dest)
    {
        if (!target.Alive || target.Untargetable || SourceBattleMap.Distance(Self.PositionAt(now), target.PositionAt(now)) > FireRange) return;
        Cast(0, start, dest, target.Id, now);
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now)
    {
        if (slot != 0 || !Self.Alive || Self.Blocked("attack", now) || Self.Sealed(0, now) || Self.Cooldowns[0] > now || start == dest) return;
        Self.Cooldowns[0] = checked(now + (_npc.Template == 1120 ? 4000 : Self.FireInterval(now)));
        if (_npc.Template == 1120)
            foreach (int offset in new[] { 1000, 2000 }) Arena.Schedule(now + offset, new KitTickEvent(Self.Id, new Burst(Self.Generation, target)));
        Shot(dest, now);
    }
    private void Shot(MapPoint dest, long now)
    {
        var start = Self.PositionAt(now); if (start == dest) return;
        if (_npc.Template != 1115)
        { Arena.Shoot(Self, ShotSkill, start, dest, Self.Stat("iAttack", now), "physical", basic: true); return; }
        var end = Round(SourceGeometry.PointAt(start, dest, 360 / SourceBattleMap.Distance(start, dest)));
        var wall = Arena.Map.WallContact(start, end); var water = SourceGeometry.RectangleContact(start, end, Arena.WaterRectangles(now));
        double fraction = Math.Min(wall ?? 1, water ?? 1); end = Round(SourceGeometry.PointAt(start, end, fraction));
        uint id = Arena.NewId(2);
        Arena.Emit(new ProjectileFact(id, Self.Id, ShotSkill, start, end, 32767));
        Arena.Emit(new ProjectileEndFact(id, true));
        foreach (var target in Arena.Actors.ToArray())
        {
            if (!target.Alive || target.Camp == Self.Camp || !target.Kit.AreaTargetable ||
                !SourceMeleeRules.InStrip(target.PositionAt(now), start, end, SourceBattleMap.Distance(start, end), 24) ||
                Arena.Map.WallContact(start, target.PositionAt(now), exclude: target.Info.MapNpc is { } n ? new HashSet<MapRectangle> { n.Rectangle } : null) is not null ||
                BlockInstant(target, now)) continue;
            Self.Damage(target, Self.Stat("iEgAtk", now), now, "energy", basic: true);
        }
    }
    private static MapPoint Round(MapPoint p) => new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    private static bool BlockInstant(SourceActorState target, long now) =>
        target.Info.TankId == 10000115 && target.Kit.AvoidInstantProjectile(now) ||
        new[] { 351401, 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now));
    public override void Event(SourceKitEvent value, long now)
    {
        if (value is not Burst b || b.Generation != Self.Generation || !Self.Alive || Self.Blocked("attack", now) || Self.Sealed(0, now)) return;
        var target = Arena.Actor(b.Target);
        if (target is null || !Arena.Observable(Self, target, now) || SourceBattleMap.Distance(Self.PositionAt(now), target.PositionAt(now)) > NoticeFireRange) return;
        Shot(target.PositionAt(now), now);
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) =>
        Self.Damage(target, flight.Raw, now, flight.School, basic: true, sourceLife: flight.SourceLife,
            attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
}
