// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Robust.Client.Player;
using Robust.Shared.Console;
using Robust.Shared.Map;

namespace Content.Client._NigWeb.Nuke;

public sealed class HotlineNukeClientCommand : IConsoleCommand
{
    public string Command => "nukeblast_client";
    public string Description => "Triggers the Hotline Miami nuclear explosion cinematic locally for testing (optional: east/west/center).";
    public string Help => "nukeblast_client [east/west/center]";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var playerMan = IoCManager.Resolve<IPlayerManager>();
        var entMan = IoCManager.Resolve<IEntityManager>();
        var xformSys = entMan.System<SharedTransformSystem>();
        var sys = entMan.System<HotlineNukeSystem>();

        MapCoordinates? mapCoords = null;
        if (playerMan.LocalSession?.AttachedEntity is { } playerEnt)
        {
            var pCoords = xformSys.GetMapCoordinates(playerEnt);
            if (args.Length > 0 && args[0].ToLowerInvariant() == "east")
            {
                mapCoords = new MapCoordinates(pCoords.Position + new Vector2(16f, 0f), pCoords.MapId);
            }
            else if (args.Length > 0 && args[0].ToLowerInvariant() == "west")
            {
                mapCoords = new MapCoordinates(pCoords.Position + new Vector2(-16f, 0f), pCoords.MapId);
            }
            else
            {
                mapCoords = pCoords;
            }
        }

        sys.TriggerCinematic(mapCoords);
        shell.WriteLine("Hotline Miami nuclear blast triggered locally.");
    }
}
