// SPDX-License-Identifier: MIT

using System;
using Content.Shared.Actions;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;

namespace Content.Shared._NigWeb.Weapons;

/// <summary>
/// Handles deterministic prediction-safe randomization across Mea Culpa's light and heavy strike pools
/// and exposes the wielded special attack action.
/// </summary>
public sealed class MeaCulpaSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MeaCulpaComponent, AttemptMeleeEvent>(OnAttemptMelee);
        SubscribeLocalEvent<MeaCulpaComponent, GetItemActionsEvent>(OnGetItemActions);
    }

    private void OnGetItemActions(Entity<MeaCulpaComponent> ent, ref GetItemActionsEvent args)
    {
        if (args.InHands)
            args.AddAction(ref ent.Comp.SpecialActionEntity, ent.Comp.SpecialAction);
    }

    private void OnAttemptMelee(Entity<MeaCulpaComponent> ent, ref AttemptMeleeEvent args)
    {
        if (!TryComp<MeleeWeaponComponent>(ent.Owner, out var melee))
            return;

        // NextAttack was just advanced cleanly by SharedMeleeWeaponSystem right before AttemptMeleeEvent,
        // so hashing it chooses the exact same randomized strike on both client prediction and server.
        var hash = unchecked((uint)HashCode.Combine(ent.Owner.Id, melee.NextAttack.Ticks));

        if (args.IsHeavyAttack)
        {
            if (ent.Comp.WideAnimations.Count > 0)
            {
                var idx = (int)(hash % (uint)ent.Comp.WideAnimations.Count);
                melee.WideAnimation = ent.Comp.WideAnimations[idx];
                Dirty(ent.Owner, melee);
            }
        }
        else if (ent.Comp.LightAnimations.Count > 0)
        {
            var idx = (int)(hash % (uint)ent.Comp.LightAnimations.Count);
            var anim = ent.Comp.LightAnimations[idx];
            melee.Animation = anim;
            melee.MissAnimation = anim;
            Dirty(ent.Owner, melee);
        }
    }
}
