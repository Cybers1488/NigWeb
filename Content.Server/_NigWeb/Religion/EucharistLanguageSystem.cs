// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._EinsteinEngines.Language;
using Content.Server.Chat.Managers;
using Content.Shared._EinsteinEngines.Language;
using Content.Shared._EinsteinEngines.Language.Components;
using Content.Shared._EinsteinEngines.Language.Events;
using Content.Shared._NigWeb.Religion;
using Content.Shared._Starlight.CollectiveMind;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Examine;
using Content.Shared.Mind.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._NigWeb.Religion;

/// <summary>
/// Initializes Eucharist traits on LadyFaithful entities:
/// - Grants liturgical Church Latin ("Latina") as default spoken and understood tongue.
/// - Ensures the stomach carries the "Eucharist" metabolizer type.
/// - Links the faithful into the "EucharistCommunion" collective mind (+е / +).
/// </summary>
public sealed class EucharistLanguageSystem : EntitySystem
{
    public static readonly ProtoId<LanguagePrototype> LatinLanguage = "Latina";
    public static readonly ProtoId<CollectiveMindPrototype> EucharistCommunion = "EucharistCommunion";

    [Dependency] private readonly IChatManager _chatManager = default!;
    [Dependency] private readonly CollectiveMindUpdateSystem _collectiveMind = default!;
    [Dependency] private readonly EucharistDietarySystem _dietary = default!;
    [Dependency] private readonly LanguageSystem _language = default!;
    [Dependency] private readonly OrdoReturnAltarSystem _returnAltar = default!;
    [Dependency] private readonly GuardianLadySystem _guardianLady = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LadyFaithfulComponent, ComponentStartup>(OnFaithfulStartup);
        SubscribeLocalEvent<LadyFaithfulComponent, MapInitEvent>(OnFaithfulMapInit, after: [typeof(LanguageSystem), typeof(SharedBodySystem)]);
        SubscribeLocalEvent<LadyFaithfulComponent, DetermineEntityLanguagesEvent>(OnDetermineLanguages);
        SubscribeLocalEvent<LadyFaithfulComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<LadyFaithfulComponent, ExaminedEvent>(OnExamined);
    }

    private void OnFaithfulStartup(Entity<LadyFaithfulComponent> ent, ref ComponentStartup args)
    {
        _dietary.EnsureEucharistMetabolizer(ent.Owner);
        ApplyEucharistTraits(ent.Owner);
        _returnAltar.EnsureReturnAction(ent);
        _guardianLady.EnsureProtectAction(ent);
    }

    private void OnFaithfulMapInit(Entity<LadyFaithfulComponent> ent, ref MapInitEvent args)
    {
        _dietary.EnsureEucharistMetabolizer(ent.Owner);
        ApplyEucharistTraits(ent.Owner);
        _returnAltar.EnsureReturnAction(ent);
        _guardianLady.EnsureProtectAction(ent);
    }

    private void OnDetermineLanguages(Entity<LadyFaithfulComponent> ent, ref DetermineEntityLanguagesEvent args)
    {
        args.SpokenLanguages.Add(LatinLanguage);
        args.UnderstoodLanguages.Add(LatinLanguage);
    }

    private void OnMindAdded(Entity<LadyFaithfulComponent> ent, ref MindAddedMessage args)
    {
        ApplyEucharistTraits(ent.Owner);

        if (ent.Comp.CommunionBriefed || !TryComp<ActorComponent>(ent, out var actor))
            return;

        ent.Comp.CommunionBriefed = true;
        var briefing = Loc.GetString("eucharist-communion-briefing");
        _chatManager.ChatMessageToOne(
            ChatChannel.CollectiveMind,
            briefing,
            briefing,
            EntityUid.Invalid,
            false,
            actor.PlayerSession.Channel);
    }

    private void OnExamined(Entity<LadyFaithfulComponent> ent, ref ExaminedEvent args)
    {
        if (!HasComp<LadyFaithfulComponent>(args.Examiner))
            return;

        args.PushMarkup(Loc.GetString("eucharist-communion-examined"));
    }

    private void ApplyEucharistTraits(EntityUid uid)
    {
        var speaker = EnsureComp<LanguageSpeakerComponent>(uid);
        _language.UpdateEntityLanguages((uid, speaker));
        _language.SetLanguage((uid, speaker), LatinLanguage);

        var mind = EnsureComp<CollectiveMindComponent>(uid);
        mind.Channels.Add(EucharistCommunion);
        mind.DefaultChannel ??= EucharistCommunion;
        _collectiveMind.UpdateCollectiveMind(uid, mind);
    }
}
