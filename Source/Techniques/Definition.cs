using System;
using System.Collections.Generic;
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

internal sealed class Definition {
    internal Technique Key { get; }
    internal string Id { get; }
    internal string Name { get; }
    internal string ShortName { get; }
    internal string Icon { get; }
    internal Category Category { get; }
    internal string Group { get; }
    internal string Description { get; }
    internal string Target { get; }
    internal string SearchText { get; }
    internal float? DefaultMarginMs { get; }
    internal float? DefaultLandingMarginMs { get; }
    internal IReadOnlyList<Resource> Resources { get; }
    internal IReadOnlyList<Sequence> Inputs { get; }

    internal Definition(Technique key, string id, string shortName, Category category, string group, string icon,
        (string Label, Group[] Groups)[] variations, string description, string target, float? marginMs = null,
        float? landingMarginMs = null, string? name = null, string? aliases = null, params Resource[] resources) {
        Key = key;
        Id = id;
        ShortName = shortName;
        Name = name ?? shortName;
        Group = group;
        Category = category;
        Icon = icon;
        Description = description;
        Target = target;
        SearchText = $"{Name} {shortName} {aliases} {group} {description}";
        DefaultMarginMs = marginMs;
        DefaultLandingMarginMs = landingMarginMs;
        Resources = Array.AsReadOnly(resources);
        var lines = new Sequence[variations.Length];
        for (int i = 0; i < lines.Length; i++)
            lines[i] = new Sequence(this, i, variations[i].Label, variations[i].Groups);
        Inputs = Array.AsReadOnly(lines);
    }
}
