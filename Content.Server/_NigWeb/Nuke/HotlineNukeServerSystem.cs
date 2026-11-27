// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._NigWeb.Nuke;
using Robust.Shared.Map;

namespace Content.Server._NigWeb.Nuke;

public sealed class HotlineNukeServerSystem : EntitySystem
{
    public void BroadcastDetonation(MapCoordinates coordinates)
    {
        RaiseNetworkEvent(new NukeDetonationCinematicEvent(coordinates));
    }
}
