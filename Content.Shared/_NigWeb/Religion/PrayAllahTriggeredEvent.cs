// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._NigWeb.Religion;

/// <summary>
/// Raised server-side whenever a Wahhabite warrior performs the PrayAllah emote.
/// </summary>
public sealed class PrayAllahTriggeredEvent : EntityEventArgs
{
    public EntityUid Performer { get; }

    public PrayAllahTriggeredEvent(EntityUid performer)
    {
        Performer = performer;
    }
}
