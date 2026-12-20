// SPDX-License-Identifier: MIT

using Robust.Shared.GameStates;

namespace Content.Shared._NigWeb.Enemies.BlindChild;

/// <summary>
/// Moderate raid covenant buff bestowed by Umm al-Shawk and Blind Ibrahim upon
/// Wahhabite warriors when a severed head is offered to the statue.
/// Grants modest movement speed and physical damage mitigation without healing.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BlindChildVowComponent : Component
{
    [DataField, AutoNetworkedField]
    public float SpeedMultiplier = 1.12f;

    [DataField, AutoNetworkedField]
    public float DamageScale = 0.85f;

    [DataField, AutoNetworkedField]
    public TimeSpan ExpiresAt = TimeSpan.Zero;
}
