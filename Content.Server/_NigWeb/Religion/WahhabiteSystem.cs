// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Common.Speech;
using Content.Server._EinsteinEngines.Language;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.Humanoid;
using Content.Server.Speech.Components;
using Content.Server.Speech.EntitySystems;
using Content.Shared._EinsteinEngines.Language;
using Content.Shared._EinsteinEngines.Language.Components;
using Content.Shared._EinsteinEngines.Language.Events;
using Content.Shared._NigWeb.Radio;
using Content.Shared._NigWeb.Religion;
using Content.Shared.Audio;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Inventory;
using Content.Shared.Mind.Components;
using Content.Shared.Radio.Components;
using Content.Shared.Speech;
using Content.Shared.Speech.Components;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._NigWeb.Religion;

public sealed class WahhabiteSystem : EntitySystem
{
    public static readonly ProtoId<LanguagePrototype> ArabicLanguage = "Arabia";
    private const string WahhabiteEmoteSounds = "WahhabiteMaleHuman";
    private const string DeepTtsVoice = "Arthas";
    private const int ShortMessageThreshold = 24;
    private static readonly TimeSpan SpeechSoundCooldown = TimeSpan.FromSeconds(0.55);

    [Dependency] private readonly IChatManager _chatManager = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly HumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly LanguageSystem _language = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;

    private static readonly ProtoId<SoundCollectionPrototype> TakbirCollection = "WahhabiteTakbirSounds";
    private static readonly ProtoId<SoundCollectionPrototype> ShortChatCollection = "WahhabiteChatShort";
    private static readonly ProtoId<SoundCollectionPrototype> LongChatCollection = "WahhabiteChatLong";

