namespace EventFlow.Domain.ValueObjects;

public interface IStronglyTypedId
{
    Guid Value { get; }
}