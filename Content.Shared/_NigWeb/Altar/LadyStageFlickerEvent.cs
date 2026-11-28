// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared._NigWeb.Altar;

/// <summary>
/// Sent to nearby viewers with line-of-sight when Mater Carnificinae sheds her skin into a new stage.
/// Briefly dips their viewport into darkness to mask the stage transition cleanly.
/// </summary>
[Serializable, NetSerializable]
public sealed class LadyStageFlickerEvent : EntityEventArgs
{
    public float Duration;

    public LadyStageFlickerEvent(float duration = 0.85f)
    {
        Duration = duration;
    }
}
