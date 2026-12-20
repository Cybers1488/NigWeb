// SPDX-License-Identifier: MIT

using System.Linq;
using Content.Shared._NigWeb.Enemies.BlindChild;
using Robust.Client.GameObjects;

namespace Content.Client._NigWeb.Enemies.BlindChild;

/// <summary>
/// Client visualizer for the Blindfolded Child monument statue (Blasphemous Exposito).
/// Switches the foreground child layer state on DamageStateVisualLayers.Base while keeping the
/// background Wicker Mother statue stationary at full 1:1 scale.
/// </summary>
public sealed class ClientBlindChildSystem : VisualizerSystem<BlindChildComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, BlindChildComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        if (!AppearanceSystem.TryGetData<BlindChildState>(uid, BlindChildVisuals.State, out var state, args.Component))
            state = component.State;

        var targetState = state switch
        {
            BlindChildState.Idle => "idle",
            BlindChildState.Blessing => "cast",
            BlindChildState.CastAnticipation => "cast",
            BlindChildState.Wailing => "wail",
            BlindChildState.Recovery => "idle",
            BlindChildState.Dying => "death",
            BlindChildState.Dead => "dead",
            _ => "idle",
        };

        var layers = args.Sprite.AllLayers.ToList();
        var childLayerIdx = layers.Count > 1 ? 1 : 0;
        if (layers.Count > childLayerIdx && args.Sprite.LayerGetState(childLayerIdx) != targetState)
            args.Sprite.LayerSetState(childLayerIdx, targetState);
    }
}
