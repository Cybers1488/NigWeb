// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Server._NigWeb.Melee;
using Content.Server.Popups;
using Content.Shared._NigWeb.Enemies.BlindChild;
using Content.Shared._NigWeb.Religion;
using Content.Shared.Body.Part;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._NigWeb.Enemies.BlindChild;

/// <summary>
/// Controls the static monumental statue of Umm al-Shawk and Blind Ibrahim:
/// consumes severed heads brought by Wahhabite raiders to bestow a moderate raid vow
/// (no healing), and defends against Church faithful and hostile creatures.
/// </summary>
public sealed class BlindChildSystem : EntitySystem
{
    [Dependency] private readonly AppearanceSystem _appearance = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly MeleeBloodHitEffectSystem _bloodEffect = default!;
    [Dependency] private readonly NpcFactionSystem _faction = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedGunSystem _gun = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedPointLightSystem _pointLight = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly TransformSystem _transform = default!;

    private static readonly ProtoId<NpcFactionPrototype> SimpleHostileFaction = "SimpleHostile";
    private readonly Dictionary<EntityUid, HashSet<EntityUid>> _retaliateTargets = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlindChildComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<BlindChildComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<BlindChildComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<BlindChildComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<BlindChildComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<BlindChildComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<BlindChildComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<PrayAllahTriggeredEvent>(OnPrayAllahTriggered);
    }

    private void OnShutdown(EntityUid uid, BlindChildComponent comp, ComponentShutdown args)
    {
        _retaliateTargets.Remove(uid);
    }

    private void OnMapInit(EntityUid uid, BlindChildComponent comp, MapInitEvent args)
    {
        comp.State = BlindChildState.Idle;
        comp.AttackCooldownTimer = 0.5f;
        comp.PrayerNoticeCooldownTimer = 0f;

        SetAuraLight(uid, comp.IdleLightColor, 5.5f, 1.4f, true);

        if (comp.SoundAppear != null)
            _audio.PlayPvs(comp.SoundAppear, uid, AudioParams.Default.WithVolume(0.5f));

        UpdateAppearance(uid, comp);
    }

    private void OnExamined(EntityUid uid, BlindChildComponent comp, ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("blind-child-examine-title"));
        args.PushMarkup(Loc.GetString("blind-child-examine-lore"));
        args.PushMarkup(Loc.GetString("blind-child-examine-heads", ("count", comp.HeadsConsumed)));
    }

    private void OnDamageChanged(EntityUid uid, BlindChildComponent comp, DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.Origin is not { } attacker || attacker == uid)
            return;

        if (HasComp<WahhabiteFaithfulComponent>(attacker) || HasComp<BlindChildComponent>(attacker))
            return;

        if (!_retaliateTargets.TryGetValue(uid, out var set))
        {
            set = new HashSet<EntityUid>();
            _retaliateTargets[uid] = set;
        }

        set.Add(attacker);
    }

    private void OnMobStateChanged(EntityUid uid, BlindChildComponent comp, MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        if (comp.State == BlindChildState.Dying || comp.State == BlindChildState.Dead)
            return;

        comp.State = BlindChildState.Dying;
        comp.StateTimer = comp.DeathDuration;
        comp.CurrentTarget = null;
        Dirty(uid, comp);

        SetAuraLight(uid, comp.WrathLightColor, 3.5f, 0.8f, false);

        if (comp.SoundDeath != null)
            _audio.PlayPvs(comp.SoundDeath, uid, AudioParams.Default.WithVolume(2.0f));

        _popup.PopupEntity(Loc.GetString("blind-child-death"), uid, PopupType.LargeCaution);
        UpdateAppearance(uid, comp);
    }

    private void OnPrayAllahTriggered(PrayAllahTriggeredEvent ev)
    {
        var performer = ev.Performer;
        if (!Exists(performer) || !HasComp<WahhabiteFaithfulComponent>(performer))
            return;

        var pCoords = _transform.GetMapCoordinates(performer);
        var query = EntityQueryEnumerator<BlindChildComponent, TransformComponent, MobStateComponent>();
        while (query.MoveNext(out var childUid, out var comp, out var xform, out var mob))
        {
            if (mob.CurrentState != MobState.Alive || xform.MapID != pCoords.MapId)
                continue;

            var cPos = _transform.GetMapCoordinates(childUid, xform).Position;
            if ((pCoords.Position - cPos).LengthSquared() > comp.BlessingRadius * comp.BlessingRadius)
                continue;

            if (comp.PrayerNoticeCooldownTimer <= 0f)
            {
                comp.PrayerNoticeCooldownTimer = 8.0f;
                if (comp.SoundCry != null)
                    _audio.PlayPvs(comp.SoundCry, childUid, AudioParams.Default.WithVolume(1.0f));
                _popup.PopupEntity(Loc.GetString("blind-child-demand-heads"), childUid, performer, PopupType.Small);
            }
        }
    }

    private void OnInteractHand(EntityUid uid, BlindChildComponent comp, InteractHandEvent args)
    {
        if (args.Handled)
            return;

        if (!TryComp<MobStateComponent>(uid, out var mob) || mob.CurrentState != MobState.Alive)
            return;

        if (HasComp<WahhabiteFaithfulComponent>(args.User))
        {
            args.Handled = true;
            if (comp.PrayerNoticeCooldownTimer <= 0f)
            {
                comp.PrayerNoticeCooldownTimer = 6.0f;
                if (comp.SoundCry != null)
                    _audio.PlayPvs(comp.SoundCry, uid, AudioParams.Default.WithVolume(1.0f));
            }
            _popup.PopupEntity(Loc.GetString("blind-child-demand-heads"), uid, args.User, PopupType.Small);
            return;
        }

        ApplyInfidelRecoil(uid, comp, args.User);
        args.Handled = true;
    }

    private void OnInteractUsing(EntityUid uid, BlindChildComponent comp, InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!TryComp<MobStateComponent>(uid, out var mob) || mob.CurrentState != MobState.Alive)
            return;

        if (!HasComp<WahhabiteFaithfulComponent>(args.User))
        {
            ApplyInfidelRecoil(uid, comp, args.User);
            args.Handled = true;
            return;
        }

        if (!TryComp<BodyPartComponent>(args.Used, out var part))
            return;

        args.Handled = true;

        if (part.PartType != BodyPartType.Head)
        {
            _popup.PopupEntity(Loc.GetString("blind-child-need-head-only"), uid, args.User, PopupType.SmallCaution);
            return;
        }

        if (comp.State == BlindChildState.CastAnticipation || comp.State == BlindChildState.Wailing)
        {
            _popup.PopupEntity(Loc.GetString("blind-child-busy-wrath"), uid, args.User, PopupType.Small);
            return;
        }

        var isMartyrHead = HasComp<WahhabiteMartyrHeadComponent>(args.Used);
        ConsumeHeadOffering(uid, comp, args.Used, isMartyrHead);
    }

    private void ConsumeHeadOffering(EntityUid childUid, BlindChildComponent comp, EntityUid headEnt, bool isMartyrHead)
    {
        QueueDel(headEnt);
        comp.HeadsConsumed++;
        comp.State = BlindChildState.Blessing;
        comp.StateTimer = comp.BlessingDuration;

        SetAuraLight(childUid, isMartyrHead ? comp.BlessingLightColor : comp.WrathLightColor, 8.5f, 2.8f, true);

        if (comp.SoundWail != null)
            _audio.PlayPvs(comp.SoundWail, childUid, AudioParams.Default.WithPitchScale(isMartyrHead ? 0.92f : 1.04f).WithVolume(1.6f));
        if (comp.SoundCry != null)
            _audio.PlayPvs(comp.SoundCry, childUid, AudioParams.Default.WithVolume(1.4f));

        _audio.PlayPvs(new SoundCollectionSpecifier("NigWebBloodSplatter"), childUid, AudioParams.Default.WithVolume(2.0f));
        _bloodEffect.EmitBlood(childUid, Vector2.UnitY);

        var durationSec = isMartyrHead ? comp.VowDurationSeconds + 10f : comp.VowDurationSeconds;
        var expiresAt = _timing.CurTime + TimeSpan.FromSeconds(durationSec);
        var coords = Transform(childUid).Coordinates;

        foreach (var brother in _lookup.GetEntitiesInRange<WahhabiteFaithfulComponent>(coords, comp.BlessingRadius))
        {
            var bUid = brother.Owner;
            if (TryComp<MobStateComponent>(bUid, out var bMob) && bMob.CurrentState == MobState.Dead)
                continue;

            var vow = EnsureComp<BlindChildVowComponent>(bUid);
            vow.SpeedMultiplier = comp.VowSpeedMultiplier;
            vow.DamageScale = comp.VowDamageScale;
            if (expiresAt > vow.ExpiresAt)
                vow.ExpiresAt = expiresAt;
            Dirty(bUid, vow);

            if (HasComp<TransformComponent>(bUid))
                Spawn(comp.BlessingEffectPrototype, Transform(bUid).Coordinates);
        }

        var msgKey = isMartyrHead ? "blind-child-fed-martyr-head" : "blind-child-fed-head";
        _popup.PopupEntity(Loc.GetString(msgKey), childUid, PopupType.LargeCaution);
        UpdateAppearance(childUid, comp);
        Dirty(childUid, comp);
    }

    private void ApplyInfidelRecoil(EntityUid uid, BlindChildComponent comp, EntityUid infidel)
    {
        var dmg = new DamageSpecifier();
        dmg.DamageDict["Slash"] = 12;
        _damageable.TryChangeDamage(infidel, dmg, origin: uid);

        var myPos = _transform.GetMapCoordinates(uid).Position;
        var uPos = _transform.GetMapCoordinates(infidel).Position;
        var dir = uPos - myPos;
        dir = dir.LengthSquared() > 0.01f ? Vector2.Normalize(dir) : Vector2.UnitX;

        _physics.ApplyLinearImpulse(infidel, dir * 6.5f);
        if (comp.SoundCry != null)
            _audio.PlayPvs(comp.SoundCry, uid, AudioParams.Default.WithVolume(1.5f));
        _bloodEffect.EmitBlood(infidel, dir);
        _popup.PopupEntity(Loc.GetString("blind-child-infidel-recoil"), uid, infidel, PopupType.MediumCaution);

        if (!_retaliateTargets.TryGetValue(uid, out var set))
        {
            set = new HashSet<EntityUid>();
            _retaliateTargets[uid] = set;
        }
        set.Add(infidel);
        comp.CurrentTarget = infidel;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        TickVowExpirations();

        var query = EntityQueryEnumerator<BlindChildComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.PrayerNoticeCooldownTimer > 0f)
                comp.PrayerNoticeCooldownTimer = MathF.Max(0f, comp.PrayerNoticeCooldownTimer - frameTime);

            if (comp.AttackCooldownTimer > 0f)
                comp.AttackCooldownTimer = MathF.Max(0f, comp.AttackCooldownTimer - frameTime);

            switch (comp.State)
            {
                case BlindChildState.Dead:
                    break;

                case BlindChildState.Dying:
                    comp.StateTimer -= frameTime;
                    if (comp.StateTimer <= 0f)
                    {
                        comp.State = BlindChildState.Dead;
                        UpdateAppearance(uid, comp);
                        Dirty(uid, comp);
                    }
                    break;

                case BlindChildState.Blessing:
                    comp.StateTimer -= frameTime;
                    if (comp.StateTimer <= 0f)
                    {
                        comp.State = BlindChildState.Idle;
                        SetAuraLight(uid, comp.IdleLightColor, 5.5f, 1.4f, true);
                        UpdateAppearance(uid, comp);
                        Dirty(uid, comp);
                    }
                    break;

                case BlindChildState.CastAnticipation:
                    comp.StateTimer -= frameTime;

                    var prog = 1f - Math.Clamp(comp.StateTimer / MathF.Max(0.01f, comp.CastDuration), 0f, 1f);
                    SetAuraLight(uid, comp.WrathLightColor, MathHelper.Lerp(5.5f, 8.5f, prog), MathHelper.Lerp(1.6f, 3.2f, prog), true);

                    if (comp.StateTimer <= 0f)
                        ExecuteAttack(uid, comp, xform);
                    break;

                case BlindChildState.Wailing:
                    comp.StateTimer -= frameTime;
                    if (comp.StateTimer <= 0f)
                    {
                        comp.State = BlindChildState.Recovery;
                        comp.StateTimer = comp.RecoveryDuration;
                        SetAuraLight(uid, comp.IdleLightColor, 5.5f, 1.4f, true);
                        UpdateAppearance(uid, comp);
                        Dirty(uid, comp);
                    }
                    break;

                case BlindChildState.Recovery:
                    comp.StateTimer -= frameTime;
                    if (comp.StateTimer <= 0f)
                    {
                        comp.AttackCooldownTimer = comp.AttackCooldown;
                        comp.State = BlindChildState.Idle;
                        UpdateAppearance(uid, comp);
                        Dirty(uid, comp);
                    }
                    break;

                case BlindChildState.Idle:
                    TickStatueWatch(uid, comp, xform);
                    break;
            }
        }
    }

    private void TickVowExpirations()
    {
        var now = _timing.CurTime;
        var vowQuery = EntityQueryEnumerator<BlindChildVowComponent>();
        while (vowQuery.MoveNext(out var uid, out var vow))
        {
            if (now < vow.ExpiresAt)
                continue;

            RemCompDeferred<BlindChildVowComponent>(uid);
            _popup.PopupEntity(Loc.GetString("blind-child-vow-expired"), uid, uid, PopupType.Small);
        }
    }

    private void TickStatueWatch(EntityUid uid, BlindChildComponent comp, TransformComponent xform)
    {
        if (comp.AttackCooldownTimer > 0f)
            return;

        var target = AcquireHostileTarget(uid, comp, xform);
        comp.CurrentTarget = target;
        if (target is not { } enemy)
            return;

        var myPos = _transform.GetMapCoordinates(uid, xform).Position;
        var enemyPos = _transform.GetMapCoordinates(enemy).Position;
        var dist = (enemyPos - myPos).Length();

        comp.PendingWailAttack = dist <= comp.WailRange;
        comp.State = BlindChildState.CastAnticipation;
        comp.StateTimer = comp.CastDuration;

        var windup = comp.PendingWailAttack ? comp.SoundCry : comp.SoundRazorWindup;
        if (windup != null)
            _audio.PlayPvs(windup, uid, AudioParams.Default.WithVolume(1.6f));

        UpdateAppearance(uid, comp);
        Dirty(uid, comp);
    }

    private void ExecuteAttack(EntityUid uid, BlindChildComponent comp, TransformComponent xform)
    {
        comp.State = BlindChildState.Wailing;
        comp.StateTimer = comp.WailDuration;
        SetAuraLight(uid, comp.WrathLightColor, 9.0f, 3.4f, true);

        var myCoords = _transform.GetMapCoordinates(uid, xform);

        if (comp.PendingWailAttack)
        {
            if (comp.SoundWail != null)
                _audio.PlayPvs(comp.SoundWail, uid, AudioParams.Default.WithVolume(2.2f));

            _popup.PopupEntity(Loc.GetString("blind-child-wail"), uid, PopupType.LargeCaution);

            foreach (var cand in _lookup.GetEntitiesInRange<MobStateComponent>(xform.Coordinates, comp.WailRange + 0.5f))
            {
                var cUid = cand.Owner;
                if (!IsHostileCandidate(uid, cUid, cand.Comp))
                    continue;

                if (!_interaction.InRangeUnobstructed(uid, cUid, range: comp.WailRange + 0.6f))
                    continue;

                var cPos = _transform.GetMapCoordinates(cUid).Position;
                var diff = cPos - myCoords.Position;
                var dir = diff.LengthSquared() > 0.01f ? Vector2.Normalize(diff) : Vector2.UnitX;

                _physics.ApplyLinearImpulse(cUid, dir * comp.WailKnockback);
                _stun.TryKnockdown(cUid, TimeSpan.FromSeconds(1.1), true);

                var dmg = new DamageSpecifier();
                dmg.DamageDict["Blunt"] = 16;
                dmg.DamageDict["Slash"] = 12;
                _damageable.TryChangeDamage(cUid, dmg, origin: uid);
                _bloodEffect.EmitBlood(cUid, dir);
            }
        }
        else
        {
            if (comp.SoundRazorFire != null)
                _audio.PlayPvs(comp.SoundRazorFire, uid, AudioParams.Default.WithVolume(2.0f));

            var baseDir = Vector2.UnitX;
            if (comp.CurrentTarget is { } target && Exists(target))
            {
                var tPos = _transform.GetMapCoordinates(target).Position;
                var diff = tPos - myCoords.Position;
                if (diff.LengthSquared() > 0.01f)
                    baseDir = Vector2.Normalize(diff);
            }

            // Launch 3 thorny razor projectiles in a fan (-14 deg, 0 deg, +14 deg) toward the target.
            ReadOnlySpan<float> angles = [-0.244f, 0f, 0.244f];
            foreach (var angle in angles)
            {
                var cos = MathF.Cos(angle);
                var sin = MathF.Sin(angle);
                var dir = new Vector2(baseDir.X * cos - baseDir.Y * sin, baseDir.X * sin + baseDir.Y * cos);
                var proj = Spawn(comp.ThornProjectilePrototype, myCoords);
                _gun.ShootProjectile(proj, dir, Vector2.Zero, uid, uid, speed: 12.5f);
            }
        }

        UpdateAppearance(uid, comp);
        Dirty(uid, comp);
    }

    private EntityUid? AcquireHostileTarget(EntityUid uid, BlindChildComponent comp, TransformComponent xform)
    {
        var myPos = _transform.GetMapCoordinates(uid, xform).Position;
        EntityUid? best = null;
        float bestDistSq = float.MaxValue;

        foreach (var cand in _lookup.GetEntitiesInRange<MobStateComponent>(xform.Coordinates, comp.AggroRange))
        {
            var cUid = cand.Owner;
            if (!IsHostileCandidate(uid, cUid, cand.Comp))
                continue;

            if (!_interaction.InRangeUnobstructed(uid, cUid, range: comp.AggroRange))
                continue;

            var distSq = (_transform.GetMapCoordinates(cUid).Position - myPos).LengthSquared();
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                best = cUid;
            }
        }

        return best;
    }

    private bool IsHostileCandidate(EntityUid childUid, EntityUid candUid, MobStateComponent mob)
    {
        if (candUid == childUid || mob.CurrentState == MobState.Dead)
            return false;

        if (HasComp<WahhabiteFaithfulComponent>(candUid) || HasComp<BlindChildComponent>(candUid))
            return false;

        if (_retaliateTargets.TryGetValue(childUid, out var retaliate) && retaliate.Contains(candUid))
            return true;

        if (HasComp<LadyFaithfulComponent>(candUid) || HasComp<HumanoidAppearanceComponent>(candUid))
            return true;

        return _faction.IsMember(candUid, SimpleHostileFaction);
    }

    private void SetAuraLight(EntityUid uid, Color color, float radius, float energy, bool enabled)
    {
        _pointLight.EnsureLight(uid);
        _pointLight.SetColor(uid, color);
        _pointLight.SetRadius(uid, radius);
        _pointLight.SetEnergy(uid, energy);
        _pointLight.SetEnabled(uid, enabled);
    }

    private void UpdateAppearance(EntityUid uid, BlindChildComponent comp)
    {
        _appearance.SetData(uid, BlindChildVisuals.State, comp.State);
    }
}
