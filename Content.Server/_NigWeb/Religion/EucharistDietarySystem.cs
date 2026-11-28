// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Maths.FixedPoint;
using Content.Server._NigWeb.BloodSplatter;
using Content.Server.Body.Components;
using Content.Server.Popups;
using Content.Shared._NigWeb.Religion;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Kitchen.Components;
using Content.Shared.Medical;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Verbs;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Server._NigWeb.Religion;

/// <summary>
/// Implements the blood-and-flesh dietary biology of the Eucharist (LadyFaithful):
/// - Stomachs carry the "Eucharist" metabolizer type alongside "Human".
/// - Reject water (no hydration, triggers nausea/vomiting/poison).
/// - Gain hunger when eating human torsos, body parts, and corpses.
/// - Can drink blood directly from downed/crit/dead human bodies and severed bloody parts.
/// </summary>
public sealed partial class EucharistDietarySystem : EntitySystem
{
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedBodySystem _body = default!;
    [Dependency] private readonly BloodSplatterSystem _bloodSplatter = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly HungerSystem _hunger = default!;
    [Dependency] private readonly IngestionSystem _ingestion = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private readonly StandingStateSystem _standing = default!;
    [Dependency] private readonly ThirstSystem _thirst = default!;
    [Dependency] private readonly VomitSystem _vomit = default!;

    private const float MaxInteractRange = 1.5f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LadyFaithfulComponent, IngestingEvent>(OnEucharistIngesting);

        SubscribeLocalEvent<LadyFaithfulComponent, DrinkBloodFromBodyDoAfterEvent>(OnDrinkBloodDoAfter);
        SubscribeLocalEvent<LadyFaithfulComponent, EatCorpseFleshDoAfterEvent>(OnEatCorpseDoAfter);

