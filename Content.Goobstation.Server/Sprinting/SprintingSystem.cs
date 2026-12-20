// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Numerics;
using Content.Goobstation.Shared.Sandevistan;
using Content.Goobstation.Shared.Sprinting;
using Content.Server.Stunnable;
using Content.Shared.Camera;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Jittering;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Sprinting;

public sealed class SprintingSystem : SharedSprintingSystem
{
    [Dependency] private readonly StunSystem _stunSystem = default!;
    [Dependency] private readonly SharedJitteringSystem _jittering = default!;
    [Dependency] private readonly SharedCameraRecoilSystem _recoil = default!;
    [Dependency] private readonly SharedAudioSystem _audioSystem = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly DamageableSystem _damageableSystem = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly StandingStateSystem _standing = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SprinterComponent, StartCollideEvent>(OnCollide);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<ConcussedComponent>();
        while (query.MoveNext(out var uid, out var concussed))
        {
            if (curTime < concussed.EndTime)
                continue;

            RemCompDeferred<ConcussedComponent>(uid);
            RemCompDeferred<KnockedDownComponent>(uid);
            _standing.Stand(uid, force: true);
        }
    }

    private void OnCollide(EntityUid uid, SprinterComponent sprinter, ref StartCollideEvent args)
    {
        if (!sprinter.IsSprinting)
            return;

        if (!args.OurFixture.Hard || !args.OtherFixture.Hard)
            return;

        var otherUid = args.OtherEntity;
        if (otherUid == uid)
            return;

        // Sprinter vs Sprinter collision
        if (TryComp(otherUid, out SprinterComponent? otherSprinter) &&
            (otherSprinter.IsSprinting || HasComp<ActiveSandevistanUserComponent>(otherUid)))
        {
            if (uid.Id < otherUid.Id)
                return;

            _stunSystem.TryKnockdown(uid, sprinter.KnockdownDurationOnInterrupt, false, true);
            _stunSystem.TryKnockdown(otherUid, otherSprinter.KnockdownDurationOnInterrupt, false, true);
        }
    }
}
