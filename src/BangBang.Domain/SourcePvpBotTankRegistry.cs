namespace BangBang.Domain;

/// <summary>
/// Hợp đồng chính sách AI legacy cho từng nhóm tank bot (tương ứng bot_ai01..20.py).
/// Chỉ trả ý định; không thực thi chiêu hay sửa trạng thái trận.
/// </summary>
public interface ISourcePvpBotTankPolicy
{
    IReadOnlyCollection<int> TankIds { get; }

    int BasicRange(SourcePvpBotSkillSelf self) => self.FireRange;
    int BasicRange(SourcePvpBotSkillContext context) => BasicRange(context.Self);
    int DesiredRange(SourcePvpBotSkillSelf self) => 420;
    int DesiredRange(SourcePvpBotSkillContext context) => DesiredRange(context.Self);
    bool AllowBackpedal(SourcePvpBotSkillSelf self, int desiredRange) => desiredRange > 200;
    bool CanRecover(SourcePvpBotSkillSelf self) => true;
    bool CanRecover(SourcePvpBotSkillContext context) => CanRecover(context.Self);
    bool SoulRetreatExempt(SourcePvpBotSkillSelf self) => false;
    bool SoulRetreatExempt(SourcePvpBotSkillContext context) => SoulRetreatExempt(context.Self);
    bool PrefersSlot10LastStand(int tankId) => false;
    bool CanRecastSlot2(SourcePvpBotSkillSelf self) => false;
    bool CanCleanseSlot2(SourcePvpBotSkillSelf self) => false;
    bool IsChanneling(SourcePvpBotSkillContext context) => false;
    bool NeedsAimSteer(int tankId) => false;
    bool HoldStealth(
    SourcePvpBotSkillContext context,
    SourcePvpBotTargetObservation target,
    bool retreat) => false;
    bool BasicAllowed(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target) => true;
    bool NeedsFullSeenForSupport(int tankId) => false;
    IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
    SourcePvpBotSkillContext context,
    IReadOnlyList<SourcePvpBotTargetObservation> seen,
    bool recovering) => [];

    IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets) =>
        SupportChoices(context, seen, recovering);

    IReadOnlyList<SourcePvpBotSkillChoice> StructureChoices(
        SourcePvpBotSkillContext context,
        MapPoint destination,
        bool retreat) => [];

    IReadOnlyList<SourcePvpBotSkillChoice> StructureChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        MapPoint destination,
        bool retreat) =>
        StructureChoices(context, destination, retreat);

    IReadOnlyList<SourcePvpBotSkillChoice> StructureChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint destination,
        bool retreat) =>
        StructureChoices(context, target, destination, retreat);

    IReadOnlyList<SourcePvpBotSkillChoice> CcBreakChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets,
        MapPoint destination,
        bool retreat,
        bool blocked,
        long now) => [];

    MapPoint? AdjustGoal(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint? goal,
        bool recovering) => goal;

    IReadOnlyList<SourcePvpBotSkillChoice> Choices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets,
        MapPoint destination,
        bool retreat,
        bool blocked,
        long now);
}

/// <summary>
/// Sổ đăng ký trung tâm các tank bot đã chuyển chính sách AI legacy.
/// Mỗi đợt 5b..5h chỉ cần thêm nhóm SourcePvpBotAiXX vào danh sách đăng ký.
/// </summary>
public static class SourcePvpBotTankRegistry
{
    private static readonly IReadOnlyDictionary<int, ISourcePvpBotTankPolicy> Policies = Build();

    public static bool Supports(int tankId) => Policies.ContainsKey(tankId);

    public static IReadOnlyCollection<int> SupportedTankIds => Policies.Keys.ToArray();

    public static ISourcePvpBotTankPolicy Require(int tankId) =>
        Policies.TryGetValue(tankId, out var policy)
            ? policy
            : throw new NotSupportedException(
                $"Chính sách AI legacy chưa hỗ trợ tank bot {tankId}.");

