namespace DesignPatterns.DependencyInjection;

/// <summary>A service that remembers which instance it is, so the demo can show lifetimes.</summary>
public abstract class Operation
{
    public string Id { get; } = Guid.NewGuid().ToString()[..4];
}

public class TransientOperation : Operation;

public class ScopedOperation : Operation;

public class SingletonOperation : Operation;

/// <summary>
/// A captive dependency: a singleton that takes a scoped service in its constructor.
/// The scoped instance gets captured for the singleton's whole lifetime and shared
/// across every request. Picture a DbContext shared by all users.
/// </summary>
public class CaptiveSingleton(ScopedOperation scoped)
{
    public ScopedOperation Scoped => scoped;
}
