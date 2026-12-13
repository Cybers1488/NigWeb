// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;

namespace Content.Shared._NigWeb.Weapons;

/// <summary>
/// Handles deterministic prediction-safe animation selection for Sarmiento &amp; Centella across normal steel strikes
/// and Verdadera Destreza lightning tiers (1..3).
/// </summary>
public sealed class SarmientoRapiersSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SarmientoRapiersComponent, AttemptMeleeEvent>(OnAttemptMelee);
    }

    private void OnAttemptMelee(Entity<SarmientoRapiersComponent> ent, ref AttemptMeleeEvent args)
    {
        if (!TryComp<MeleeWeaponComponent>(ent.Owner, out var melee))
            return;

        // Deterministic hash keyed on entity ID + NextAttack timestamp so client prediction matches server exactly.
        var hash = unchecked((uint)HashCode.Combine(ent.Owner.Id, melee.NextAttack.Ticks));
        var (lightPool, widePool) = GetPoolsForTier(ent.Comp);

        if (args.IsHeavyAttack)
        {
            if (widePool.Count > 0)
            {
                melee.WideAnimation = widePool[(int)(hash % (uint)widePool.Count)];
                Dirty(ent.Owner, melee);
            }
        }
        else if (lightPool.Count > 0)
        {
            var anim = lightPool[(int)(hash % (uint)lightPool.Count)];
            melee.Animation = anim;
            melee.MissAnimation = anim;
            Dirty(ent.Owner, melee);
        }
    }

    private static (List<EntProtoId> Light, List<EntProtoId> Wide) GetPoolsForTier(SarmientoRapiersComponent comp)
    {
        return comp.VerdaderaTier switch
        {
            >= 3 => (comp.Tier3LightAnimations, comp.Tier3WideAnimations),
            2 => (comp.Tier2LightAnimations, comp.Tier2WideAnimations),
            1 => (comp.Tier1LightAnimations, comp.Tier1WideAnimations),
            _ => (comp.Tier0LightAnimations, comp.Tier0WideAnimations),
        };
    }
}
