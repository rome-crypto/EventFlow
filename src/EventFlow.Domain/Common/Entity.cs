using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Common;

public abstract class Entity<TId> : IEquatable<Entity<TId>>
    where TId : struct, IStronglyTypedId
{
    public TId Id { get; protected set; }

    protected Entity() { }

    protected Entity(TId id)
    {
        if (id.Value == Guid.Empty)
            throw new ArgumentException("Entity ID cannot be empty.");

        Id = id;
    }

    public bool Equals(Entity<TId>? other)
    {
        return other is not null
            && GetType() == other.GetType()
            && EqualityComparer<TId>.Default.Equals(Id, other.Id);
    }

    public override bool Equals(object? obj)
    {
        return obj is Entity<TId> other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(GetType(), Id);
    }

    public static bool operator ==(Entity<TId>? left, Entity<TId>? right)
    {
        return Equals(left, right);
    }

    public static bool operator !=(Entity<TId>? left, Entity<TId>? right)
    {
        return !Equals(left, right);
    }
}