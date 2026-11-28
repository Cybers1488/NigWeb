// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;

namespace Content.Shared._NigWeb.Religion;

/// <summary>
/// Marks an entity as the Chalice Bearer (Calycifer) of Ordo Carnis Truncatae.
/// Only entities with this component may perform offerings to Calix Carnificinae and Mater Carnificinae.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ChaliceBearerComponent : Component
{
}
