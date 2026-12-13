// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Numerics;
using Content.Server.Actions;
using Content.Server.Popups;
using Content.Shared._NigWeb.Weapons;
using Content.Shared.GameTicking;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server._NigWeb.Weapons;

/// <summary>
/// Manages Mea Culpa first-wielder binding, the directional charged wave special attack (hotkey M),
/// and the animated Cherub recall sequence (hotkey O) when the sword is lost.
/// </summary>
public sealed class ServerMeaCulpaSystem : EntitySystem
{
    [Dependency] private readonly ActionsSystem _actions = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedGunSystem _gun = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedMeleeWeaponSystem _melee = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly TransformSystem _transform = default!;

    private const float CherubHandoffDelay = 0.78f;

    private sealed class PendingRecall
    {
        public EntityUid Owner;
        public EntityUid Sword;
        public float Elapsed;
    }

    private readonly List<PendingRecall> _recalls = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MeaCulpaComponent, GotEquippedHandEvent>(OnGotEquippedHand);
        SubscribeLocalEvent<MeaCulpaComponent, MeaCulpaSpecialActionEvent>(OnSpecialAction);
        SubscribeLocalEvent<MeaCulpaOwnerComponent, MeaCulpaRecallActionEvent>(OnRecallAction);
        SubscribeLocalEvent<MeaCulpaOwnerComponent, ComponentShutdown>(OnOwnerShutdown);

