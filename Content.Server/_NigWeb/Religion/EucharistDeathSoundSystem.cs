// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._NigWeb.Religion;
using Content.Shared.Mobs;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;

namespace Content.Server._NigWeb.Religion;

/// <summary>
/// Plays a global death signal audible only to members of the Eucharist (LadyFaithful)
/// whenever a fellow Eucharist dies (transitioning into Dead, never on Critical).
/// </summary>
public sealed class EucharistDeathSoundSystem : EntitySystem
{
    [Dependency] private readonly SharedAudioSystem _audio = default!;

    private static readonly SoundSpecifier DeathSignalSound = new SoundCollectionSpecifier("EucharistDeathSounds");

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LadyFaithfulComponent, MobStateChangedEvent>(OnEucharistMobStateChanged);
    }

    private void OnEucharistMobStateChanged(EntityUid uid, LadyFaithfulComponent component, MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || args.OldMobState == MobState.Dead)
            return;

        var filter = Filter.Empty().AddWhereAttachedEntity(ent => HasComp<LadyFaithfulComponent>(ent));
        if (filter.Count == 0)
            return;

        _audio.PlayGlobal(DeathSignalSound, filter, false, AudioParams.Default.WithVolume(-2f));
    }
}
