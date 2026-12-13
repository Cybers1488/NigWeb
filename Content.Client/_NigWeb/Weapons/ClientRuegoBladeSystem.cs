// SPDX-License-Identifier: MIT

using Content.Shared._NigWeb.Weapons;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Input;
using Robust.Client.Player;
using Robust.Shared.Input.Binding;
using Robust.Shared.Timing;

namespace Content.Client._NigWeb.Weapons;

/// <summary>
/// Binds the dedicated Ruego Al Alba flame toggle hotkey (N) on the client
/// and dispatches a toggle request when the player is holding Ruego Al Alba.
/// </summary>
public sealed class ClientRuegoBladeSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.RuegoToggleFire, InputCmdHandler.FromDelegate(HandleToggleKey, handle: false))
            .Register<ClientRuegoBladeSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<ClientRuegoBladeSystem>();
    }

    private void HandleToggleKey(Robust.Shared.Player.ICommonSession? session)
    {
        if (!_timing.IsFirstTimePredicted)
            return;

        if (_player.LocalEntity is not { Valid: true } localEnt)
            return;

        var holdingRuego = false;
        foreach (var held in _hands.EnumerateHeld(localEnt))
        {
            if (HasComp<RuegoBladeComponent>(held))
            {
                holdingRuego = true;
                break;
            }
        }

        if (!holdingRuego)
            return;

        RaiseNetworkEvent(new RuegoToggleFireRequestEvent());
    }
}
