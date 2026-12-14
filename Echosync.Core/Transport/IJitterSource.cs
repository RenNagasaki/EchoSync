namespace Echosync.Core.Transport;

public interface IJitterSource
{
    // Uniformly distributed in [0, 1).
    double NextUnit();
}

public sealed class RandomJitterSource : IJitterSource
{
    public double NextUnit() => Random.Shared.NextDouble();
}
