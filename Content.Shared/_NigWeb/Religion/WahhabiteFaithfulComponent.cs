// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;

namespace Content.Shared._NigWeb.Religion;

/// <summary>
/// Marks a warrior of Wahhabitae: speaks Arabia by default, hears/uses Allah prayer emotes,
/// plays Arabic voice clips on chat, and never sees Church Lady prayers.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class WahhabiteFaithfulComponent : Component
{
    [ViewVariables]
    public bool BriefingSent;

    [ViewVariables]
    public TimeSpan LastSpeechSoundTime;
}