    private ResPath? _lastTakbirPath;
    private ResPath? _lastShortChatPath;
    private ResPath? _lastLongChatPath;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WahhabiteFaithfulComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<WahhabiteFaithfulComponent, MapInitEvent>(OnMapInit, after: [typeof(LanguageSystem)]);
        SubscribeLocalEvent<WahhabiteFaithfulComponent, DetermineEntityLanguagesEvent>(OnDetermineLanguages, after: [typeof(EucharistLanguageSystem)]);
        SubscribeLocalEvent<WahhabiteFaithfulComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<WahhabiteFaithfulComponent, EmoteEvent>(OnEmote, before: [typeof(VocalSystem)]);
        SubscribeLocalEvent<WahhabiteFaithfulComponent, GetEmoteSoundsEvent>(OnGetEmoteSounds);
        SubscribeLocalEvent<WahhabiteFaithfulComponent, GetSpeechSoundEvent>(OnGetSpeechSound);
        SubscribeLocalEvent<WahhabiteFaithfulComponent, EntitySpokeEvent>(OnEntitySpoke);
    }

    private void OnStartup(Entity<WahhabiteFaithfulComponent> ent, ref ComponentStartup args)
    {
        ApplyWahhabiteTraits(ent.Owner);
    }

    private void OnMapInit(Entity<WahhabiteFaithfulComponent> ent, ref MapInitEvent args)
    {
        ApplyWahhabiteTraits(ent.Owner);
    }

    private void OnDetermineLanguages(Entity<WahhabiteFaithfulComponent> ent, ref DetermineEntityLanguagesEvent args)
    {
        args.SpokenLanguages.Add(ArabicLanguage);
        args.UnderstoodLanguages.Add(ArabicLanguage);
        args.SpokenLanguages.Remove(EucharistLanguageSystem.LatinLanguage);
        args.UnderstoodLanguages.Remove(EucharistLanguageSystem.LatinLanguage);
    }

    private void OnMindAdded(Entity<WahhabiteFaithfulComponent> ent, ref MindAddedMessage args)
    {
        ApplyWahhabiteTraits(ent.Owner);

        if (ent.Comp.BriefingSent || !TryComp<ActorComponent>(ent, out var actor))
            return;

        ent.Comp.BriefingSent = true;
        var briefing = Loc.GetString("wahhabitae-briefing");
        _chatManager.ChatMessageToOne(
            ChatChannel.Server,
            briefing,
            briefing,
            EntityUid.Invalid,
            false,
            actor.PlayerSession.Channel);
    }

    private void OnEmote(Entity<WahhabiteFaithfulComponent> ent, ref EmoteEvent args)
    {
        if (args.Handled || args.Emote.ID != "PrayAllah")
            return;

        var sound = PickNonRepeating(TakbirCollection, ref _lastTakbirPath);
        if (sound != null)
        {
            var pitch = _random.NextFloat(0.95f, 1.03f);
            _audio.PlayPvs(sound, ent.Owner, AudioParams.Default.WithPitchScale(pitch).WithVolume(2.5f));
            args.Handled = true;
        }
    }

    private void OnGetEmoteSounds(Entity<WahhabiteFaithfulComponent> ent, ref GetEmoteSoundsEvent args)
    {
        args.EmoteSoundProtoId = WahhabiteEmoteSounds;
        args.Handled = true;
    }

    private void OnGetSpeechSound(Entity<WahhabiteFaithfulComponent> ent, ref GetSpeechSoundEvent args)
    {
        // Suppress generic SS14 speech blip so our sliced Arabic speech clip plays cleanly.
        args.SpeechSoundProtoId = null;
        args.Handled = true;
    }

    private void OnEntitySpoke(Entity<WahhabiteFaithfulComponent> ent, ref EntitySpokeEvent args)
    {
        if (!args.Language.SpeechOverride.RequireSpeech || string.IsNullOrWhiteSpace(args.Message))
            return;

        // Radio chatter has its own dirty TX audio in WahhabiteRadioSystem.
        if (args.Channel != null || HasActiveWahhabiteRadio(ent.Owner))
            return;

        var now = _timing.CurTime;
        if (now - ent.Comp.LastSpeechSoundTime < SpeechSoundCooldown)
            return;

        ent.Comp.LastSpeechSoundTime = now;

        var sound = args.Message.Trim().Length <= ShortMessageThreshold
            ? PickNonRepeating(ShortChatCollection, ref _lastShortChatPath)
            : PickNonRepeating(LongChatCollection, ref _lastLongChatPath);

        if (sound == null)
            return;

        var pitch = _random.NextFloat(0.95f, 1.03f);
        var volume = args.IsWhisper ? -3f : 1.5f;
        _audio.PlayPvs(sound, ent.Owner, AudioParams.Default.WithPitchScale(pitch).WithVolume(volume));
    }

    public SoundPathSpecifier? PickNonRepeating(ProtoId<SoundCollectionPrototype> colId, ref ResPath? lastPath)
    {
        if (!_proto.Resolve(colId, out var col) || col.PickFiles.Count == 0)
            return null;

        if (col.PickFiles.Count == 1)
        {
            lastPath = col.PickFiles[0];
            return new SoundPathSpecifier(lastPath.Value);
        }

        var candidates = new List<ResPath>(col.PickFiles.Count);
        foreach (var file in col.PickFiles)
        {
            if (file != lastPath)
                candidates.Add(file);
        }

        var chosen = _random.Pick(candidates.Count > 0 ? candidates : col.PickFiles);
        lastPath = chosen;
        return new SoundPathSpecifier(chosen);
    }

    private bool HasActiveWahhabiteRadio(EntityUid uid)
    {
        foreach (var held in _hands.EnumerateHeld(uid))
        {
            if (HasComp<WahhabiteRadioComponent>(held)
                && TryComp<RadioMicrophoneComponent>(held, out var mic)
                && mic.Enabled)
            {
                return true;
            }
        }

        if (_inventory.TryGetContainerSlotEnumerator(uid, out var enumerator))
        {
            while (enumerator.MoveNext(out var slot))
            {
                if (slot.ContainedEntity is { } item
                    && HasComp<WahhabiteRadioComponent>(item)
                    && TryComp<RadioMicrophoneComponent>(item, out var mic)
                    && mic.Enabled)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public void ApplyWahhabiteTraits(EntityUid uid)
    {
        var speaker = EnsureComp<LanguageSpeakerComponent>(uid);
        _language.UpdateEntityLanguages((uid, speaker));
        _language.SetLanguage((uid, speaker), ArabicLanguage);

        if (TryComp<SpeechComponent>(uid, out var speech))
        {
            speech.AudioParams = speech.AudioParams.WithPitchScale(0.78f).WithVolume(1.5f);
            Dirty(uid, speech);
        }

        if (TryComp<VocalComponent>(uid, out var vocal) && _proto.HasIndex<EmoteSoundsPrototype>(WahhabiteEmoteSounds))
        {
            vocal.EmoteSounds = WahhabiteEmoteSounds;
        }

        if (TryComp<HumanoidAppearanceComponent>(uid, out var humanoid))
        {
            _humanoid.SetTTSVoice(uid, DeepTtsVoice, humanoid);
        }
    }
}
