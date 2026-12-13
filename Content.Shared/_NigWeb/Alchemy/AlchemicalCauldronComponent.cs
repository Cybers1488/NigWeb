// SPDX-License-Identifier: MIT

using Robust.Shared.GameStates;

namespace Content.Shared._NigWeb.Alchemy;

/// <summary>
/// Marks an alchemical cauldron so wielders of bottles or beakers can draw brewed reagents via verb even into partially filled vessels.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AlchemicalCauldronComponent : Component
{
}
