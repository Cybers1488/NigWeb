// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._NigWeb.Religion;

[Serializable, NetSerializable]
public sealed partial class DrinkBloodFromBodyDoAfterEvent : SimpleDoAfterEvent
{
}

[Serializable, NetSerializable]
public sealed partial class EatCorpseFleshDoAfterEvent : SimpleDoAfterEvent
{
}
