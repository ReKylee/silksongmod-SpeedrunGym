using System;
using System.Globalization;

namespace SpeedrunGym.Techniques;

internal enum ResourceKind { Guide, Clip, Video }

internal sealed record Resource(ResourceKind Kind, string Title, string Detail, Uri Url) {
    private static readonly Uri GuideSite = new("https://silksong-megathread.fyi/");

    internal static Resource MovementGuide(string section) => Guide("movement", section);
    internal static Resource CombatGuide(string section) => Guide("combat", section);

    internal static Resource MovementClip(string title, string file, string detail = "") =>
        Clip("movement", title, file, detail);
    internal static Resource CombatClip(string title, string file, string detail = "") =>
        Clip("combat", title, file, detail);

    private static Resource Guide(string topic, string section) =>
        new(ResourceKind.Guide, "Silksong Megathread", "", new Uri(GuideSite, $"tech/{topic}/#{section}"));

    private static Resource Clip(string topic, string title, string file, string detail) =>
        new(ResourceKind.Clip, title, detail, new Uri(GuideSite, $"media/gifs/{topic}-tech/{file}"));

    internal static Resource Video(int minutes, int seconds, string topic = "") {
        var start = (60 * minutes + seconds).ToString(CultureInfo.InvariantCulture);
        return new Resource(ResourceKind.Video, "Taiga and CYV's Any% Guide",
            $"{topic}  {minutes}:{seconds:00}".TrimStart(), new Uri($"https://youtu.be/yaNtCv7AsT4?t={start}"));
    }
}
