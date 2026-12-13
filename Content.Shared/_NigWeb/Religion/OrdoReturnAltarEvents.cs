// SPDX-License-Identifier: MIT

using Content.Shared.Actions;
using Robust.Shared.Serialization;

namespace Content.Shared._NigWeb.Religion;

/// <summary>
/// Triggered when an Ordo Carnis Truncatae member activates their Return to Altar action.
/// </summary>
public sealed partial class OrdoReturnAltarActionEvent : InstantActionEvent
{
}

/// <summary>
/// Sent from the client when the player presses the dedicated Return to Altar hotkey.
/// </summary>
[Serializable, NetSerializable]
public sealed class OrdoReturnToAltarRequestEvent : EntityEventArgs
{
}

/// <summary>
/// Sent from the server to trigger the luminous prayer-blue screen flash during teleportation.
/// </summary>
[Serializable, NetSerializable]
public sealed class OrdoReturnBlueFlashEvent : EntityEventArgs
{
    public float Duration;

    public OrdoReturnBlueFlashEvent(float duration = 0.95f)
    {
        Duration = duration;
    }
}
