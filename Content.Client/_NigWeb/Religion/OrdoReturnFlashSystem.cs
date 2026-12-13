// SPDX-License-Identifier: MIT

using Content.Shared._NigWeb.Religion;
using Content.Shared.GameTicking;
using Content.Shared.Input;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Input.Binding;
using Robust.Shared.Timing;

namespace Content.Client._NigWeb.Religion;

/// <summary>
/// Handles the Ordo Return to Altar hotkey (J), plays the prayer-blue screen flash overlay,
/// and hides the character sprite while the spectral prayer animation plays.
/// </summary>
public sealed class OrdoReturnFlashSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IOverlayManager _overlayMan = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly SpriteSystem _sprite = default!;

    private EntityQuery<SpriteComponent> _spriteQuery;
    private OrdoReturnFlashOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        _spriteQuery = GetEntityQuery<SpriteComponent>();

        _overlay = new OrdoReturnFlashOverlay();
        if (!_overlayMan.HasOverlay<OrdoReturnFlashOverlay>())
            _overlayMan.AddOverlay(_overlay);

        SubscribeNetworkEvent<OrdoReturnBlueFlashEvent>(OnBlueFlash);
        SubscribeNetworkEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        SubscribeLocalEvent<OrdoReturnHiddenComponent, ComponentStartup>(OnHiddenStartup);
        SubscribeLocalEvent<OrdoReturnHiddenComponent, ComponentShutdown>(OnHiddenShutdown);

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.OrdoReturnToAltar, InputCmdHandler.FromDelegate(HandleReturnKey, handle: false))
            .Register<OrdoReturnFlashSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();

        CommandBinds.Unregister<OrdoReturnFlashSystem>();

        if (_overlayMan.HasOverlay<OrdoReturnFlashOverlay>())
            _overlayMan.RemoveOverlay(_overlay);
    }

    private void OnHiddenStartup(Entity<OrdoReturnHiddenComponent> ent, ref ComponentStartup args)
    {
        if (!_spriteQuery.TryComp(ent, out var sprite))
            return;

        ent.Comp.WasVisible = sprite.Visible;
        _sprite.SetVisible((ent.Owner, sprite), false);
    }

    private void OnHiddenShutdown(Entity<OrdoReturnHiddenComponent> ent, ref ComponentShutdown args)
    {
        if (_spriteQuery.TryComp(ent, out var sprite))
            _sprite.SetVisible((ent.Owner, sprite), ent.Comp.WasVisible);
    }

    private void HandleReturnKey(Robust.Shared.Player.ICommonSession? session)
    {
        if (!_timing.IsFirstTimePredicted)
            return;

        if (_player.LocalEntity is not { Valid: true } localEnt || !HasComp<LadyFaithfulComponent>(localEnt))
            return;

        RaiseNetworkEvent(new OrdoReturnToAltarRequestEvent());
    }

    private void OnBlueFlash(OrdoReturnBlueFlashEvent ev)
    {
        _overlay.Trigger(ev.Duration);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _overlay.Reset();
    }
}
