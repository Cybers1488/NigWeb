// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Shared._NigWeb.Weapons;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Input;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Input.Binding;
using Robust.Shared.Timing;

namespace Content.Client._NigWeb.Weapons;

/// <summary>
/// Binds Mea Culpa client hotkeys:
/// M for the charged crescent wave special attack (aimed toward the cursor),
/// and O for summoning a Cherub to retrieve a lost bound Mea Culpa.
/// </summary>
public sealed class ClientMeaCulpaSystem : EntitySystem
{
    [Dependency] private readonly IEyeManager _eye = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IInputManager _input = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.MeaCulpaSpecialAttack, InputCmdHandler.FromDelegate(HandleSpecialKey, handle: false))
            .Bind(ContentKeyFunctions.MeaCulpaRecall, InputCmdHandler.FromDelegate(HandleRecallKey, handle: false))
            .Register<ClientMeaCulpaSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<ClientMeaCulpaSystem>();
    }

    private void HandleSpecialKey(Robust.Shared.Player.ICommonSession? session)
    {
        if (!_timing.IsFirstTimePredicted)
            return;

        if (_player.LocalEntity is not { Valid: true } localEnt)
            return;

        var holdingSword = false;
        foreach (var held in _hands.EnumerateHeld(localEnt))
        {
            if (HasComp<MeaCulpaComponent>(held))
            {
                holdingSword = true;
                break;
            }
        }

        if (!holdingSword)
            return;

        var dir = GetAimDirection(localEnt);
        RaiseNetworkEvent(new MeaCulpaSpecialRequestEvent(dir));
    }

    private void HandleRecallKey(Robust.Shared.Player.ICommonSession? session)
    {
        if (!_timing.IsFirstTimePredicted)
            return;

        if (_player.LocalEntity is not { Valid: true } localEnt || !HasComp<MeaCulpaOwnerComponent>(localEnt))
            return;

        RaiseNetworkEvent(new MeaCulpaRecallRequestEvent());
    }

    private Vector2 GetAimDirection(EntityUid localEnt)
    {
        var userPos = _transform.GetMapCoordinates(localEnt).Position;
        var mouseMap = _eye.PixelToMap(_input.MouseScreenPosition);
        var diff = mouseMap.Position - userPos;
        if (diff.LengthSquared() > 0.001f)
            return Vector2.Normalize(diff);

        return Transform(localEnt).LocalRotation.ToWorldVec();
    }
}
