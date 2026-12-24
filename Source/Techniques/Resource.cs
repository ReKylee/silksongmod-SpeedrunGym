using System;
using System.Globalization;

namespace SpeedrunGym.Techniques;

internal enum Category { Movement, Combat, InputTiming }
internal enum ResourceKind { Guide, Clip, Video }

internal readonly struct Resource(ResourceKind kind, string title, string detail, string link) {
    internal ResourceKind Kind { get; } = kind;
    internal string Title { get; } = title;
    internal string Detail { get; } = detail;
    internal Uri Url { get; } = new(link);

    private const string Site = "https://silksong-megathread.fyi/";
    private static Resource Guide(string page, string section) =>
        new(ResourceKind.Guide, "Silksong Megathread", "", $"{Site}tech/{page}/#{section}");
    internal static Resource MovementGuide(string id) => Guide("movement", id);
    internal static Resource CombatGuide(string id) => Guide("combat", id);
    internal static Resource MovementClip(string title, string file, string detail = "") =>
        new(ResourceKind.Clip, title, detail, Site + "media/gifs/movement-tech/" + file);
    internal static Resource CombatClip(string title, string file, string detail = "") =>
        new(ResourceKind.Clip, title, detail, Site + "media/gifs/combat-tech/" + file);
    internal static Resource Video(int minutes, int seconds, string topic = "") =>
        new(ResourceKind.Video, "Taiga and CYV's Any% Guide", $"{topic}  {minutes}:{seconds:00}".TrimStart(),
            "https://youtu.be/yaNtCv7AsT4?t=" + (60 * minutes + seconds).ToString(CultureInfo.InvariantCulture));
}
