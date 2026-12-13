// SPDX-License-Identifier: MIT

using Content.Server.Atmos.EntitySystems;
using Content.Shared._NigWeb.Weapons;
using Content.Shared.Atmos.Components;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Weapons.Melee.Events;

namespace Content.Server._NigWeb.Weapons;

/// <summary>
/// Applies moderate server-side fire stacks and ignition when hitting targets with an ignited Ruego Al Alba.
/// </summary>
public sealed class ServerRuegoBladeSystem : EntitySystem
{
    [Dependency] private readonly FlammableSystem _flammable = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RuegoBladeComponent, MeleeHitEvent>(OnMeleeHit);
    }

    private void OnMeleeHit(Entity<RuegoBladeComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.HitEntities.Count == 0 || ent.Comp.IgniteFireStacks <= 0f)
            return;

        if (!TryComp<ItemToggleComponent>(ent.Owner, out var toggle) || !toggle.Activated)
            return;

        foreach (var target in args.HitEntities)
        {
            if (!TryComp<FlammableComponent>(target, out var flammable))
                continue;

            _flammable.AdjustFireStacks(target, ent.Comp.IgniteFireStacks, flammable);
            _flammable.Ignite(target, args.Weapon, flammable, args.User);
        }
    }
}
