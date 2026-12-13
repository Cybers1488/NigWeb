// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._NigWeb.Religion;
using Content.Server.Radio;
using Content.Server.Radio.EntitySystems;
using Content.Shared._NigWeb.Radio;
using Content.Shared._NigWeb.Religion;
using Content.Shared.Audio;
using Content.Shared.Chat;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Speech;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._NigWeb.Radio;

public sealed class WahhabiteRadioSystem : EntitySystem
{
    private const int ShortRadioThreshold = 24;
    private const float LocalRadioOverlapRange = 5f;
    private static readonly TimeSpan RadioSoundCooldown = TimeSpan.FromSeconds(0.5);

    private static readonly ProtoId<SoundCollectionPrototype> ShortRadioCollection = "WahhabiteRadioShort";
    private static readonly ProtoId<SoundCollectionPrototype> LongRadioCollection = "WahhabiteRadioLong";

    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly RadioSystem _radio = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedRadioDeviceSystem _radioDevice = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly WahhabiteSystem _wahhabite = default!;

    private ResPath? _lastShortRadioPath;
    private ResPath? _lastLongRadioPath;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WahhabiteFaithfulComponent, GetDefaultRadioChannelEvent>(OnGetDefaultChannel);
        SubscribeLocalEvent<EntitySpokeEvent>(OnEntitySpoke, before: [typeof(HeadsetSystem)]);
        SubscribeLocalEvent<WahhabiteRadioComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<WahhabiteRadioComponent, ListenEvent>(OnRadioListen);
        SubscribeLocalEvent<WahhabiteRadioComponent, RadioReceiveEvent>(OnRadioReceive);
    }

    private void OnGetDefaultChannel(Entity<WahhabiteFaithfulComponent> ent, ref GetDefaultRadioChannelEvent args)
    {
        if (FindWahhabiteRadio(ent.Owner) is { } radio)
            args.Channel ??= radio.Comp.Channel;
    }

    private void OnUseInHand(Entity<WahhabiteRadioComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        _radioDevice.ToggleRadioMicrophone(ent.Owner, args.User);
        args.Handled = true;
    }

    private void OnEntitySpoke(EntitySpokeEvent args)
    {
        if (args.Channel == null)
            return;

        var radio = FindWahhabiteRadio(args.Source);
        if (radio == null)
            return;

        var targetChannelId = args.Channel.ID;
        if (targetChannelId == SharedChatSystem.CommonChannel || targetChannelId == radio.Value.Comp.Channel)
        {
            if (!_proto.Resolve(radio.Value.Comp.Channel, out var wahhabiteChannel))
                return;

            PlayRadioAudio(radio.Value, args.Source, args.Message.Length);
            _radio.SendRadioMessage(args.Source, args.Message, wahhabiteChannel, radio.Value.Owner);
            args.Channel = null;
        }
    }

    private void OnRadioListen(Entity<WahhabiteRadioComponent> ent, ref ListenEvent args)
    {
        if (HasComp<RadioSpeakerComponent>(args.Source))
            return;

        PlayRadioAudio(ent, ent.Owner, args.Message.Length);
    }

    private void OnRadioReceive(Entity<WahhabiteRadioComponent> ent, ref RadioReceiveEvent args)
    {
        if (args.RadioSource == ent.Owner)
            return;

        // Avoid stacked audio if receiver is standing right beside the transmitting radio.
        if (TryComp<TransformComponent>(ent.Owner, out var rxXform)
            && TryComp<TransformComponent>(args.RadioSource, out var txXform)
            && rxXform.MapID == txXform.MapID)
        {
            var distSq = (_transform.GetWorldPosition(rxXform) - _transform.GetWorldPosition(txXform)).LengthSquared();
            if (distSq <= LocalRadioOverlapRange * LocalRadioOverlapRange)
                return;
        }

        PlayRadioAudio(ent, ent.Owner, args.OriginalChatMsg.Message.Length);
    }

    private void PlayRadioAudio(Entity<WahhabiteRadioComponent> radio, EntityUid soundSource, int messageLength)
    {
        var now = _timing.CurTime;
        if (now - radio.Comp.LastRadioSoundTime < RadioSoundCooldown)
            return;

        radio.Comp.LastRadioSoundTime = now;

        SoundSpecifier? sound = messageLength <= ShortRadioThreshold
            ? _wahhabite.PickNonRepeating(ShortRadioCollection, ref _lastShortRadioPath) ?? radio.Comp.ShortTxSound
            : _wahhabite.PickNonRepeating(LongRadioCollection, ref _lastLongRadioPath) ?? radio.Comp.LongTxSound;

        var pitch = _random.NextFloat(0.94f, 1.03f);
        _audio.PlayPvs(sound, soundSource, AudioParams.Default.WithPitchScale(pitch).WithVolume(1.5f));
    }

    private Entity<WahhabiteRadioComponent>? FindWahhabiteRadio(EntityUid holder)
    {
        foreach (var held in _hands.EnumerateHeld(holder))
        {
            if (TryComp<WahhabiteRadioComponent>(held, out var radio))
                return (held, radio);
        }

        if (_inventory.TryGetContainerSlotEnumerator(holder, out var enumerator))
        {
            while (enumerator.MoveNext(out var slot))
            {
                if (slot.ContainedEntity is { } item && TryComp<WahhabiteRadioComponent>(item, out var radio))
                    return (item, radio);
            }
        }

        return null;
    }
}
