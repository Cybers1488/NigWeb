// SPDX-License-Identifier: MIT

using Content.Goobstation.Maths.FixedPoint;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Verbs;
using Robust.Shared.Utility;

namespace Content.Shared._NigWeb.Alchemy;

/// <summary>
/// Provides a context verb on the alchemical cauldron to draw brewed solutions directly into the held vessel.
/// </summary>
public sealed class AlchemicalCauldronSystem : EntitySystem
{
    [Dependency] private readonly SharedSolutionContainerSystem _solution = default!;
    [Dependency] private readonly SolutionTransferSystem _transfer = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AlchemicalCauldronComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
    }

    private void OnGetVerbs(Entity<AlchemicalCauldronComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Using is not { Valid: true } held)
            return;

        if (!TryComp<SolutionTransferComponent>(held, out var heldTransfer) || !heldTransfer.CanReceive)
            return;

        if (!_solution.TryGetDrainableSolution(ent.Owner, out var cauldronSoln, out var cauldronSol) || cauldronSol.Volume <= FixedPoint2.Zero)
            return;

        if (!_solution.TryGetRefillableSolution(held, out var heldSoln, out var heldSol) || heldSol.AvailableVolume <= FixedPoint2.Zero)
            return;

        var user = args.User;
        var amount = heldTransfer.TransferAmount;
        if (TryComp<RefillableSolutionComponent>(held, out var refillable) && refillable.MaxRefill is { } maxRefill)
            amount = FixedPoint2.Min(amount, maxRefill);

        var verb = new InteractionVerb
        {
            Text = Loc.GetString("verb-cauldron-draw", ("target", held)),
            Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/in.svg.192dpi.png")),
            Act = () =>
            {
                _transfer.Transfer(new SolutionTransferData(user, ent.Owner, cauldronSoln.Value, held, heldSoln.Value, amount));
            },
        };

        args.Verbs.Add(verb);
    }
}
