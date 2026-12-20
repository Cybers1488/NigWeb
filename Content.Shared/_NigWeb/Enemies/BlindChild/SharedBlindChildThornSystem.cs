// SPDX-License-Identifier: MIT

using Content.Shared._NigWeb.Religion;
using Robust.Shared.Physics.Events;

namespace Content.Shared._NigWeb.Enemies.BlindChild;

/// <summary>
/// Prevents thorny razor projectiles launched by the Blindfolded Child of Allah from colliding
/// with Wahhabite warriors or other Blindfolded Children.
/// </summary>
public sealed class SharedBlindChildThornSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BlindChildThornProjectileComponent, PreventCollideEvent>(OnPreventCollide);
    }

    private void OnPreventCollide(Entity<BlindChildThornProjectileComponent> ent, ref PreventCollideEvent args)
    {
        if (HasComp<WahhabiteFaithfulComponent>(args.OtherEntity) ||
            HasComp<BlindChildComponent>(args.OtherEntity))
        {
            args.Cancelled = true;
        }
    }
}
