namespace Mogmail.Common;

public static class Changelog
{
    public const int Revision = 1;

    public readonly record struct Version(string Label, string Date, string[] Lines);

    public static readonly Version[] Versions =
    {
        new("1.4.0.0", "2026-12-28",
        [
            "Support for Simplified Chinese. Set it in Settings > General > Language.",
            "Long tooltips now wrap.",
            "The Archive window resets its size and place once.",
            "Looking for help! I need the first line of a store gift letter in Chinese, Korean, German, or French, for gift echo.",
            "Found a translation error? Report it with the bug icon in the settings title bar, or message me on Discord.",
        ]),
        new("1.3.1.0", "2026-12-24",
        [
            "Credits page changes.",
            "Report an issue moved to the settings title bar.",
            "The toolbar now hides while you read a letter, unless Mogmail is running.",
        ]),
        new("1.3.0.0", "2026-11-16",
        [
            "Info button in the settings title bar. Opens Changelog, Logs, and Credits.",
            "Support for the new Wrapped Gift item.",
        ]),
        new("1.2.6.0", "2026-08-22",
        [
            "Auto Pop now confirms its own dialog.",
        ]),
        new("1.2.5.0", "2026-08-03",
        [
            "Toolbar tooltips work again.",
        ]),
        new("1.2.4.0", "2026-07-28",
        [
            "Updated for FFXIV 7.55.",
        ]),
        new("1.2.3.0", "2026-07-26",
        [
            "Removed the repo migrator.",
        ]),
        new("1.2.2.0", "2026-07-07",
        [
            "Toolbar no longer covers an open letter.",
            "Donation link moved to Patreon.",
        ]),
        new("1.2.1.0", "2026-06-04",
        [
            "New repo migrator.",
        ]),
        new("1.2.0.0", "2026-05-31",
        [
            "Smarter pop and rejection backoff.",
            "The archive is now thread-safe, and Mogmail unloads cleanly.",
        ]),
        new("1.1.0.0", "2026-05-27",
        [
            "Archive: per-character letter log with search, filter, and export.",
            "Gift sender info echoed on Take for Purchase and Reward letters.",
            "The System delete scope no longer matches zero letters.",
        ]),
        new("1.0.1.0", "2026-05-26",
        [
            "New icon and punchline.",
            "Dropped the diagnostic toggle.",
        ]),
        new("1.0.0.0", "2026-05-24",
        [
            "First release.",
        ]),
    };
}
