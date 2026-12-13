// SPDX-License-Identifier: MIT

using Content.Shared.Actions;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Timing;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Network;

namespace Content.Shared._NigWeb.Weapons;

/// <summary>
/// Handles Ruego Al Alba flame mode toggling via hotkey, hotbar action, or in-hand activation,
/// updating melee slash animation prototypes and triggering an ignition burst on activation.
/// </summary>
public sealed class RuegoBladeSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly ItemToggleSystem _itemToggle = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly UseDelaySystem _useDelay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RuegoBladeComponent, GetItemActionsEvent>(OnGetItemActions);
        SubscribeLocalEvent<RuegoBladeComponent, RuegoToggleFireActionEvent>(OnToggleFireAction);
        SubscribeLocalEvent<RuegoBladeComponent, ItemToggleActivateAttemptEvent>(OnActivateAttempt);
        SubscribeLocalEvent<RuegoBladeComponent, ItemToggleDeactivateAttemptEvent>(OnDeactivateAttempt);
        SubscribeLocalEvent<RuegoBladeComponent, ItemToggledEvent>(OnItemToggled);
        SubscribeNetworkEvent<RuegoToggleFireRequestEvent>(OnToggleHotkeyRequest);
    }

    private void OnGetItemActions(Entity<RuegoBladeComponent> ent, ref GetItemActionsEvent args)
    {
        if (args.InHands)
            args.AddAction(ref ent.Comp.ToggleFireActionEntity, ent.Comp.ToggleFireAction);
    }

    private void OnActivateAttempt(Entity<RuegoBladeComponent> ent, ref ItemToggleActivateAttemptEvent args)
    {
        if (_useDelay.IsDelayed(ent.Owner))
        {
            args.Cancelled = true;
            args.Silent = true;
        }
    }

    private void OnDeactivateAttempt(Entity<RuegoBladeComponent> ent, ref ItemToggleDeactivateAttemptEvent args)
    {
        if (_useDelay.IsDelayed(ent.Owner))
        {
            args.Cancelled = true;
            args.Silent = true;
        }
    }

    private void OnToggleFireAction(Entity<RuegoBladeComponent> ent, ref RuegoToggleFireActionEvent args)
    {
        if (args.Handled)
            return;

        if (_itemToggle.Toggle(ent.Owner, args.Performer))
            args.Handled = true;
    }

    private void OnToggleHotkeyRequest(RuegoToggleFireRequestEvent ev, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { Valid: true } user || !Exists(user))
            return;

        if (!TryFindHeldRuego(user, out var bladeUid))
            return;

        _itemToggle.Toggle(bladeUid, user, predicted: false);
    }

    private void OnItemToggled(Entity<RuegoBladeComponent> ent, ref ItemToggledEvent args)
    {
        if (TryComp<UseDelayComponent>(ent.Owner, out var delay))
            _useDelay.TryResetDelay((ent.Owner, delay));

        if (TryComp<MeleeWeaponComponent>(ent.Owner, out var melee))
        {
            var anim = args.Activated ? ent.Comp.FireAnimation : ent.Comp.NormalAnimation;
            var wide = args.Activated ? ent.Comp.FireWideAnimation : ent.Comp.NormalWideAnimation;
            melee.Animation = anim;
            melee.MissAnimation = anim;
            melee.WideAnimation = wide;
            Dirty(ent.Owner, melee);
        }

        if (ent.Comp.ToggleFireActionEntity is { } actionEnt)
            _actions.SetToggled(actionEnt, args.Activated);

        if (!args.Activated || !_net.IsServer)
            return;

        var anchor = args.User is { Valid: true } u && Exists(u) ? u : ent.Owner;
        var fx = Spawn(ent.Comp.IgniteEffect, _transform.GetMapCoordinates(anchor));
        if (anchor == args.User)
            _transform.SetParent(fx, anchor);
    }

    private bool TryFindHeldRuego(EntityUid user, out EntityUid bladeUid)
    {
        if (_hands.TryGetActiveItem(user, out var active) && HasComp<RuegoBladeComponent>(active.Value))
        {
            bladeUid = active.Value;
            return true;
        }

        foreach (var held in _hands.EnumerateHeld(user))
        {
            if (HasComp<RuegoBladeComponent>(held))
            {
                bladeUid = held;
                return true;
            }
        }

        bladeUid = EntityUid.Invalid;
        return false;
    }
}
