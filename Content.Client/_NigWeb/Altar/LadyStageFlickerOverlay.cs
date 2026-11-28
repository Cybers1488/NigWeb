// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Timing;

namespace Content.Client._NigWeb.Altar;

/// <summary>
/// Brief dark screen flicker shown to nearby viewers witnessing Mater Carnificinae shed her skin.
/// Masks the stage sprite transition smoothly without obscuring HUD or chat.
/// </summary>
public sealed partial class LadyStageFlickerOverlay : Overlay
{
    [Dependency] private readonly IGameTiming _timing = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    private TimeSpan _startTime;
    private TimeSpan _duration;
    private bool _active;

    public LadyStageFlickerOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = 60;
    }

    public void Trigger(float durationSeconds)
    {
        _startTime = _timing.RealTime;
        _duration = TimeSpan.FromSeconds(Math.Max(0.25f, durationSeconds));
        _active = true;
    }

    public void Reset()
    {
        _active = false;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (!_active)
            return false;

        if (_timing.RealTime - _startTime >= _duration)
        {
            _active = false;
            return false;
        }

        return true;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var elapsed = (float) (_timing.RealTime - _startTime).TotalSeconds;
        var total = (float) _duration.TotalSeconds;
        var t = Math.Clamp(elapsed / total, 0f, 1f);

        // Quick plunge into darkness peaking around t = 0.21 (~0.18s) so the sprite swap happens under cover,
        // followed by a smooth fade back out.
        float alpha;
        const float peakIn = 0.16f;
        const float holdEnd = 0.26f;

        if (t < peakIn)
        {
            var k = t / peakIn;
            alpha = k * k * (3f - 2f * k);
        }
        else if (t < holdEnd)
        {
            alpha = 1f;
        }
        else
        {
            var k = (t - holdEnd) / (1f - holdEnd);
            var inv = 1f - k;
            alpha = inv * inv;
        }

        var finalAlpha = Math.Clamp(alpha * 0.90f, 0f, 0.90f);
        if (finalAlpha <= 0.005f)
            return;

        args.WorldHandle.DrawRect(args.WorldBounds, new Color(0f, 0f, 0f, finalAlpha));
    }
}
