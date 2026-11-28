// SPDX-License-Identifier: MIT

using System.Numerics;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._NigWeb.Audio;

/// <summary>
/// Marks the desert shrine music zone and configures the smooth crossfade
/// between the shrine interior track and the custom desert planet track.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class DesertPlanetMusicComponent : Component
{
    [DataField, AutoNetworkedField]
    public SoundSpecifier ShrineSound = new SoundPathSpecifier("/Audio/_NigWeb/Ambience/more_disturbance.ogg");

    [DataField, AutoNetworkedField]
    public SoundSpecifier PlanetSound = new SoundPathSpecifier("/Audio/_NigWeb/Ambience/cog_wheel_machinery.ogg");

    [DataField, AutoNetworkedField]
    public List<SoundSpecifier> ExtraPlanetSounds = new()
    {
        new SoundPathSpecifier("/Audio/_NigWeb/Ambience/my_lonely_brain.ogg"),
    };

    [DataField, AutoNetworkedField]
    public Vector2 ShrineOffsetMin = new(-11.2f, -13.5f);

    [DataField, AutoNetworkedField]
    public Vector2 ShrineOffsetMax = new(18.5f, 14.5f);

    [DataField, AutoNetworkedField]
    public float ShrineVolume = -10.0f;

    [DataField, AutoNetworkedField]
    public float PlanetVolume = -10.0f;

    [DataField, AutoNetworkedField]
    public float FadeDuration = 3.0f;
}
