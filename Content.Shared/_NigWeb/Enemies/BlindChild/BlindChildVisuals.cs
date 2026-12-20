// SPDX-License-Identifier: MIT

using Robust.Shared.Serialization;

namespace Content.Shared._NigWeb.Enemies.BlindChild;

[Serializable, NetSerializable]
public enum BlindChildVisuals : byte
{
    State,
}

[Serializable, NetSerializable]
public enum BlindChildState : byte
{
    Idle,
    Blessing,
    CastAnticipation,
    Wailing,
    Recovery,
    Dying,
    Dead,
}