        SubscribeNetworkEvent<MeaCulpaSpecialRequestEvent>(OnSpecialHotkey);
        SubscribeNetworkEvent<MeaCulpaRecallRequestEvent>(OnRecallHotkey);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _recalls.Clear();
    }

    private void OnOwnerShutdown(Entity<MeaCulpaOwnerComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.RecallActionEntity is { } actionEnt)
        {
            _actions.RemoveAction(ent.Owner, actionEnt);
            ent.Comp.RecallActionEntity = null;
        }
    }

    private void OnGotEquippedHand(Entity<MeaCulpaComponent> ent, ref GotEquippedHandEvent args)
    {
        if (ent.Comp.BoundOwner != null || !Exists(args.User) || TerminatingOrDeleted(args.User))
            return;

        ent.Comp.BoundOwner = args.User;
        Dirty(ent.Owner, ent.Comp);

        var owner = EnsureComp<MeaCulpaOwnerComponent>(args.User);
        owner.BoundSword = ent.Owner;
        _actions.AddAction(args.User, ref owner.RecallActionEntity, ent.Comp.RecallAction);
        Dirty(args.User, owner);

        var bindFx = Spawn(ent.Comp.BindEffect, _transform.GetMapCoordinates(args.User));
        _transform.SetParent(bindFx, args.User);
        _audio.PlayPvs(ent.Comp.BindSound, args.User, AudioParams.Default.WithVolume(-1f));
        _popup.PopupEntity("Mea Culpa признала вас своим первым носителем. (M — карающий удар, O — зов херувима)", args.User, args.User, PopupType.Medium);
    }

    private void OnSpecialAction(Entity<MeaCulpaComponent> ent, ref MeaCulpaSpecialActionEvent args)
    {
        if (args.Handled)
            return;

        var dir = Transform(args.Performer).LocalRotation.ToWorldVec();
        if (TryPerformSpecialAttack(args.Performer, ent, dir))
            args.Handled = true;
    }

    private void OnSpecialHotkey(MeaCulpaSpecialRequestEvent ev, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { Valid: true } user || !Exists(user))
            return;

        if (!TryFindHeldMeaCulpa(user, out var blade))
            return;

        TryPerformSpecialAttack(user, blade, ev.Direction);
    }

    private void OnRecallAction(Entity<MeaCulpaOwnerComponent> ent, ref MeaCulpaRecallActionEvent args)
    {
        if (args.Handled)
            return;

        if (TryStartCherubRecall(ent.Owner, ent.Comp))
            args.Handled = true;
    }

    private void OnRecallHotkey(MeaCulpaRecallRequestEvent ev, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { Valid: true } user || !Exists(user))
            return;

        if (!TryComp<MeaCulpaOwnerComponent>(user, out var owner))
            return;

        TryStartCherubRecall(user, owner);
    }

    public bool TryPerformSpecialAttack(EntityUid user, Entity<MeaCulpaComponent> blade, Vector2 rawDir)
    {
        if (!Exists(user) || TerminatingOrDeleted(user))
            return false;

        if (TryComp<MobStateComponent>(user, out var mobState) && mobState.CurrentState != MobState.Alive)
            return false;

        var now = _timing.CurTime;
        if (now < blade.Comp.NextSpecialTime)
        {
            var rem = Math.Ceiling((blade.Comp.NextSpecialTime - now).TotalSeconds);
            _popup.PopupEntity($"Клинок ещё не накопил силу ({rem:0} с).", user, user, PopupType.SmallCaution);
            return false;
        }

        var dir = rawDir;
        if (!float.IsFinite(dir.X) || !float.IsFinite(dir.Y) || dir.LengthSquared() < 0.0001f)
            dir = Transform(user).LocalRotation.ToWorldVec();
        else
            dir = Vector2.Normalize(dir);

        blade.Comp.NextSpecialTime = now + blade.Comp.SpecialCooldown;
        if (blade.Comp.SpecialActionEntity is { } spAct)
            _actions.StartUseDelay(spAct);

        var userXform = Transform(user);
        var mapCoords = _transform.GetMapCoordinates(user, userXform);
        var invMatrix = _transform.GetInvWorldMatrix(userXform);
        var targetWorld = mapCoords.Position + dir * 1.6f;
        var localPos = userXform.LocalRotation.RotateVec(Vector2.Transform(targetWorld, invMatrix));

        _melee.DoLunge(user, blade.Owner, Angle.FromDegrees(65), localPos, blade.Comp.SpecialAttackAnimation, Angle.Zero, false, predicted: false);

        var spawnCoords = mapCoords.Offset(dir * 0.4f);
        var proj = Spawn(blade.Comp.SpecialProjectile, spawnCoords);
        _gun.ShootProjectile(proj, dir, Vector2.Zero, user, blade.Owner, speed: 10.5f);

        _audio.PlayPvs(blade.Comp.SpecialCastSound, user, AudioParams.Default.WithVolume(-1.5f));
        return true;
    }

    public bool TryStartCherubRecall(EntityUid user, MeaCulpaOwnerComponent owner)
    {
        if (!Exists(user) || TerminatingOrDeleted(user))
            return false;

        if (TryComp<MobStateComponent>(user, out var mobState) && mobState.CurrentState != MobState.Alive)
        {
            _popup.PopupEntity("Вы не можете призвать херувима в этом состоянии.", user, user, PopupType.SmallCaution);
            return false;
        }

        var sword = owner.BoundSword;
        if (!Exists(sword) || TerminatingOrDeleted(sword) || !TryComp<MeaCulpaComponent>(sword, out var blade))
        {
            _popup.PopupEntity("Mea Culpa утрачена безвозвратно.", user, user, PopupType.MediumCaution);
            return false;
        }

        if (_hands.IsHolding(user, sword))
        {
            _popup.PopupEntity("Mea Culpa уже у вас в руках.", user, user, PopupType.Small);
            return false;
        }

        for (var i = 0; i < _recalls.Count; i++)
        {
            if (_recalls[i].Owner == user)
                return false;
        }

        var now = _timing.CurTime;
        if (now < owner.NextRecallTime)
        {
            var rem = Math.Ceiling((owner.NextRecallTime - now).TotalSeconds);
            _popup.PopupEntity($"Херувим ещё не готов ({rem:0} с).", user, user, PopupType.SmallCaution);
            return false;
        }

        owner.NextRecallTime = now + blade.RecallCooldown;
        if (owner.RecallActionEntity is { } recAct)
            _actions.StartUseDelay(recAct);

        // Disappear burst where the sword was lost (even if inside someone's bag or hand)
        var oldCoords = _transform.GetMapCoordinates(sword);
        var tpFx = Spawn(blade.TeleportOutEffect, oldCoords);
        _audio.PlayPvs(blade.TeleportOutSound, tpFx, AudioParams.Default.WithVolume(-2f));

        // Summon Cherub descending with Mea Culpa above the owner
        var cherubFx = Spawn(blade.CherubReturnEffect, _transform.GetMapCoordinates(user));
        _transform.SetParent(cherubFx, user);
        _audio.PlayPvs(blade.CherubRecallSound, user, AudioParams.Default.WithVolume(-1f));

        _recalls.Add(new PendingRecall
        {
            Owner = user,
            Sword = sword,
            Elapsed = 0f,
        });

        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        for (var i = _recalls.Count - 1; i >= 0; i--)
        {
            var rec = _recalls[i];
            rec.Elapsed += frameTime;
            if (rec.Elapsed < CherubHandoffDelay)
                continue;

            _recalls.RemoveAt(i);

            if (!Exists(rec.Owner) || TerminatingOrDeleted(rec.Owner) || !Exists(rec.Sword) || TerminatingOrDeleted(rec.Sword))
                continue;

            _container.TryRemoveFromContainer(rec.Sword, force: true);
            if (!_hands.TryPickupAnyHand(rec.Owner, rec.Sword, checkActionBlocker: false, animateUser: false, animate: false))
            {
                _transform.SetCoordinates(rec.Sword, Transform(rec.Owner).Coordinates);
                _popup.PopupEntity("Руки заняты — херувим положил Mea Culpa к вашим ногам.", rec.Owner, rec.Owner, PopupType.Small);
            }
            else
            {
                _popup.PopupEntity("Херувим вернул Mea Culpa в вашу руку.", rec.Owner, rec.Owner, PopupType.Small);
            }
        }
    }

    private bool TryFindHeldMeaCulpa(EntityUid user, out Entity<MeaCulpaComponent> blade)
    {
        if (_hands.TryGetActiveItem(user, out var active) && TryComp<MeaCulpaComponent>(active.Value, out var activeComp))
        {
            blade = (active.Value, activeComp);
            return true;
        }

        foreach (var held in _hands.EnumerateHeld(user))
        {
            if (TryComp<MeaCulpaComponent>(held, out var comp))
            {
                blade = (held, comp);
                return true;
            }
        }

        blade = default;
        return false;
    }
}
