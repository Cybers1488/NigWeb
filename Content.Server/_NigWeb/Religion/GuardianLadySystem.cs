// SPDX-License-Identifier: MIT

using Content.Goobstation.Maths.FixedPoint;
using Content.Server.Actions;
using Content.Server.Popups;
using Content.Shared._NigWeb.Religion;
using Content.Shared.Damage;
using Content.Shared.Damage.Events;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Timing;

namespace Content.Server._NigWeb.Religion;

/// <summary>
/// Handles the Guardian Lady protective prayer hotbar action:
/// arms a reactive ward and manifests the Guardian Lady to absorb the triggering strike.
/// </summary>
public sealed class GuardianLadySystem : EntitySystem
{
    [Dependency] private readonly ActionsSystem _actions = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private static readonly TimeSpan WardDuration = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan AbsorbWindow = TimeSpan.FromSeconds(0.75);
    private static readonly FixedPoint2 MinUntrackedDamage = FixedPoint2.New(2);

    private static readonly SoundPathSpecifier CastSound = new("/Audio/_NigWeb/Lady/lady_bell_low.ogg");
    private static readonly SoundPathSpecifier BlockBellSound = new("/Audio/_NigWeb/Lady/lady_stage_bell.ogg");
    private static readonly SoundPathSpecifier ShieldImpactSound = new("/Audio/_NigWeb/Weapons/Shield/shield_block_heavy1.ogg");

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DamageableComponent, GuardianLadyProtectActionEvent>(OnProtectAction);
        SubscribeLocalEvent<GuardianLadyWardComponent, BeforeDamageChangedEvent>(OnBeforeDamageChanged);
        SubscribeLocalEvent<GuardianLadyWardComponent, BeforeStaminaDamageEvent>(OnBeforeStaminaDamage);
        SubscribeLocalEvent<GuardianLadyWardComponent, MobStateChangedEvent>(OnMobStateChanged);
    }

    public void EnsureProtectAction(Entity<LadyFaithfulComponent> ent)
    {
        if (ent.Comp.ProtectActionEntity != null)
            return;

        _actions.AddAction(ent.Owner, ref ent.Comp.ProtectActionEntity, ent.Comp.ProtectAction);
    }

    private void OnProtectAction(Entity<DamageableComponent> ent, ref GuardianLadyProtectActionEvent args)
    {
        if (args.Handled)
            return;

        if (TryComp<MobStateComponent>(ent.Owner, out var mobState) && mobState.CurrentState != MobState.Alive)
        {
            _popup.PopupEntity("Вы не можете вознести молитву в этом состоянии.", ent.Owner, ent.Owner, PopupType.SmallCaution);
            return;
        }

        if (TryComp<GuardianLadyWardComponent>(ent.Owner, out var existing) && !existing.Triggered)
        {
            _popup.PopupEntity("Дева-хранительница уже ждёт первого удара.", ent.Owner, ent.Owner, PopupType.Small);
            return;
        }

        var ward = EnsureComp<GuardianLadyWardComponent>(ent.Owner);
        ward.Triggered = false;
        ward.AbsorbUntil = TimeSpan.Zero;
        ward.ExpiresAt = _timing.CurTime + WardDuration;

        _audio.PlayPvs(CastSound, ent.Owner, AudioParams.Default.WithVolume(-2f));
        _popup.PopupEntity("Вы взываете к Деве-хранительнице (12 с).", ent.Owner, ent.Owner, PopupType.Medium);

        args.Handled = true;
    }

    private void OnBeforeDamageChanged(Entity<GuardianLadyWardComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (args.Cancelled)
            return;

        var total = args.Damage.GetTotal();
        if (!args.Damage.AnyPositive() || total <= FixedPoint2.Zero)
            return;

        var now = _timing.CurTime;

        if (!ent.Comp.Triggered)
        {
            if (now > ent.Comp.ExpiresAt)
            {
                RemCompDeferred<GuardianLadyWardComponent>(ent.Owner);
                return;
            }

            var isHostileOrigin = args.Origin is { Valid: true } origin && origin != ent.Owner;
            if (!isHostileOrigin && total < MinUntrackedDamage)
                return;

            TriggerGuardianLady(ent, now);
            args.Cancelled = true;
            args.Damage.ClampMax(0);
            return;
        }

        if (now <= ent.Comp.AbsorbUntil)
        {
            args.Cancelled = true;
            args.Damage.ClampMax(0);
            return;
        }

        RemCompDeferred<GuardianLadyWardComponent>(ent.Owner);
    }

    private void OnBeforeStaminaDamage(Entity<GuardianLadyWardComponent> ent, ref BeforeStaminaDamageEvent args)
    {
        if (args.Cancelled || args.Value <= 0f)
            return;

        var now = _timing.CurTime;

        if (!ent.Comp.Triggered)
        {
            if (now > ent.Comp.ExpiresAt)
            {
                RemCompDeferred<GuardianLadyWardComponent>(ent.Owner);
                return;
            }

            var isHostileSource = args.Source is { Valid: true } src && src != ent.Owner;
            if (!isHostileSource && args.Value < 2f)
                return;

            TriggerGuardianLady(ent, now);
            args.Cancelled = true;
            return;
        }

        if (now <= ent.Comp.AbsorbUntil)
        {
            args.Cancelled = true;
            return;
        }

        RemCompDeferred<GuardianLadyWardComponent>(ent.Owner);
    }

    private void OnMobStateChanged(Entity<GuardianLadyWardComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            RemCompDeferred<GuardianLadyWardComponent>(ent.Owner);
    }

    private void TriggerGuardianLady(Entity<GuardianLadyWardComponent> ent, TimeSpan now)
    {
        ent.Comp.Triggered = true;
        ent.Comp.AbsorbUntil = now + AbsorbWindow;

        var effect = Spawn(ent.Comp.EffectProto, Transform(ent.Owner).Coordinates);
        _transform.SetParent(effect, ent.Owner);

        _audio.PlayPvs(BlockBellSound, ent.Owner, AudioParams.Default.WithVolume(1.5f));
        _audio.PlayPvs(ShieldImpactSound, ent.Owner, AudioParams.Default.WithVolume(1f));
        _popup.PopupEntity("Дева-хранительница укрывает от удара!", ent.Owner, PopupType.MediumCaution);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<GuardianLadyWardComponent>();
        while (query.MoveNext(out var uid, out var ward))
        {
            if (!ward.Triggered && now > ward.ExpiresAt)
            {
                RemCompDeferred<GuardianLadyWardComponent>(uid);
                _popup.PopupEntity("Зов к Деве-хранительнице угас.", uid, uid, PopupType.Small);
                continue;
            }

            if (ward.Triggered && now > ward.AbsorbUntil)
                RemCompDeferred<GuardianLadyWardComponent>(uid);
        }
    }
}
