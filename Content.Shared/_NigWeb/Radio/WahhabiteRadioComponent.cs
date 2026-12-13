// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Radio;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._NigWeb.Radio;

/// <summary>
/// Handheld Lifeweb field radio carried in pocket/hand. Transmits on its configured channel
/// with coarse radio squelch + Arabic speech fragments on broadcast/receive.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class WahhabiteRadioComponent : Component
{
    [DataField]
    public ProtoId<RadioChannelPrototype> Channel = "Wahhabitae";

    [DataField]
    public SoundSpecifier ShortTxSound = new SoundCollectionSpecifier("WahhabiteRadioShort");

    [DataField]
    public SoundSpecifier LongTxSound = new SoundCollectionSpecifier("WahhabiteRadioLong");

    [ViewVariables]
    public TimeSpan LastRadioSoundTime;
}
