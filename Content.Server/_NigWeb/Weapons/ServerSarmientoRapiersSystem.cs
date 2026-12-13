// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Content.Server.Popups;
using Content.Shared._NigWeb.Weapons;
using Content.Shared.Damage;
using Content.Shared.GameTicking;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Timing;

namespace Content.Server._NigWeb.Weapons;

/// <summary>
/// Server authority for Sarmiento &amp; Centella: tracks Verdadera Destreza combo charges on hit, applies shock damage,
/// and decays charge when taking damage or idling out of combat.
/// </summary>
public sealed class ServerSarmientoRapiersSystem : EntitySystem
{
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly ItemToggleSystem _itemToggle = default!;
    [Dependency] private readonly SharedPointLightSystem _pointLight = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly TransformSystem _transform = default!;

    private readonly HashSet<EntityUid> _chargedRapiers = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SarmientoRapiersComponent, GotEquippedHandEvent>(OnGotEquippedHand);
        SubscribeLocalEvent<SarmientoRapiersComponent, GotUnequippedHandEvent>(OnGotUnequippedHand);
        SubscribeLocalEvent<SarmientoRapiersComponent, ComponentShutdown>(OnRapierShutdown);
        SubscribeLocalEvent<SarmientoRapiersComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<SarmientoWielderComponent, DamageChangedEvent>(OnWielderDamaged);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _chargedRapiers.Clear();
    }

    private void OnGotEquippedHand(Entity<SarmientoRapiersComponent> ent, ref GotEquippedHandEvent args)
    {
        EnsureComp<SarmientoWielderComponent>(args.User);
    }

    private void OnGotUnequippedHand(Entity<SarmientoRapiersComponent> ent, ref GotUnequippedHandEvent args)
    {
        SyncWielderMarker(args.User);
    }

    private void OnRapierShutdown(Entity<SarmientoRapiersComponent> ent, ref ComponentShutdown args)
    {
        _chargedRapiers.Remove(ent.Owner);
    }

    private void SyncWielderMarker(EntityUid user)
    {
        if (!Exists(user) || TerminatingOrDeleted(user))
            return;

        foreach (var held in _hands.EnumerateHeld(user))
        {
            if (HasComp<SarmientoRapiersComponent>(held))
                return;
        }

        RemComp<SarmientoWielderComponent>(user);
    }

    private void OnMeleeHit(Entity<SarmientoRapiersComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.HitEntities.Count == 0)
            return;

        var validHit = false;
        var currentTier = ent.Comp.VerdaderaTier;

        foreach (var target in args.HitEntities)
        {
            if (target == args.User || !Exists(target) || TerminatingOrDeleted(target))
                continue;

            if (HasComp<MobStateComponent>(target) || HasComp<DamageableComponent>(target))
                validHit = true;

            if (currentTier > 0 && HasComp<DamageableComponent>(target))
            {
                var shock = new DamageSpecifier();
                shock.DamageDict["Shock"] = ent.Comp.ShockDamagePerTier * currentTier;
                _damageable.TryChangeDamage(target, shock, true, origin: args.User);
            }
        }

        if (!validHit)
            return;

        ent.Comp.LastCombatHitTime = _timing.CurTime;
        AdjustStacks(ent, 1, args.User, announceTier: true);
    }

    private void OnWielderDamaged(Entity<SarmientoWielderComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.DamageDelta == null)
            return;

        var dmg = args.DamageDelta.GetTotal().Float();
        if (dmg <= 0.5f)
            return;

        var dropStacks = dmg >= 14f ? -6 : -3;
        var stillHolding = false;

        foreach (var held in _hands.EnumerateHeld(ent.Owner))
        {
            if (!TryComp<SarmientoRapiersComponent>(held, out var comp))
                continue;

            stillHolding = true;
            if (comp.VerdaderaStacks > 0)
                AdjustStacks((held, comp), dropStacks, ent.Owner, announceTier: true);
        }

        if (!stillHolding)
            RemComp<SarmientoWielderComponent>(ent.Owner);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_chargedRapiers.Count == 0)
            return;

        var now = _timing.CurTime;
        List<EntityUid>? toCheck = null;
        foreach (var uid in _chargedRapiers)
        {
            if (!Exists(uid) || TerminatingOrDeleted(uid))
            {
                toCheck ??= new List<EntityUid>();
                toCheck.Add(uid);
                continue;
            }

            if (TryComp<SarmientoRapiersComponent>(uid, out var comp) &&
                now - comp.LastCombatHitTime >= comp.ComboDecayDelay)
            {
                toCheck ??= new List<EntityUid>();
                toCheck.Add(uid);
            }
        }

        if (toCheck == null)
            return;

        foreach (var uid in toCheck)
        {
            if (!TryComp<SarmientoRapiersComponent>(uid, out var comp))
            {
                _chargedRapiers.Remove(uid);
                continue;
            }

            comp.LastCombatHitTime = now - TimeSpan.FromSeconds(Math.Max(1.0, comp.ComboDecayDelay.TotalSeconds - 2.5));
            AdjustStacks((uid, comp), -2, null, announceTier: false);
        }
    }

    private void AdjustStacks(Entity<SarmientoRapiersComponent> ent, int delta, EntityUid? wearer, bool announceTier)
    {
        var comp = ent.Comp;
        var oldStacks = comp.VerdaderaStacks;
        var oldTier = comp.VerdaderaTier;

        var newStacks = Math.Clamp(oldStacks + delta, 0, SarmientoRapiersComponent.MaxStacks);
        var newTier = SarmientoRapiersComponent.TierForStacks(newStacks);

        if (newStacks == oldStacks && newTier == oldTier)
            return;

        comp.VerdaderaStacks = newStacks;
        comp.VerdaderaTier = newTier;
        Dirty(ent.Owner, comp);

        if (newStacks > 0)
            _chargedRapiers.Add(ent.Owner);
        else
            _chargedRapiers.Remove(ent.Owner);

        if (newTier == oldTier)
            return;

        ApplyTierStats(ent, newTier);

        if (newTier > oldTier)
        {
            if (announceTier && wearer is { Valid: true } w)
                _popup.PopupEntity($"Verdadera Destreza: уровень {newTier}", w, w, PopupType.Small);

            var fxCoords = wearer is { Valid: true } wr ? _transform.GetMapCoordinates(wr) : _transform.GetMapCoordinates(ent.Owner);
            var fx = Spawn(comp.TierUpEffect, fxCoords);
            if (wearer is { Valid: true } parent)
                _transform.SetParent(fx, parent);

            var sfx = newTier switch
            {
                >= 3 => comp.Tier3Sound,
                2 => comp.Tier2Sound,
                _ => comp.Tier1Sound,
            };
            _audio.PlayPvs(sfx, ent.Owner, AudioParams.Default.WithVolume(-2f));
        }
        else
        {
            if (announceTier && wearer is { Valid: true } w)
            {
                var msg = newTier == 0
                    ? "Заряд Verdadera Destreza рассеялся!"
                    : $"Verdadera Destreza снижена до {newTier} уровня.";
                _popup.PopupEntity(msg, w, w, PopupType.SmallCaution);
            }

            if (announceTier)
                _audio.PlayPvs(comp.TierLoseSound, ent.Owner, AudioParams.Default.WithVolume(-3f));
        }
    }

    private void ApplyTierStats(Entity<SarmientoRapiersComponent> ent, int tier)
    {
        var comp = ent.Comp;
        var isLit = tier > 0;

        if (isLit)
            _itemToggle.TryActivate(ent.Owner, predicted: false);
        else
            _itemToggle.TryDeactivate(ent.Owner, predicted: false);

        if (TryComp<MeleeWeaponComponent>(ent.Owner, out var melee))
        {
            melee.AttackRate = comp.BaseAttackRate + tier * comp.AttackRatePerTier;
            melee.SwingSound = isLit ? comp.LightningSwingCollection : comp.NormalSwingCollection;
            melee.NoDamageSound = melee.SwingSound;
            melee.HitSound = isLit ? comp.LightningHitCollection : comp.NormalHitCollection;
            Dirty(ent.Owner, melee);
        }

        if (_pointLight.TryGetLight(ent.Owner, out var light))
        {
            _pointLight.SetEnabled(ent.Owner, isLit, light);
            _pointLight.SetRadius(ent.Owner, 1.2f + tier * 0.45f, light);
            _pointLight.SetEnergy(ent.Owner, 0.7f + tier * 0.45f, light);
        }
    }
}
