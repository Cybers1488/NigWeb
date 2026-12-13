// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Numerics;
using Content.Server.Actions;
using Content.Server.Popups;
using Content.Shared._NigWeb.Religion;
using Content.Shared.Buckle;
using Content.Shared.GameTicking;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._NigWeb.Religion;

/// <summary>
/// Grants the Blasphemous Prie-Dieu return prayer to Ordo Carnis Truncatae members (LadyFaithful),
/// hides the player sprite during the prayer/emergence sequence, plays Blasphemous 2 mono SFX,
/// flashes the screen blue, teleports to the 3x3 Prie-Dieu altar, and spawns the recovery animation.
/// </summary>
public sealed class OrdoReturnAltarSystem : EntitySystem
{
    [Dependency] private readonly ActionsSystem _actions = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly SharedBuckleSystem _buckle = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly TurfSystem _turf = default!;

    private static readonly EntProtoId DepartureEffectProto = "EffectOrdoReturnPrayer";
    private static readonly EntProtoId RecoveryEffectProto = "EffectOrdoReturnRecovery";
    private static readonly SoundPathSpecifier CastSound = new("/Audio/_NigWeb/Effects/priedieu_return.ogg");
    private static readonly SoundPathSpecifier ArriveSound = new("/Audio/_NigWeb/Effects/priedieu_arrive.ogg");

    private const float FlashStartDelay = 1.50f;
    private const float TeleportDelay = 1.72f;
    private const float UnhideDelay = 2.35f;
    private const float FlashDuration = 0.95f;
    private static readonly TimeSpan ReturnCooldown = TimeSpan.FromSeconds(20);

    private static readonly Vector2[] CandidateOffsets =
    {
        new(0f, -1.6f),
        new(-1.0f, -1.6f),
        new(1.0f, -1.6f),
        new(-1.6f, 0f),
        new(1.6f, 0f),
        new(0f, 1.6f),
        new(0f, -2.0f),
    };

    private sealed class PendingReturn
    {
        public EntityUid User;
        public float Elapsed;
        public bool FlashSent;
        public bool Teleported;
    }

    private readonly List<PendingReturn> _pending = new();
    private readonly Dictionary<EntityUid, TimeSpan> _cooldowns = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LadyFaithfulComponent, ComponentShutdown>(OnFaithfulShutdown);
        SubscribeLocalEvent<LadyFaithfulComponent, OrdoReturnAltarActionEvent>(OnActionTriggered);
        SubscribeNetworkEvent<OrdoReturnToAltarRequestEvent>(OnHotkeyRequest);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    public void EnsureReturnAction(Entity<LadyFaithfulComponent> ent)
    {
        if (ent.Comp.ReturnActionEntity != null)
            return;

        _actions.AddAction(ent.Owner, ref ent.Comp.ReturnActionEntity, ent.Comp.ReturnAction);
    }

    private void OnFaithfulShutdown(Entity<LadyFaithfulComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.ReturnActionEntity is { } actionEnt)
        {
            _actions.RemoveAction(ent.Owner, actionEnt);
            ent.Comp.ReturnActionEntity = null;
        }

        if (ent.Comp.ProtectActionEntity is { } protectEnt)
        {
            _actions.RemoveAction(ent.Owner, protectEnt);
            ent.Comp.ProtectActionEntity = null;
        }

