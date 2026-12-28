using Mogmail.Localization;

namespace Mogmail.Models;

public sealed record RunLabel(string Key, RunLabel? Arg = null, bool Fixed = false)
{
    public static readonly RunLabel Empty = new("", Fixed: true);

    public string Text() => Fixed ? Key : Arg == null ? Loc.Text(Key) : Loc.Format(Key, Arg.Text());

    public string GameText() => Fixed ? Key : Arg == null ? Loc.GameText(Key) : Loc.GameFormat(Key, Arg.GameText());

    public string Invariant() => Fixed ? Key : Arg == null ? Loc.Invariant(Key) : Loc.Invariant(Key, Arg.Invariant());
}
