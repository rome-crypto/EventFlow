namespace EventFlow.Application.Common;

public sealed record ApplicationError(
    string Code,
    string Message);
