namespace SpeedrunGym.Practice;

internal sealed class TechniqueIcon(string name, bool tool = false) {
    internal string Name => name;
    internal bool IsTool => tool;

    internal static readonly TechniqueIcon SwiftStep = new("prompt_swiftstep");
    internal static readonly TechniqueIcon Needle = new("prompt_nail_art");
    internal static readonly TechniqueIcon Clawline = new("prompt_hornet_needle_throw");
    internal static readonly TechniqueIcon SilkHeart = new("prompt_silkheart");
    internal static readonly TechniqueIcon WallJump = new("Wall_Jump_Prompt");
    internal static readonly TechniqueIcon DoubleJump = new("Hornet_Double_Jump_Prompt");
    internal static readonly TechniqueIcon Cloak = new("prompt_hornet_umbrella");
    internal static readonly TechniqueIcon FleaBrew = new("Flea Brew", tool: true);
}
