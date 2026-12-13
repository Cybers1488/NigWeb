// SPDX-License-Identifier: MIT

using System;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Timing;

namespace Content.Client._NigWeb.Religion;

/// <summary>
/// Brief luminous prayer-blue screen flash shown to the caster as they teleport to the Prie-Dieu altar.
/// </summary>
public sealed partial class OrdoReturnFlashOverlay : Overlay
{
    [Dependency] private readonly IGameTiming _timing = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    private TimeSpan _startTime;
    private TimeSpan _duration;
    private bool _active;

    public OrdoReturnFlashOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = 65;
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

        float alpha;
        const float peakIn = 0.18f;
        const float holdEnd = 0.30f;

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

        var finalAlpha = Math.Clamp(alpha * 0.92f, 0f, 0.92f);
        if (finalAlpha <= 0.005f)
            return;

        // Luminous cerulean-cyan matching RegresoAPuerto-Prayer_12 (#BEE5E5 / #73D1EB)
        args.WorldHandle.DrawRect(args.WorldBounds, new Color(0.45f, 0.82f, 0.92f, finalAlpha));
    }
}
