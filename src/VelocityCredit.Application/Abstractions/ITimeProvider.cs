namespace VelocityCredit.Application.Abstractions;

public interface ITimeProvider
{
    DateTime UtcNow { get; }
}