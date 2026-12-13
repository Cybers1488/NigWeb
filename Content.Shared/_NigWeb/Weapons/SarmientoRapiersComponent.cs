// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._NigWeb.Weapons;

/// <summary>
/// Manages Sarmiento &amp; Centella's twin-rapier combo variation and Verdadera Destreza lightning tiers (0..3).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SarmientoRapiersComponent : Component
{
    public const int MaxStacks = 15;
    public const int MaxTier = 3;

    public const int Tier1Threshold = 4;
    public const int Tier2Threshold = 9;
    public const int Tier3Threshold = 15;

    /// <summary>
    /// Current Verdadera Destreza hit counter (0..15). Thresholds: 4 / 9 / 15 hits for Tiers 1 / 2 / 3.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int VerdaderaStacks;

    /// <summary>
    /// Cached lightning tier derived from VerdaderaStacks (0 = steel, 1..3 = VD1..VD3).
    /// </summary>
    [DataField, AutoNetworkedField]
    public int VerdaderaTier;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    public TimeSpan LastCombatHitTime = TimeSpan.Zero;

    [DataField]
    public TimeSpan ComboDecayDelay = TimeSpan.FromSeconds(12.0);

    [DataField]
    public float BaseAttackRate = 2.25f;

    [DataField]
    public float AttackRatePerTier = 0.25f;

    [DataField]
    public float ShockDamagePerTier = 1.5f;

    [DataField]
    public EntProtoId TierUpEffect = "EffectSarmientoTierUp";

    [DataField]
    public List<EntProtoId> Tier0LightAnimations = new()
    {
        "WeaponArcSarmientoHoriz",
        "WeaponArcSarmientoDiagUp",
        "WeaponArcSarmientoCrouchDiag",
        "WeaponArcSarmientoUpper",
        "WeaponArcSarmientoAirHoriz",
        "WeaponArcSarmientoParryRiposte",
    };

    [DataField]
    public List<EntProtoId> Tier0WideAnimations = new()
    {
        "WeaponArcSarmientoFinisher",
        "WeaponArcSarmientoAirDiagUp",
        "WeaponArcSarmientoAirDiagDown",
    };

    [DataField]
    public List<EntProtoId> Tier1LightAnimations = new()
    {
        "WeaponArcSarmientoVD1Horiz",
        "WeaponArcSarmientoVD1DiagUp",
        "WeaponArcSarmientoVD1CrouchDiag",
        "WeaponArcSarmientoVD1Upper",
    };

    [DataField]
    public List<EntProtoId> Tier1WideAnimations = new()
    {
        "WeaponArcSarmientoVD1Finisher",
    };

    [DataField]
    public List<EntProtoId> Tier2LightAnimations = new()
    {
        "WeaponArcSarmientoVD2Horiz",
        "WeaponArcSarmientoVD2DiagUp",
        "WeaponArcSarmientoVD2CrouchDiag",
        "WeaponArcSarmientoVD2Upper",
    };

    [DataField]
    public List<EntProtoId> Tier2WideAnimations = new()
    {
        "WeaponArcSarmientoVD2Finisher",
        "WeaponArcSarmientoAirCross",
    };

    [DataField]
    public List<EntProtoId> Tier3LightAnimations = new()
    {
        "WeaponArcSarmientoVD3Horiz",
        "WeaponArcSarmientoVD3DiagUp",
        "WeaponArcSarmientoVD3CrouchDiag",
        "WeaponArcSarmientoVD3Upper",
    };

    [DataField]
    public List<EntProtoId> Tier3WideAnimations = new()
    {
        "WeaponArcSarmientoVD3Finisher",
        "WeaponArcSarmientoAirCross",
    };

    [DataField]
    public SoundSpecifier NormalSwingCollection = new SoundCollectionSpecifier("NigWeaponSarmientoSwing");

    [DataField]
    public SoundSpecifier NormalHitCollection = new SoundCollectionSpecifier("NigWeaponSarmientoHit");

    [DataField]
    public SoundSpecifier LightningSwingCollection = new SoundCollectionSpecifier("NigWeaponSarmientoLightningSwing");

    [DataField]
    public SoundSpecifier LightningHitCollection = new SoundCollectionSpecifier("NigWeaponSarmientoLightningHit");

    [DataField]
    public SoundSpecifier Tier1Sound = new SoundPathSpecifier("/Audio/_NigWeb/Weapons/Sarmiento/tier1_up.ogg");

    [DataField]
    public SoundSpecifier Tier2Sound = new SoundPathSpecifier("/Audio/_NigWeb/Weapons/Sarmiento/tier2_up.ogg");

    [DataField]
    public SoundSpecifier Tier3Sound = new SoundPathSpecifier("/Audio/_NigWeb/Weapons/Sarmiento/tier3_up.ogg");

    [DataField]
    public SoundSpecifier TierLoseSound = new SoundPathSpecifier("/Audio/_NigWeb/Weapons/Sarmiento/tier_lose.ogg");

    public static int TierForStacks(int stacks)
    {
        if (stacks >= Tier3Threshold)
            return 3;
        if (stacks >= Tier2Threshold)
            return 2;
        if (stacks >= Tier1Threshold)
            return 1;
        return 0;
    }
}

/// <summary>
/// Marker attached to a mob currently holding Sarmiento &amp; Centella so taking damage decays Verdadera Destreza.
/// </summary>
[RegisterComponent]
public sealed partial class SarmientoWielderComponent : Component
{
}
