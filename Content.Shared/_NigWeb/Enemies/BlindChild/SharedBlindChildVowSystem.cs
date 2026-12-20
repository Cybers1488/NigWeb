// SPDX-License-Identifier: MIT

using Content.Shared.Damage;
using Content.Shared.Movement.Systems;

namespace Content.Shared._NigWeb.Enemies.BlindChild;

/// <summary>
/// Shared handler for the Blind Child head-offering vow: predicts speed increase cleanly
/// and reduces incoming positive damage slightly while the vow is active.
/// </summary>
public sealed class SharedBlindChildVowSystem : EntitySystem
{
    [Dependency] private readonly MovementSpeedModifierSystem _movementSpeed = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlindChildVowComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<BlindChildVowComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<BlindChildVowComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<BlindChildVowComponent, DamageModifyEvent>(OnDamageModify);
    }

    private void OnStartup(Entity<BlindChildVowComponent> ent, ref ComponentStartup args)
    {
        _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnShutdown(Entity<BlindChildVowComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent.Owner))
            _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnRefreshSpeed(Entity<BlindChildVowComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.SpeedMultiplier);
    }

    private void OnDamageModify(Entity<BlindChildVowComponent> ent, ref DamageModifyEvent args)
    {
        if (args.Damage.AnyPositive())
            args.Damage *= ent.Comp.DamageScale;
    }
}
