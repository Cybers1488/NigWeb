// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;

namespace Content.Client._NigWeb.Atmosphere;

/// <summary>
/// Manages GrimAtmosphereOverlay (Dead Cells bloom & lighting polish) and
/// WorldAtmosphereParticlesOverlay (corpse flies, green decay mist, light halos, embers, ambient motes).
/// </summary>
public sealed partial class GrimAtmosphereSystem : EntitySystem
{
    [Dependency] private readonly IOverlayManager _overlayMan = default!;
    [Dependency] private readonly IConfigurationManager _cfg = default!;

    private GrimAtmosphereOverlay _overlay = default!;
    private WorldAtmosphereParticlesOverlay _particlesOverlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        Log.Info("[GrimAtmosphereSystem] Initiating Dead Cells atmospheric bloom, grading, and particle systems...");
        _overlay = new GrimAtmosphereOverlay();
        _particlesOverlay = new WorldAtmosphereParticlesOverlay();

        _cfg.OnValueChanged(CCVars.GrimAtmosphere, OnAtmosphereCVarChanged, true);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _particlesOverlay.Update(frameTime);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        Log.Info("[GrimAtmosphereSystem] Shutting down atmospheric overlays...");
        _cfg.UnsubValueChanged(CCVars.GrimAtmosphere, OnAtmosphereCVarChanged);

        if (_overlayMan.HasOverlay<WorldAtmosphereParticlesOverlay>())
            _overlayMan.RemoveOverlay(_particlesOverlay);

        if (_overlayMan.HasOverlay<GrimAtmosphereOverlay>())
            _overlayMan.RemoveOverlay(_overlay);
    }

    private void OnAtmosphereCVarChanged(bool enabled)
    {
        Log.Info($"[GrimAtmosphereSystem] GrimAtmosphere status updated: {enabled}");

        if (enabled)
        {
            if (!_overlayMan.HasOverlay<WorldAtmosphereParticlesOverlay>())
                _overlayMan.AddOverlay(_particlesOverlay);

            if (!_overlayMan.HasOverlay<GrimAtmosphereOverlay>())
                _overlayMan.AddOverlay(_overlay);
        }
        else
        {
            if (_overlayMan.HasOverlay<WorldAtmosphereParticlesOverlay>())
                _overlayMan.RemoveOverlay(_particlesOverlay);

            if (_overlayMan.HasOverlay<GrimAtmosphereOverlay>())
                _overlayMan.RemoveOverlay(_overlay);
        }
    }
}
