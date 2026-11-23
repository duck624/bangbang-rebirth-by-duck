using System.Numerics;

namespace BangBang.Domain;

public sealed record ControlInput(long Sequence, Vector2 Move, bool Fire, Vector2 Aim);
public sealed record CombatEvent(long Id, int Owner, Vector2 Start, Vector2 Target, decimal Damage);
public sealed class TrainingActor(int id, string name, TankDefinition tank, Vector2 position, bool bot)
{
    public int Id { get; } = id;
    public string Name { get; } = name;
    public TankDefinition Tank { get; } = tank;
    public Vector2 Position { get; internal set; } = position;
    public decimal Hp { get; internal set; } = tank.Stats.Hp;
    public long NextFireAt { get; internal set; }
    public long LastInputAt { get; internal set; }
    public long LastSequence { get; internal set; } = -1;
    public bool Bot { get; } = bot;
    public ControlInput Input { get; internal set; } = new(-1, Vector2.Zero, false, Vector2.Zero);
}

/// <summary>Single-writer simulation. Transport, wall clock, DB and threads stay outside.</summary>
public sealed class TrainingMatch
{
    public const int StepMs = 20;
    public long TimeMs { get; private set; }
    public long Tick { get; private set; }
    public bool Finished { get; private set; }
    public TrainingArena Arena { get; }
    public IReadOnlyList<TrainingActor> Actors { get; }
    private readonly List<CombatEvent> _events = [];
    private long _nextEvent;
    public IReadOnlyList<CombatEvent> Events => _events;

    public TrainingMatch(IReadOnlyList<(string Name, TankDefinition Tank)> members, TankDefinition botTank,
        TrainingArena? arena = null)
    {
        if (members.Count is < 1 or > 2) throw new ArgumentException("Training accepts 1–2 players.");
        if (members.Any(m => !m.Tank.TrainingEnabled) || !botTank.TrainingEnabled)
            throw new InvalidOperationException("Tank combat port is not enabled.");
        Arena = arena ?? TrainingArena.Lab;
        List<TrainingActor> actors = [];
        for (int i = 0; i < members.Count; i++)
            actors.Add(new(i + 1, members[i].Name, members[i].Tank, new(180, 280 + i * 120), false));
        actors.Add(new(100, "Bia tập", botTank, new(470, 340), true));
        Actors = actors;
    }

    public bool Apply(int actorId, ControlInput input)
    {
        var actor = Actors.FirstOrDefault(a => a.Id == actorId && !a.Bot);
        if (Finished || actor is null || actor.Hp <= 0 || input.Sequence <= actor.LastSequence ||
            input.Sequence < 0 || !Finite(input.Move) || !Finite(input.Aim)) return false;
        actor.LastSequence = input.Sequence;
        actor.LastInputAt = TimeMs;
        var movement = input.Move;
        if (movement.LengthSquared() > 1) movement = Vector2.Normalize(movement);
        actor.Input = input with { Move = movement };
        return true;
    }

    public void Step()
    {
        if (Finished) return;
        Tick++;
        TimeMs += StepMs;
        _events.Clear();
        foreach (var actor in Actors)
        {
            if (actor.Bot || actor.Hp <= 0) continue;
            if (TimeMs - actor.LastInputAt > 250)
                actor.Input = actor.Input with { Move = Vector2.Zero, Fire = false };
            Vector2 next = actor.Position + actor.Input.Move * (float)actor.Tank.Stats.Speed * StepMs / 1000f;
            actor.Position = new(Math.Clamp(next.X, 18, Arena.Width - 18), Math.Clamp(next.Y, 18, Arena.Height - 18));
            if (actor.Input.Fire && TimeMs >= actor.NextFireAt) Fire(actor);
        }
        Finished = Actors.Where(a => a.Bot).All(a => a.Hp <= 0);
    }

    private void Fire(TrainingActor actor)
    {
        var direction = actor.Input.Aim - actor.Position;
        if (direction.LengthSquared() < .001f) return;
        direction = Vector2.Normalize(direction);
        Vector2 endpoint = actor.Position + direction * (float)actor.Tank.Stats.Range;
        TrainingActor? hit = null;
        float nearest = float.MaxValue;
        foreach (var target in Actors.Where(a => a.Bot && a.Hp > 0))
        {
            float projection = Vector2.Dot(target.Position - actor.Position, direction);
            if (projection < 0 || projection > (float)actor.Tank.Stats.Range || projection >= nearest) continue;
            if (Vector2.DistanceSquared(target.Position, actor.Position + direction * projection) <= 24 * 24)
            { nearest = projection; hit = target; }
        }
        decimal damage = 0;
        if (hit is not null)
        {
            damage = Math.Min(hit.Hp, CombatMath.PhysicalDamage(actor.Tank.Stats.Attack,
                hit.Tank.Stats.Armor, actor.Tank.Stats.Penetration));
            hit.Hp -= damage;
            endpoint = hit.Position;
        }
        actor.NextFireAt = TimeMs + actor.Tank.Stats.FireIntervalMs;
        _events.Add(new(++_nextEvent, actor.Id, actor.Position, endpoint, damage));
    }

    private static bool Finite(Vector2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y);
}
