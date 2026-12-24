using System;
using System.Collections.Generic;
using Silksong.AssetHelper.Core;
using Silksong.AssetHelper.ManagedAssets;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.U2D;
using SpeedrunGym.Game;
using SpeedrunGym.Practice;
using Object = UnityEngine.Object;

namespace SpeedrunGym.UI.Journal;

internal sealed class Illustrations(JournalArt art) : IDisposable {
    private readonly ManagedAssetBundle bundle = new("atlases_assets_assets/sprites/_atlases/prompts.spriteatlas");
    private readonly Dictionary<string, Sprite?> clones = new(StringComparer.Ordinal);
    private SpriteAtlas? atlas;
    private Action? redraw;
    private bool disposed;

    internal Sprite Get(TechniqueIcon? illustration) {
        if (illustration == null) return art[Motif.Wings];
        string name = illustration.Name;
        try {
            if (illustration.IsTool) {
                var tool = ToolItemManager.UnsafeInstance ? ToolItemManager.GetToolByName(name) : null;
                if (tool is ToolItemSkill ability && ability.PromptSprite) return ability.PromptSprite;
                if (tool && tool!.InventorySpriteBase) return tool.InventorySpriteBase;
            } else if (atlas) {
                if (!clones.TryGetValue(name, out var icon)) clones.Add(name, icon = atlas!.GetSprite(name));
                if (icon) return icon!;
            }
        } catch (Exception error) {
            Log.Warning($"Could not read {name}. {error.Message}");
        }
        return art[Motif.Wings];
    }

    internal void Request(Action refresh) {
        if (disposed || bundle.HasBeenLoaded || !AddressablesData.IsAddressablesLoaded) return;
        try {
            redraw = refresh;
            var operation = bundle.Load();
            operation.Completed += Read;
        } catch (Exception error) {
            Fail(error.Message);
        }
    }

    private void Read(AsyncOperationHandle<IAssetBundleResource> result) {
        if (disposed) return;
        try {
            var assets = result.Result?.GetAssetBundle();
            if (!assets) {
                Fail("Bundle missing");
                return;
            }
            assets!.LoadAssetAsync<SpriteAtlas>("Assets/Sprites/_Atlases/Prompts.spriteatlas").completed += Ready;
        } catch (Exception error) {
            Fail(error.Message);
        }
    }

    private void Ready(AsyncOperation operation) {
        if (disposed) return;
        atlas = ((AssetBundleRequest)operation).asset as SpriteAtlas;
        if (!atlas) {
            Fail("Atlas unavailable");
            return;
        }
        redraw?.Invoke();
        redraw = null;
    }

    private void Fail(string reason) {
        Log.Warning($"Could not load ability illustrations. {reason}");
        redraw = null;
        bundle.Unload();
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        redraw = null;
        // GetSprite returns a copy. The native tool sprites stay with the game.
        foreach (var sprite in clones.Values)
            if (sprite) Object.Destroy(sprite);
        clones.Clear();
        bundle.Unload();
    }
}
