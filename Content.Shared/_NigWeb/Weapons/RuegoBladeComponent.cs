// SPDX-License-Identifier: MIT

using Content.Shared.Actions;
using Content.Shared.Timing;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._NigWeb.Weapons;

/// <summary>
/// Controls Ruego Al Alba's dual combat modes (unlit tempered steel vs. ignited blazing flame),
/// swapping melee slash animations, spawning an ignition burst, and exposing the hotkey/hotbar toggle.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RuegoBladeComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntProtoId NormalAnimation = "WeaponArcNigWebRuego";

    [DataField, AutoNetworkedField]
    public EntProtoId NormalWideAnimation = "WeaponArcNigWebRuegoWide";

    [DataField, AutoNetworkedField]
    public EntProtoId FireAnimation = "WeaponArcNigWebRuegoFire";

    [DataField, AutoNetworkedField]
    public EntProtoId FireWideAnimation = "WeaponArcNigWebRuegoWideFire";

    [DataField]
    public EntProtoId IgniteEffect = "EffectRuegoIgnite";

    [DataField]
    public EntProtoId ToggleFireAction = "ActionRuegoToggleFire";

    [DataField]
    public float IgniteFireStacks = 0.65f;

    [DataField, AutoNetworkedField]
    public EntityUid? ToggleFireActionEntity;
}

/// <summary>
/// Instant action raised when the wielder clicks the Ruego Al Alba flame toggle action on their hotbar.
/// </summary>
public sealed partial class RuegoToggleFireActionEvent : InstantActionEvent
{
}

/// <summary>
/// Network request raised from the client when pressing the dedicated Ruego Al Alba flame toggle hotkey.
/// </summary>
[Serializable, NetSerializable]
public sealed class RuegoToggleFireRequestEvent : EntityEventArgs
{
}
