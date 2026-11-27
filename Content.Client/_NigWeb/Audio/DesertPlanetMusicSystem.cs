// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Client.Audio;
using Content.Client.Gameplay;
using Content.Shared._NigWeb.Audio;
using Content.Shared._NigWeb.Bosses.EternalSummoner;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Parallax.Biomes;
using Robust.Client.Player;
using Robust.Client.State;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Client._NigWeb.Audio;

/// <summary>
/// Crossfades smoothly between the desert shrine ambience and the desert planet theme,
/// suppressing vanilla station ambient music while on the custom desert planet.
/// </summary>
public sealed class DesertPlanetMusicSystem : EntitySystem
{
    private static readonly ResolvedPathSpecifier DefaultShrineTrack = new("/Audio/_NigWeb/Ambience/more_disturbance.ogg");
    private static readonly ResolvedPathSpecifier DefaultPlanetTrack = new("/Audio/_NigWeb/Ambience/cog_wheel_machinery.ogg");

    private const float DefaultVolumeDb = -4.5f;
    private const float DefaultFadeDuration = 3.0f;
    private const float PlanetProbeInterval = 0.25f;

    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly ContentAudioSystem _contentAudio = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly IStateManager _state = default!;
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly ITileDefinitionManager _tileDefs = default!;

    private float _sliderGain = 1.5f;
    private EntityUid? _shrineStream;
    private EntityUid? _planetStream;
    private ResolvedSoundSpecifier? _activeShrineTrack;
    private ResolvedSoundSpecifier? _activePlanetTrack;

    private float _shrineWeight;
    private float _planetWeight;
    private bool _wasOnPlanet;

