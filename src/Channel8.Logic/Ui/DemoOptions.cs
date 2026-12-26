namespace Channel8.Logic.Ui;

/// <summary>Start ohne Karte: <c>--demo --zustand=NoSignal --hdr --geschuetzt</c>. <c>--hdr</c> heißt: Der Monitor zeigt HDR.</summary>
public sealed record DemoOptions(bool Enabled, EngineState State, bool Hdr, bool MaybeProtected)
{
    public static DemoOptions Parse(IReadOnlyList<string> args)
    {
        const string prefix = "--zustand=";
        var name = args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
        var state = name is null ? EngineState.Running : Enum.Parse<EngineState>(name, ignoreCase: true);
        if (!Enum.IsDefined(state))
        {
            throw new ArgumentException($"Zustand {name} gibt es nicht");
        }

        return new(args.Contains("--demo"), state, args.Contains("--hdr"), args.Contains("--geschuetzt"));
    }
}
