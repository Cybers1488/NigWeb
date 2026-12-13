// SPDX-License-Identifier: MIT

using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._NigWeb.Religion;

/// <summary>
/// Tracks an active Guardian Lady protective ward that manifests on the next incoming hit
/// and absorbs incoming damage during the ward's brief barrier window.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class GuardianLadyWardComponent : Component
{
    [DataField]
    public TimeSpan ExpiresAt;

    [DataField]
    public bool Triggered;

    [DataField]
    public TimeSpan AbsorbUntil;

    [DataField]
    public EntProtoId EffectProto = "EffectGuardianLadyProtect";
}