    private MapId _cachedMapId = MapId.Nullspace;
    private bool _cachedMapIsDesertPlanet;
    private float _probeCooldown;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, CCVars.AmbientMusicVolume, gain => _sliderGain = MathF.Max(0f, gain), true);
        SubscribeLocalEvent<PlayAmbientMusicEvent>(OnPlayAmbientMusic);
        SubscribeNetworkEvent<RoundEndMessageEvent>(OnRoundEnd);
        _state.OnStateChanged += OnStateChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _state.OnStateChanged -= OnStateChanged;
        StopAllStreams();
    }

    private void OnStateChanged(StateChangedEventArgs args)
    {
        if (args.NewState is not GameplayState)
            StopAllStreams();
    }

    private void OnRoundEnd(RoundEndMessageEvent ev)
    {
        StopAllStreams();
    }

    private void OnPlayAmbientMusic(ref PlayAmbientMusicEvent ev)
    {
        var player = _player.LocalEntity;
        if (player != null && EvaluateMusicState(player.Value, allowTileProbe: true).OnDesertPlanet)
            ev.Cancelled = true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_state.CurrentState is not GameplayState)
        {
            StopAllStreams();
            return;
        }

        var player = _player.LocalEntity;
        if (player == null || !Exists(player.Value))
        {
            FadeOutAndUpdate(frameTime, DefaultFadeDuration);
            _wasOnPlanet = false;
            return;
        }

        _probeCooldown -= frameTime;
        var allowProbe = _probeCooldown <= 0f;
        if (allowProbe)
            _probeCooldown = PlanetProbeInterval;

        var state = EvaluateMusicState(player.Value, allowProbe);

        if (state.OnDesertPlanet)
        {
            if (!_wasOnPlanet)
                _contentAudio.DisableAmbientMusic();

            _wasOnPlanet = true;
        }
        else
        {
            _wasOnPlanet = false;
        }

        var targetShrine = state.OnDesertPlanet && state.InsideShrine ? 1f : 0f;
        var targetPlanet = state.OnDesertPlanet && !state.InsideShrine ? 1f : 0f;
        var step = frameTime / MathF.Max(0.1f, state.FadeDuration);

        _shrineWeight = MoveToward(_shrineWeight, targetShrine, step);
        _planetWeight = MoveToward(_planetWeight, targetPlanet, step);

        UpdateTrackStream(
            ref _shrineStream,
            ref _activeShrineTrack,
            state.ShrineTrack,
            state.ShrineVolumeDb,
            _shrineWeight);

        UpdateTrackStream(
            ref _planetStream,
            ref _activePlanetTrack,
            state.PlanetTrack,
            state.PlanetVolumeDb,
            _planetWeight);
    }

    private void FadeOutAndUpdate(float frameTime, float fadeDuration)
    {
        var step = frameTime / MathF.Max(0.1f, fadeDuration);
        _shrineWeight = MoveToward(_shrineWeight, 0f, step);
        _planetWeight = MoveToward(_planetWeight, 0f, step);

        UpdateTrackStream(
            ref _shrineStream,
            ref _activeShrineTrack,
            _activeShrineTrack ?? DefaultShrineTrack,
            DefaultVolumeDb,
            _shrineWeight);

        UpdateTrackStream(
            ref _planetStream,
            ref _activePlanetTrack,
            _activePlanetTrack ?? DefaultPlanetTrack,
            DefaultVolumeDb,
            _planetWeight);
    }

    private MusicTargetState EvaluateMusicState(EntityUid player, bool allowTileProbe)
    {
        if (!TryComp(player, out TransformComponent? playerXform) || playerXform.MapID == MapId.Nullspace)
            return default;

        var mapId = playerXform.MapID;
        var playerWorldPos = _transform.GetWorldPosition(playerXform);

        if (_cachedMapId != mapId)
        {
            _cachedMapId = mapId;
            _cachedMapIsDesertPlanet = false;
            allowTileProbe = true;
        }

        ResolvedSoundSpecifier shrineTrack = DefaultShrineTrack;
        ResolvedSoundSpecifier planetTrack = DefaultPlanetTrack;
        var shrineVol = DefaultVolumeDb;
        var planetVol = DefaultVolumeDb;
        var fadeDuration = DefaultFadeDuration;

        var hasShrineOnMap = false;
        var insideShrine = false;

        var shrineQuery = EntityQueryEnumerator<DesertPlanetMusicComponent, TransformComponent>();
        while (shrineQuery.MoveNext(out _, out var musicComp, out var shrineXform))
        {
            if (shrineXform.MapID != mapId)
                continue;

            hasShrineOnMap = true;
            shrineTrack = _audio.ResolveSound(musicComp.ShrineSound);
            planetTrack = _audio.ResolveSound(musicComp.PlanetSound);
            shrineVol = musicComp.ShrineVolume;
            planetVol = musicComp.PlanetVolume;
            fadeDuration = musicComp.FadeDuration;

            var delta = playerWorldPos - _transform.GetWorldPosition(shrineXform);
            if (delta.X >= musicComp.ShrineOffsetMin.X &&
                delta.X <= musicComp.ShrineOffsetMax.X &&
                delta.Y >= musicComp.ShrineOffsetMin.Y &&
                delta.Y <= musicComp.ShrineOffsetMax.Y)
            {
                insideShrine = true;
                break;
            }
        }

        var onDesertPlanet = hasShrineOnMap || _cachedMapIsDesertPlanet;

        if (!onDesertPlanet && allowTileProbe)
        {
            onDesertPlanet = ProbeMapIsDesertPlanet(playerXform, mapId);
            if (onDesertPlanet)
                _cachedMapIsDesertPlanet = true;
        }

        return new MusicTargetState(
            onDesertPlanet,
            insideShrine,
            shrineTrack,
            planetTrack,
            shrineVol,
            planetVol,
            fadeDuration);
    }

    private bool ProbeMapIsDesertPlanet(TransformComponent playerXform, MapId mapId)
    {
        var summonerQuery = EntityQueryEnumerator<EternalSummonerComponent, TransformComponent>();
        while (summonerQuery.MoveNext(out _, out _, out var summonerXform))
        {
            if (summonerXform.MapID == mapId)
                return true;
        }

        if (_map.TryGetMap(mapId, out var mapUid) &&
            TryComp<BiomeComponent>(mapUid.Value, out var biome))
        {
            var templateId = biome.Template?.Id;
            if (templateId == "NigWebPlanet" || templateId == "LowDesert")
                return true;
        }

        if (playerXform.GridUid is { } gridUid &&
            TryComp<MapGridComponent>(gridUid, out var grid) &&
            _map.TryGetTileRef(gridUid, grid, playerXform.Coordinates, out var tileRef) &&
            !tileRef.Tile.IsEmpty &&
            _tileDefs.TryGetDefinition(tileRef.Tile.TypeId, out var tileDef))
        {
            if (tileDef.ID == "NigWebFloorPlanetRock" || tileDef.ID == "FloorAsteroidSand")
                return true;
        }

        return false;
    }

    private void UpdateTrackStream(
        ref EntityUid? stream,
        ref ResolvedSoundSpecifier? activeTrack,
        ResolvedSoundSpecifier? desiredTrack,
        float baseVolumeDb,
        float weight)
    {
        if (weight <= 0.0005f || _sliderGain <= 0.0001f || desiredTrack == null)
        {
            if (stream != null)
                stream = _audio.Stop(stream);

            activeTrack = null;
            return;
        }

        if (!Equals(activeTrack, desiredTrack) && stream != null)
        {
            stream = _audio.Stop(stream);
            activeTrack = null;
        }

        // Equal-power curve keeps the combined crossfade level steady across the transition.
        var curve = MathF.Sin(Math.Clamp(weight, 0f, 1f) * MathF.PI * 0.5f);
        var linearGain = curve * SharedAudioSystem.VolumeToGain(baseVolumeDb) * _sliderGain;
        var volumeDb = linearGain > 0.0001f
            ? SharedAudioSystem.GainToVolume(linearGain)
            : float.NegativeInfinity;

        if (stream == null || !TryComp<AudioComponent>(stream.Value, out var audioComp) || !audioComp.Playing)
        {
            stream = _audio.PlayGlobal(
                desiredTrack,
                Filter.Local(),
                false,
                AudioParams.Default.WithLoop(true).WithVolume(volumeDb))?.Entity;
            activeTrack = desiredTrack;
            return;
        }

        _audio.SetVolume(stream, volumeDb, audioComp);
    }

    private void StopAllStreams()
    {
        _shrineStream = _audio.Stop(_shrineStream);
        _planetStream = _audio.Stop(_planetStream);
        _activeShrineTrack = null;
        _activePlanetTrack = null;
        _shrineWeight = 0f;
        _planetWeight = 0f;
        _wasOnPlanet = false;
        _cachedMapId = MapId.Nullspace;
        _cachedMapIsDesertPlanet = false;
    }

    private static float MoveToward(float current, float target, float maxDelta)
    {
        if (MathF.Abs(target - current) <= maxDelta)
            return target;

        return current + MathF.Sign(target - current) * maxDelta;
    }

    private readonly record struct MusicTargetState(
        bool OnDesertPlanet,
        bool InsideShrine,
        ResolvedSoundSpecifier? ShrineTrack,
        ResolvedSoundSpecifier? PlanetTrack,
        float ShrineVolumeDb,
        float PlanetVolumeDb,
        float FadeDuration);
}
