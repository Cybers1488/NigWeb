// SPDX-License-Identifier: MIT

using Robust.Shared.GameStates;

namespace Content.Shared._NigWeb.Religion;

/// <summary>
/// Temporarily hides the player character sprite while the spectral Prie-Dieu prayer and emergence animations play.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class OrdoReturnHiddenComponent : Component
{
    public bool WasVisible = true;
}
