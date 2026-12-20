// SPDX-License-Identifier: MIT

using Robust.Shared.GameStates;

namespace Content.Shared._NigWeb.Enemies.BlindChild;

/// <summary>
/// Marks thorny razor projectiles launched by the Blindfolded Child of Allah so they
/// pass cleanly through Wahhabite warriors without friendly fire.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BlindChildThornProjectileComponent : Component;
