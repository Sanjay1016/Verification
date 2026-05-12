namespace QuiptMapping.Ml;

// DI-friendly wrapper so optional MiniLM engine can be injected without null singletons.

/// <summary>
/// Holds an optional <see cref="MiniLmOnnxEngine"/> for DI (nullable singletons are awkward in MS.Ext.DI).
/// </summary>
public sealed class MiniLmService : IDisposable
{
    public MiniLmOnnxEngine? Engine { get; }

    public MiniLmService(MiniLmOnnxEngine? engine) => Engine = engine;

    public void Dispose() => Engine?.Dispose();
}