        RemComp<OrdoReturnHiddenComponent>(ent.Owner);
        _cooldowns.Remove(ent.Owner);
    }

    private void OnActionTriggered(Entity<LadyFaithfulComponent> ent, ref OrdoReturnAltarActionEvent args)
    {
        if (args.Handled)
            return;

        if (TryStartReturn(ent.Owner))
            args.Handled = true;
    }

    private void OnHotkeyRequest(OrdoReturnToAltarRequestEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { Valid: true } user)
            return;

        if (!HasComp<LadyFaithfulComponent>(user))
            return;

        TryStartReturn(user);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _pending.Clear();
        _cooldowns.Clear();
    }

    public bool TryStartReturn(EntityUid user)
    {
        if (!Exists(user) || TerminatingOrDeleted(user))
            return false;

        if (TryComp<MobStateComponent>(user, out var mobState) && mobState.CurrentState != MobState.Alive)
        {
            _popup.PopupEntity("Вы не можете вознести молитву в этом состоянии.", user, user, PopupType.SmallCaution);
            return false;
        }

        for (var i = 0; i < _pending.Count; i++)
        {
            if (_pending[i].User == user)
                return false;
        }

        var now = _timing.CurTime;
        if (_cooldowns.TryGetValue(user, out var nextReady) && now < nextReady)
        {
            var remaining = Math.Ceiling((nextReady - now).TotalSeconds);
            _popup.PopupEntity($"Молитва ещё не готова ({remaining:0} с).", user, user, PopupType.SmallCaution);
            return false;
        }

        if (!TryFindTargetAltar(user, out _, out _))
        {
            _popup.PopupEntity("Священный алтарь Prie-Dieu не найден.", user, user, PopupType.SmallCaution);
            return false;
        }

        _cooldowns[user] = now + ReturnCooldown;
        if (TryComp<LadyFaithfulComponent>(user, out var faithful) && faithful.ReturnActionEntity is { } actionEnt)
            _actions.StartUseDelay(actionEnt);

        EnsureComp<OrdoReturnHiddenComponent>(user);

        var effect = Spawn(DepartureEffectProto, Transform(user).Coordinates);
        _transform.SetParent(effect, user);
        _audio.PlayPvs(CastSound, user, AudioParams.Default.WithVolume(3.5f));

        _pending.Add(new PendingReturn { User = user });
        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            var entry = _pending[i];
            if (!Exists(entry.User) || TerminatingOrDeleted(entry.User))
            {
                _pending.RemoveAt(i);
                continue;
            }

            if (TryComp<MobStateComponent>(entry.User, out var mobState) && mobState.CurrentState != MobState.Alive)
            {
                RemComp<OrdoReturnHiddenComponent>(entry.User);
                _pending.RemoveAt(i);
                continue;
            }

            entry.Elapsed += frameTime;

            if (!entry.FlashSent && entry.Elapsed >= FlashStartDelay)
            {
                entry.FlashSent = true;
                if (TryComp<ActorComponent>(entry.User, out var actor))
                    RaiseNetworkEvent(new OrdoReturnBlueFlashEvent(FlashDuration), actor.PlayerSession);
            }

            if (!entry.Teleported && entry.Elapsed >= TeleportDelay)
            {
                entry.Teleported = true;
                if (!CompleteTeleport(entry.User))
                {
                    RemComp<OrdoReturnHiddenComponent>(entry.User);
                    _pending.RemoveAt(i);
                    continue;
                }
            }

            if (entry.Elapsed >= UnhideDelay)
            {
                RemComp<OrdoReturnHiddenComponent>(entry.User);
                _pending.RemoveAt(i);
            }
        }
    }

    private bool CompleteTeleport(EntityUid user)
    {
        if (!TryFindTargetAltar(user, out _, out var destCoords))
        {
            _popup.PopupEntity("Священный алтарь Prie-Dieu больше недоступен.", user, user, PopupType.SmallCaution);
            return false;
        }

        _buckle.TryUnbuckle(user, user, false);
        _transform.SetCoordinates(user, destCoords);
        _transform.AttachToGridOrMap(user);

        Spawn(RecoveryEffectProto, destCoords);
        _audio.PlayPvs(ArriveSound, destCoords, AudioParams.Default.WithVolume(4f));
        return true;
    }

    private bool TryFindTargetAltar(EntityUid user, out EntityUid altarUid, out EntityCoordinates destination)
    {
        altarUid = EntityUid.Invalid;
        destination = EntityCoordinates.Invalid;

        var userXform = Transform(user);
        var userWorldPos = _transform.GetWorldPosition(userXform);

        var bestSameMapDistSq = float.MaxValue;
        EntityUid? bestSameMap = null;
        EntityUid? fallbackAnyMap = null;

        var query = EntityQueryEnumerator<PrieDieuAltarComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            fallbackAnyMap ??= uid;

            if (xform.MapID != userXform.MapID)
                continue;

            var distSq = (_transform.GetWorldPosition(xform) - userWorldPos).LengthSquared();
            if (distSq < bestSameMapDistSq)
            {
                bestSameMapDistSq = distSq;
                bestSameMap = uid;
            }
        }

        var chosen = bestSameMap ?? fallbackAnyMap;
        if (chosen is not { } target)
            return false;

        altarUid = target;
        destination = ResolveAltarLandingCoords(target);
        return destination.IsValid(EntityManager);
    }

    private EntityCoordinates ResolveAltarLandingCoords(EntityUid altar)
    {
        var altarXform = Transform(altar);
        if (altarXform.GridUid is { } gridUid && TryComp<MapGridComponent>(gridUid, out var grid))
        {
            var altarGridPos = _transform.GetGridOrMapTilePosition(altar, altarXform);
            var baseCoords = _map.GridTileToLocal(gridUid, grid, altarGridPos);

            foreach (var offset in CandidateOffsets)
            {
                var candidate = baseCoords.Offset(offset);
                if (_map.TryGetTileRef(gridUid, grid, candidate, out var tileRef) &&
                    !tileRef.Tile.IsEmpty &&
                    !_turf.IsTileBlocked(tileRef, CollisionGroup.MobMask))
                {
                    return candidate;
                }
            }

            return baseCoords.Offset(CandidateOffsets[0]);
        }

        return altarXform.Coordinates.Offset(CandidateOffsets[0]);
    }
}
