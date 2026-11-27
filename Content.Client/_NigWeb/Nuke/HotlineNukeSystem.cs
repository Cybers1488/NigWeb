// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._NigWeb.Nuke;
using Robust.Client.Graphics;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client._NigWeb.Nuke;

public sealed class HotlineNukeSystem : EntitySystem
{
    [Dependency] private readonly IOverlayManager _overlayManager = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;

    private HotlineNukeOverlay _overlay = default!;

    public static bool IsCinematicActive;

    public override void Initialize()
    {
        base.Initialize();

        _overlay = new HotlineNukeOverlay();
        _overlayManager.AddOverlay(_overlay);

        SubscribeNetworkEvent<NukeDetonationCinematicEvent>(OnNukeDetonation);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlayManager.RemoveOverlay(_overlay);
        IsCinematicActive = false;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_overlay.IsActive)
        {
            IsCinematicActive = true;
        }
        else if (IsCinematicActive)
        {
            IsCinematicActive = false;
        }
    }

    private void OnNukeDetonation(NukeDetonationCinematicEvent ev)
    {
        TriggerCinematic(ev.Coordinates);
    }

    public void TriggerCinematic(MapCoordinates? coordinates = null)
    {
        _overlay.StartTime = _timing.RealTime.TotalSeconds;
        _overlay.Epicenter = coordinates;
        _overlay.IsActive = true;
        IsCinematicActive = true;

        _audio.PlayGlobal(
            "/Audio/_NigWeb/Nuke/nuclear_blast.ogg",
            Filter.Local(),
            false,
            AudioParams.Default.WithVolume(5.0f));
    }
}
