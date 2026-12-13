// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Server._NigWeb.Religion;
using Content.Server.Access.Systems;
using Content.Server.Humanoid;
using Content.Shared._NigWeb.Religion;
using Content.Shared.Access.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.PDA;
using Content.Shared.Roles;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._NigWeb.Roles;

/// <summary>
/// Принудительно задает бойцам Wahhabitae русско-арабское имя, темную кожу, короткую стрижку и длинную бороду.
/// </summary>
public sealed partial class WahhabitePresetSpecial : JobSpecial
{
    private static readonly string[] ArabicRussianNames =
    [
        "Рашид аль-Хаким",
        "Тарик ибн Зайд",
        "Халид аль-Багдади",
        "Умар ибн аль-Хаттаб",
        "Саид аль-Масри",
        "Юсуф аль-Кураши",
        "Ибрагим ибн Мансур",
        "Закир аль-Кахтани",
        "Абдуллах ас-Садик",
        "Мухаммад аль-Фатих",
        "Сулейман аль-Хасани",
        "Мансур ад-Дин",
        "Ясир ибн Салих",
        "Билал аль-Хабаши",
        "Амир аль-Фарук",
        "Хамза ибн Тамир",
        "Зайд аль-Мухтар",
        "Исмаил ар-Рашид",
        "Камиль аль-Джазири",
        "Фарис аль-Гарби",
        "Надир ибн Валид",
        "Джамаль аш-Шами",
        "Рафик аль-Махди",
        "Хасан аль-Басри",
    ];

    private static readonly string[] ShortHairMarkings =
    [
        "HumanHairBuzzcut",
        "HumanHairCrewcut",
        "HumanHairCrewcut2",
        "HumanHairShaved",
        "HumanHairShorthair2",
        "HumanHairShorthair3",
    ];

    private static readonly float[] DarkSkinTones =
    [
        74f,
        78f,
        82f,
        85f,
    ];

    private static readonly Color[] DarkHairColors =
    [
        Color.FromHex("#14100E"),
        Color.FromHex("#1A1411"),
        Color.FromHex("#1F1815"),
    ];

    [DataField]
    public string FacialHair = "HumanFacialHairLongbeard";

    public override void AfterEquip(EntityUid mob)
    {
        var entMan = IoCManager.Resolve<IEntityManager>();
        var protoMan = IoCManager.Resolve<IPrototypeManager>();
        var random = IoCManager.Resolve<IRobustRandom>();

        var metaSystem = entMan.System<MetaDataSystem>();
        var humanoidSystem = entMan.System<HumanoidAppearanceSystem>();
        var inventorySystem = entMan.System<InventorySystem>();
        var cardSystem = entMan.System<IdCardSystem>();
        var identitySystem = entMan.System<IdentitySystem>();

        var selectedName = random.Pick(ArabicRussianNames);
        metaSystem.SetEntityName(mob, selectedName);

        if (inventorySystem.TryGetSlotEntity(mob, "id", out var idUid))
        {
            var cardId = idUid.Value;
            if (entMan.TryGetComponent<PdaComponent>(idUid, out var pda) && pda.ContainedId != null)
                cardId = pda.ContainedId.Value;

            if (entMan.TryGetComponent<IdCardComponent>(cardId, out var card))
                cardSystem.TryChangeFullName(cardId, selectedName, card);
        }

        if (entMan.TryGetComponent<HumanoidAppearanceComponent>(mob, out var humanoid))
        {
            humanoidSystem.SetSex(mob, Sex.Male, sync: false, humanoid);
            humanoid.Gender = Gender.Male;

            var tone = random.Pick(DarkSkinTones);
            var skinColor = Color.FromHsv(new Vector4(25f / 360f, tone / 100f, (120f - tone) / 100f, 1f));
            if (protoMan.Resolve(humanoid.Species, out SpeciesPrototype? species)
                && protoMan.Resolve(species.SkinColoration, out SkinColorationPrototype? coloration)
                && coloration.Strategy is HumanTonedSkinColoration humanToned)
            {
                skinColor = humanToned.FromUnary(tone);
            }

            humanoidSystem.SetSkinColor(mob, skinColor, sync: false, verify: true, humanoid: humanoid);

            var hairColor = random.Pick(DarkHairColors);
            var shortHair = random.Pick(ShortHairMarkings);

            humanoid.MarkingSet.RemoveCategory(MarkingCategories.Hair);
            humanoid.MarkingSet.RemoveCategory(MarkingCategories.FacialHair);

            humanoidSystem.AddMarking(mob, shortHair, hairColor, sync: false, forced: true, humanoid: humanoid);
            humanoidSystem.AddMarking(mob, FacialHair, hairColor, sync: false, forced: true, humanoid: humanoid);

            entMan.Dirty(mob, humanoid);
        }

        entMan.EnsureComponent<WahhabiteFaithfulComponent>(mob);
        entMan.System<WahhabiteSystem>().ApplyWahhabiteTraits(mob);
        identitySystem.QueueIdentityUpdate(mob);
    }
}