        SubscribeLocalEvent<BloodstreamComponent, GetVerbsEvent<AlternativeVerb>>(AddDrinkBloodBodyVerb);
        SubscribeLocalEvent<BodyComponent, GetVerbsEvent<AlternativeVerb>>(AddEatCorpseVerb);
        SubscribeLocalEvent<BodyPartComponent, GetVerbsEvent<AlternativeVerb>>(AddDrinkBloodPartVerb);
    }

    public void EnsureEucharistMetabolizer(EntityUid uid)
    {
        if (!_body.TryGetBodyOrganEntityComps<MetabolizerComponent>(uid, out var metabolizers))
            return;

        foreach (var metab in metabolizers)
        {
            metab.Comp1.MetabolizerTypes ??= new();
            metab.Comp1.MetabolizerTypes.Add("Eucharist");
        }
    }

    private void OnEucharistIngesting(Entity<LadyFaithfulComponent> ent, ref IngestingEvent args)
    {
        // Reject water on ingestion immediately
        var waterQty = args.Split.GetTotalPrototypeQuantity("Water");
        if (waterQty > FixedPoint2.Zero)
        {
            _popup.PopupEntity("Вода обжигает нутро! Плоть отвергает обычную воду — нужна лишь кровь!", ent.Owner, ent.Owner, PopupType.MediumCaution);

            var dmg = new DamageSpecifier();
            var poisonAmt = Math.Clamp(waterQty.Float() * 0.5f, 1.5f, 5.0f);
            dmg.DamageDict.Add("Poison", poisonAmt);
            _damageable.TryChangeDamage(ent.Owner, dmg, ignoreResistances: true);

            if (waterQty >= FixedPoint2.New(2))
                _vomit.Vomit(ent.Owner, -20f, -5f);
        }

        // Extra satiation when eating large human torso chunks directly via EdibleComponent
        if (TryComp<BodyPartComponent>(args.Food, out var part) &&
            (part.PartType == BodyPartType.Chest || part.PartType == BodyPartType.Groin))
        {
            _hunger.ModifyHunger(ent.Owner, 25f);
            if (!HasComp<EucharistDrainedPartComponent>(args.Food) &&
                TryComp<ThirstComponent>(ent.Owner, out var thirst))
            {
                _thirst.ModifyThirst(ent.Owner, thirst, 10f);
            }
        }
    }

    private void AddDrinkBloodBodyVerb(Entity<BloodstreamComponent> target, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || args.User == target.Owner)
            return;

        if (!HasComp<LadyFaithfulComponent>(args.User))
            return;

        if (!CanDrinkBloodFromBody(args.User, target.Owner, target.Comp))
            return;

        var user = args.User;
        var targetUid = target.Owner;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = "Пить кровь из тела",
            Priority = 5,
            Act = () => StartDrinkBloodDoAfter(user, targetUid)
        });
    }

    private void AddDrinkBloodPartVerb(Entity<BodyPartComponent> target, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || args.User == target.Owner)
            return;

        if (!HasComp<LadyFaithfulComponent>(args.User))
            return;

        if (HasComp<EucharistDrainedPartComponent>(target.Owner))
            return;

        if (!TryComp<ExtractableComponent>(target.Owner, out var extractable) || extractable.JuiceSolution == null)
            return;

        if (extractable.JuiceSolution.GetTotalPrototypeQuantity("Blood") <= FixedPoint2.Zero)
            return;

        var user = args.User;
        var targetUid = target.Owner;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = "Выпить кровь",
            Priority = 5,
            Act = () => StartDrinkBloodDoAfter(user, targetUid, 1.4f)
        });
    }

    private void AddEatCorpseVerb(Entity<BodyComponent> target, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || args.User == target.Owner)
            return;

        if (!HasComp<LadyFaithfulComponent>(args.User))
            return;

        if (!HasComp<HumanoidAppearanceComponent>(target.Owner))
            return;

        if (!_mobState.IsDead(target.Owner))
            return;

        if (HasComp<CorpseFleshDepletedComponent>(target.Owner))
            return;

        var user = args.User;
        var targetUid = target.Owner;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = "Пожрать плоть с туловища",
            Priority = 4,
            Act = () => StartEatCorpseDoAfter(user, targetUid)
        });
    }

    private bool CanDrinkBloodFromBody(EntityUid user, EntityUid target, BloodstreamComponent bloodstream)
    {
        if (!HasComp<HumanoidAppearanceComponent>(target))
            return false;

        var isHelpless = !_mobState.IsAlive(target)
                         || _standing.IsDown(target)
                         || (TryComp<BuckleComponent>(target, out var buckle) && buckle.Buckled);

        if (!isHelpless)
            return false;

        if (!HasBloodAvailable(target, bloodstream))
            return false;

        return true;
    }

    private bool HasBloodAvailable(EntityUid target, BloodstreamComponent bloodstream)
    {
        if (!_solutionContainer.ResolveSolution(target, bloodstream.BloodSolutionName, ref bloodstream.BloodSolution, out var bloodSol))
            return false;

        return bloodSol.GetTotalPrototypeQuantity("Blood") > FixedPoint2.Zero;
    }

    private void StartDrinkBloodDoAfter(EntityUid user, EntityUid target, float seconds = 1.8f)
    {
        if (!_ingestion.HasMouthAvailable(user, user))
            return;

        var doAfterArgs = new DoAfterArgs(EntityManager, user, TimeSpan.FromSeconds(seconds), new DrinkBloodFromBodyDoAfterEvent(), user, target: target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DistanceThreshold = MaxInteractRange,
            NeedHand = false,
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
    }

    private void StartEatCorpseDoAfter(EntityUid user, EntityUid target)
    {
        if (!_ingestion.HasMouthAvailable(user, user))
            return;

        var doAfterArgs = new DoAfterArgs(EntityManager, user, TimeSpan.FromSeconds(2.5), new EatCorpseFleshDoAfterEvent(), user, target: target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DistanceThreshold = MaxInteractRange,
            NeedHand = false,
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
    }

    private void OnDrinkBloodDoAfter(Entity<LadyFaithfulComponent> ent, ref DrinkBloodFromBodyDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        if (!_ingestion.HasMouthAvailable(ent.Owner, ent.Owner))
            return;

        // 1. Drinking straight from a human body's bloodstream
        if (TryComp<BloodstreamComponent>(target, out var bloodstream))
        {
            if (!CanDrinkBloodFromBody(ent.Owner, target, bloodstream))
                return;

            if (!_solutionContainer.ResolveSolution(target, bloodstream.BloodSolutionName, ref bloodstream.BloodSolution, out var bloodSol))
                return;

            var availBlood = bloodSol.GetTotalPrototypeQuantity("Blood");
            if (availBlood <= FixedPoint2.Zero)
            {
                _popup.PopupEntity("В этом теле почти не осталось крови.", target, ent.Owner, PopupType.SmallCaution);
                return;
            }

            var drainAmount = FixedPoint2.Min(availBlood, FixedPoint2.New(30));
            _solutionContainer.RemoveReagent(bloodstream.BloodSolution.Value, "Blood", drainAmount);

            var ratio = drainAmount.Float() / 30f;
            if (TryComp<ThirstComponent>(ent.Owner, out var thirst))
                _thirst.ModifyThirst(ent.Owner, thirst, 50f * ratio);

            _hunger.ModifyHunger(ent.Owner, 25f * ratio);
            _audio.PlayPvs("/Audio/Items/drink.ogg", ent.Owner);
            _bloodSplatter.SplatterBlood(target, bloodstream, 1, 0.8f, false);
            _popup.PopupEntity("Вы жадно пьете теплую кровь прямо из туловища!", ent.Owner, ent.Owner, PopupType.Medium);

            args.Handled = true;
            return;
        }

        // 2. Drinking blood directly from a severed body part (chest/groin/limb)
        if (TryComp<BodyPartComponent>(target, out _) &&
            !HasComp<EucharistDrainedPartComponent>(target) &&
            TryComp<ExtractableComponent>(target, out var extractable) &&
            extractable.JuiceSolution != null)
        {
            var bloodQty = extractable.JuiceSolution.GetTotalPrototypeQuantity("Blood");
            if (bloodQty <= FixedPoint2.Zero)
                return;

            EnsureComp<EucharistDrainedPartComponent>(target);

            var ratio = MathF.Min(bloodQty.Float() / 20f, 1.5f);
            if (TryComp<ThirstComponent>(ent.Owner, out var thirst))
                _thirst.ModifyThirst(ent.Owner, thirst, 30f * ratio);

            _hunger.ModifyHunger(ent.Owner, 15f * ratio);
            _audio.PlayPvs("/Audio/Items/drink.ogg", ent.Owner);
            _popup.PopupEntity("Вы выпиваете застывающую кровь из плоти!", ent.Owner, ent.Owner, PopupType.Medium);

            args.Handled = true;
        }
    }

    private void OnEatCorpseDoAfter(Entity<LadyFaithfulComponent> ent, ref EatCorpseFleshDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        if (!_mobState.IsDead(target) || HasComp<CorpseFleshDepletedComponent>(target))
            return;

        if (!_ingestion.HasMouthAvailable(ent.Owner, ent.Owner))
            return;

        var fleshComp = EnsureComp<CorpseFleshRemainingComponent>(target);
        fleshComp.BitesRemaining--;
        if (fleshComp.BitesRemaining <= 0)
            EnsureComp<CorpseFleshDepletedComponent>(target);

        var dmg = new DamageSpecifier();
        dmg.DamageDict.Add("Slash", 18);
        _damageable.TryChangeDamage(target, dmg, ignoreResistances: true);

        if (TryComp<BloodstreamComponent>(target, out var bloodstream))
            _bloodSplatter.SplatterBlood(target, bloodstream, 2, 1.0f, false);

        _hunger.ModifyHunger(ent.Owner, 45f);
        if (TryComp<ThirstComponent>(ent.Owner, out var thirst))
            _thirst.ModifyThirst(ent.Owner, thirst, 10f);

        _audio.PlayPvs("/Audio/_NigWeb/Blood/squelch1.ogg", target);
        _popup.PopupEntity("Вы рвете зубами плоть туловища и насыщаетесь!", ent.Owner, ent.Owner, PopupType.Medium);
        args.Handled = true;
    }

    [RegisterComponent]
    private sealed partial class CorpseFleshRemainingComponent : Component
    {
        public int BitesRemaining = 4;
    }

    [RegisterComponent]
    private sealed partial class CorpseFleshDepletedComponent : Component
    {
    }

    [RegisterComponent]
    private sealed partial class EucharistDrainedPartComponent : Component
    {
    }
}
