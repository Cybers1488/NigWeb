// SPDX-License-Identifier: MIT

using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._NigWeb.Enemies.BlindChild;

/// <summary>
/// Static monumental statue of Umm al-Shawk cradling Blind Ibrahim ("Ибрахим аль-Аъма и Умм аль-Шаук").
/// Does NOT heal: feeds on severed heads offered by Wahhabite raiders to grant a moderate
/// combat vow, and attacks infidels/monsters with bloody-tear sonic wails and thorn razors.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BlindChildComponent : Component
{
    [DataField, AutoNetworkedField]
    public BlindChildState State = BlindChildState.Idle;

    [DataField, AutoNetworkedField]
    public int HeadsConsumed = 0;

    [DataField, AutoNetworkedField]
    public float AggroRange = 12.0f;

    [DataField, AutoNetworkedField]
    public float WailRange = 6.0f;

    [DataField, AutoNetworkedField]
    public float AttackCooldown = 2.6f;

    [ViewVariables]
    public float AttackCooldownTimer = 0.5f;

    [DataField, AutoNetworkedField]
    public float CastDuration = 0.66f;

    [DataField, AutoNetworkedField]
    public float WailDuration = 0.96f;

    [DataField, AutoNetworkedField]
    public float RecoveryDuration = 0.45f;

    [DataField, AutoNetworkedField]
    public float BlessingDuration = 1.05f;

    [DataField, AutoNetworkedField]
    public float DeathDuration = 1.10f;

    [DataField, AutoNetworkedField]
    public float WailKnockback = 7.0f;

    [DataField, AutoNetworkedField]
    public float BlessingRadius = 8.5f;

    [DataField, AutoNetworkedField]
    public float VowDurationSeconds = 35.0f;

    [DataField, AutoNetworkedField]
    public float VowSpeedMultiplier = 1.12f;

    [DataField, AutoNetworkedField]
    public float VowDamageScale = 0.85f;

    [ViewVariables]
    public float PrayerNoticeCooldownTimer = 0f;

    [ViewVariables]
    public float StateTimer = 0f;

    [ViewVariables]
    public bool PendingWailAttack = false;

    [ViewVariables]
    public EntityUid? CurrentTarget;

    [DataField]
    public Color IdleLightColor = Color.FromHex("#34C759");

    [DataField]
    public Color BlessingLightColor = Color.FromHex("#E6C245");

    [DataField]
    public Color WrathLightColor = Color.FromHex("#D32F2F");

    [DataField]
    public EntProtoId ThornProjectilePrototype = "ThornRazorProjectile";

    [DataField]
    public EntProtoId BlessingEffectPrototype = "EffectBlindChildBlessing";

    [DataField]
    public SoundSpecifier? SoundAppear = new SoundPathSpecifier("/Audio/_NigWeb/Mobs/BlindChild/blind_child_appear.ogg");

    [DataField]
    public SoundSpecifier? SoundCry = new SoundCollectionSpecifier("NigWebBlindChildCry");

    [DataField]
    public SoundSpecifier? SoundWail = new SoundPathSpecifier("/Audio/_NigWeb/Mobs/BlindChild/blind_child_grab.ogg");

    [DataField]
    public SoundSpecifier? SoundRazorWindup = new SoundPathSpecifier("/Audio/_NigWeb/Mobs/BlindChild/blind_child_razor_back.ogg");

    [DataField]
    public SoundSpecifier? SoundRazorFire = new SoundPathSpecifier("/Audio/_NigWeb/Mobs/BlindChild/blind_child_razor_fire.ogg");

    [DataField]
    public SoundSpecifier? SoundDeath = new SoundPathSpecifier("/Audio/_NigWeb/Mobs/BlindChild/blind_child_death.ogg");
}
