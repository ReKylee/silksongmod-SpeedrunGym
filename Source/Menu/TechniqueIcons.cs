using System;
using System.Collections.Generic;
using Silksong.AssetHelper.Core;
using Silksong.AssetHelper.ManagedAssets;
using SpeedrunGym.Coaching;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Source.Menu;

internal sealed class TechniqueIcons : IDisposable {
    // The pickup illustrations live in the prompts atlas. The inventory contains different symbols.
    private readonly ManagedAssetBundle prompts = new("atlases_assets_assets/sprites/_atlases/prompts.spriteatlas");
    private readonly Dictionary<string, Sprite?> sprites = new(StringComparer.Ordinal);
    private SpriteAtlas? atlas;
    private bool disposed;

    internal void Load(Action refresh) {
        if (disposed || prompts.HasBeenLoaded || !AddressablesData.IsAddressablesLoaded) return;
        try {
            var handle = prompts.Load();
            handle.Completed += LoadAtlas;
        } catch (Exception exception) {
            Log.Warning($"Could not request the ability illustrations. {exception.Message}");
        }

        void LoadAtlas(AsyncOperationHandle<IAssetBundleResource> result) {
            if (disposed) return;
            try {
                var bundle = result.Result?.GetAssetBundle();
                if (!bundle) throw new InvalidOperationException("Missing prompts bundle.");
                var names = bundle!.GetAllAssetNames();
                string? path = names.Length == 1 ? names[0] : Array.Find(names,
                    name => name.EndsWith("/prompts.spriteatlas", StringComparison.OrdinalIgnoreCase));
                if (path == null) throw new InvalidOperationException("Missing prompts atlas.");
                bundle.LoadAssetAsync<SpriteAtlas>(path).completed += ShowAtlas;
            } catch (Exception exception) {
                Log.Warning($"Could not read the prompts bundle. {exception.Message}");
                prompts.Unload();
            }
        }

        void ShowAtlas(AsyncOperation request) {
            if (disposed) return;
            atlas = ((AssetBundleRequest)request).asset as SpriteAtlas;
            if (atlas) refresh();
            else {
                Log.Warning("Could not load the ability illustrations.");
                prompts.Unload();
            }
        }
    }

    internal Sprite? Get(TechniqueDefinition technique) {
        try {
            if (technique.Group == "Sawtooth Circlet") return Tool("Brolly Spike");
            if (technique.Group == "Tools") return Tool("Flea Brew");
            if (technique.Group == "Silkspear" || technique.Id == "spear-direction") return Tool("Silk Spear");
            if (!atlas) return null;

            string name = technique.Id switch {
                "walljump" => "Wall_Jump_Prompt",
                "jump-repress" or "coyote-jump" => "Hornet_Double_Jump_Prompt",
                "down-dash-glide" => "prompt_hornet_umbrella",
                "silk-capacity" or "dash-bind" => "prompt_silkheart",
                "clawline-dash" or "clawline-combo" or "pogo-dash-through" => "prompt_hornet_needle_throw",
                "neutral-pogo" or "pogo-dash" or "pogo-dash-slash" or "needle-reset" => "prompt_nail_art",
                _ => "prompt_swiftstep",
            };
            if (sprites.TryGetValue(name, out var cached)) return cached;
            var sprite = atlas!.GetSprite(name);
            sprites.Add(name, sprite);
            if (!sprite) Log.Warning($"Missing ability illustration {name}.");
            return sprite;
        } catch (Exception exception) {
            Log.Warning($"Could not read the illustration for {technique.Name}. {exception.Message}");
            return null;
        }
    }

    private static Sprite? Tool(string name) {
        if (!ToolItemManager.UnsafeInstance) return null;
        var item = ToolItemManager.GetToolByName(name);
        if (!item) return null;
        return item is ToolItemSkill skill && skill.PromptSprite ? skill.PromptSprite : item.InventorySpriteBase;
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        // SpriteAtlas.GetSprite returns a clone. Tool sprites are borrowed from the game.
        foreach (var sprite in sprites.Values)
            if (sprite) Object.Destroy(sprite);
        sprites.Clear();
        prompts.Unload();
    }
}