    private static IReadOnlyDictionary<int, ISourcePvpBotTankPolicy> Build()
    {
        var map = new Dictionary<int, ISourcePvpBotTankPolicy>();

        void Register(ISourcePvpBotTankPolicy policy)
        {
            foreach (int id in policy.TankIds)
                map.Add(id, policy);
        }

        Register(new ZoroBotPolicy());
        Register(new IchigoBotPolicy());
        Register(new SourcePvpBotAiCore());
        Register(new SourcePvpBotAi01());
        Register(new SourcePvpBotAi02());
        Register(new SourcePvpBotAi03());
        Register(new SourcePvpBotAi04());
        Register(new SourcePvpBotAi05());
        Register(new SourcePvpBotAi06());
        Register(new SourcePvpBotAi07());
        Register(new SourcePvpBotAi08());
        Register(new SourcePvpBotAi09());
        Register(new SourcePvpBotAi10());
        Register(new SourcePvpBotAi11());
        Register(new SourcePvpBotAi12());
        Register(new SourcePvpBotAi13());
        Register(new SourcePvpBotAi14());
        Register(new SourcePvpBotAi15());
        Register(new SourcePvpBotAi16());
        Register(new SourcePvpBotAi17());
        Register(new SourcePvpBotAi18());
        Register(new SourcePvpBotAi19());
        Register(new SourcePvpBotAi20());

        return map;
    }

    private sealed class ZoroBotPolicy : ISourcePvpBotTankPolicy
    {
        public IReadOnlyCollection<int> TankIds { get; } = [10000077];

        public int DesiredRange(SourcePvpBotSkillSelf self) => 260;

        public bool PrefersSlot10LastStand(int tankId) => true;

        public bool NeedsAimSteer(int tankId) => true;

        public IReadOnlyList<SourcePvpBotSkillChoice> Choices(
            SourcePvpBotSkillContext context,
            SourcePvpBotTargetObservation target,
            IReadOnlyList<SourcePvpBotTargetObservation> seen,
            IReadOnlyList<SourcePvpBotBulletObservation> bullets,
            MapPoint destination,
            bool retreat,
            bool blocked,
            long now) =>
            SourcePvpBotSkillPolicy.ZoroChoices(
                context, target, seen, bullets, destination, retreat, blocked, now);
    }

    private sealed class IchigoBotPolicy : ISourcePvpBotTankPolicy
    {
        public IReadOnlyCollection<int> TankIds { get; } = [10000064];

        public int BasicRange(SourcePvpBotSkillSelf self) =>
            self.Buffs.Contains(339111) ? 408 : self.FireRange;

        public int DesiredRange(SourcePvpBotSkillSelf self) =>
            Math.Min(300, BasicRange(self) - 36);

        public bool CanRecover(SourcePvpBotSkillSelf self) => !self.Vanish;

        public bool CanRecastSlot2(SourcePvpBotSkillSelf self) =>
            self.Buffs.Contains(339303);

        public bool CanCleanseSlot2(SourcePvpBotSkillSelf self) =>
            self.Slot2Skill == 339301;

        public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
            SourcePvpBotSkillContext context,
            IReadOnlyList<SourcePvpBotTargetObservation> seen,
            bool recovering) =>
            SourcePvpBotSkillPolicy.IchigoSupport(context, seen, recovering);

        public IReadOnlyList<SourcePvpBotSkillChoice> Choices(
            SourcePvpBotSkillContext context,
            SourcePvpBotTargetObservation target,
            IReadOnlyList<SourcePvpBotTargetObservation> seen,
            IReadOnlyList<SourcePvpBotBulletObservation> bullets,
            MapPoint destination,
            bool retreat,
            bool blocked,
            long now) =>
            SourcePvpBotSkillPolicy.IchigoChoices(
                context, target, seen, bullets, destination, retreat, blocked, now);
    }
}