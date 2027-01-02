using Logger;

namespace YtPlaylist;

sealed class AppArgumentsCopy : AppArguments
{
    public string? Source { get; private set; }
    public string? Destination { get; private set; }
    public string? IssuesFile { get; private set; }

    protected override void ReadOptions(string[] opts, ref int i, ref bool success)
    {
        string? w;
        string v = opts[i++];

        switch (v)
        {
            case "--not-matched":
                if (IssuesFile is not null)
                {
                    Log.Error($"Issues file already defined");
                    success = false;
                    break;
                }

                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a path name after option {v}");
                    success = false;
                    break;
                }

                IssuesFile = w;
                break;
            default:
                i--;
                base.ReadOptions(opts, ref i, ref success);
                break;
        }
    }

    protected override void ReadArguments(string[] args, ref int i, ref bool success)
    {
        if (Source is null)
        {
            Source = args[i++];
            return;
        }

        if (Destination is null)
        {
            Destination = args[i++];
            return;
        }

        base.ReadArguments(args, ref i, ref success);
    }

    protected override void Validate(ref bool success)
    {
        base.Validate(ref success);

        if (Source is null)
        {
            Log.Error($"Source not specified");
            success = false;
        }

        if (Destination is null)
        {
            Log.Error($"Destination not specified");
            success = false;
        }
    }
}
