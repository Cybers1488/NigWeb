// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Shared.Actions;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._NigWeb.Weapons;

/// <summary>
/// Tracks Mea Culpa's randomized strike pools, first bound wielder, special charged wave,
/// and Cherub recall cooldown/visuals.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MeaCulpaComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? BoundOwner;

    [DataField]
    public List<EntProtoId> LightAnimations = new()
    {
        "WeaponArcMeaCulpaCombo1",
        "WeaponArcMeaCulpaCombo2",
        "WeaponArcMeaCulpaCombo3",
        "WeaponArcMeaCulpaUpper",
        "WeaponArcMeaCulpaLunge",
        "WeaponArcMeaCulpaJumpCrouch",
    };

    [DataField]
    public List<EntProtoId> WideAnimations = new()
    {
        "WeaponArcMeaCulpaCombo4",
        "WeaponArcMeaCulpaSpin",
        "WeaponArcMeaCulpaWindWheel",
        "WeaponArcMeaCulpaVertical",
        "WeaponArcMeaCulpaParryStab",
    };

    [DataField]
    public EntProtoId SpecialAttackAnimation = "WeaponArcMeaCulpaCharged";

    [DataField]
    public EntProtoId SpecialProjectile = "ProjectileMeaCulpaWave";

    [DataField]
    public EntProtoId BindEffect = "EffectMeaCulpaBind";

    [DataField]
    public EntProtoId TeleportOutEffect = "EffectMeaCulpaTeleportOut";

    [DataField]
    public EntProtoId CherubReturnEffect = "EffectMeaCulpaCherubReturn";

    [DataField]
    public EntProtoId SpecialAction = "ActionMeaCulpaSpecial";

    [DataField]
    public EntProtoId RecallAction = "ActionMeaCulpaRecall";

    [DataField, AutoNetworkedField]
    public EntityUid? SpecialActionEntity;

    [DataField]
    public SoundSpecifier BindSound = new SoundPathSpecifier("/Audio/_NigWeb/Weapons/MeaCulpa/bind.ogg");

    [DataField]
    public SoundSpecifier SpecialCastSound = new SoundPathSpecifier("/Audio/_NigWeb/Weapons/MeaCulpa/special_cast.ogg");

    [DataField]
    public SoundSpecifier TeleportOutSound = new SoundPathSpecifier("/Audio/_NigWeb/Weapons/MeaCulpa/teleport_out.ogg");

    [DataField]
    public SoundSpecifier CherubRecallSound = new SoundPathSpecifier("/Audio/_NigWeb/Weapons/MeaCulpa/cherub_recall.ogg");

    [DataField]
    public TimeSpan SpecialCooldown = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan RecallCooldown = TimeSpan.FromSeconds(10);

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextSpecialTime = TimeSpan.Zero;
}

/// <summary>
/// Attached to the first player who picks up Mea Culpa, granting persistent Cherub recall even when the blade is lost.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MeaCulpaOwnerComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid BoundSword;

    [DataField, AutoNetworkedField]
    public EntityUid? RecallActionEntity;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextRecallTime = TimeSpan.Zero;
}

/// <summary>
/// Hotbar action for Mea Culpa's charged crescent wave strike (hotkey M).
/// </summary>
public sealed partial class MeaCulpaSpecialActionEvent : InstantActionEvent
{
}

/// <summary>
/// Hotbar action for summoning a Cherub to retrieve a lost Mea Culpa (hotkey O).
/// </summary>
public sealed partial class MeaCulpaRecallActionEvent : InstantActionEvent
{
}

/// <summary>
/// Client hotkey event requesting Mea Culpa's charged special wave in the aimed direction.
/// </summary>
[Serializable, NetSerializable]
public sealed class MeaCulpaSpecialRequestEvent : EntityEventArgs
{
    public Vector2 Direction;

    public MeaCulpaSpecialRequestEvent(Vector2 direction)
    {
        Direction = direction;
    }
}

/// <summary>
/// Client hotkey event requesting the Cherub to retrieve the wielder's lost Mea Culpa.
/// </summary>
[Serializable, NetSerializable]
public sealed class MeaCulpaRecallRequestEvent : EntityEventArgs
{
}
