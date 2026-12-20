// SPDX-License-Identifier: MIT

using Content.Client.Audio;
using Content.Client.Gameplay;
using Content.Shared._NigWeb.Audio;
using Content.Shared._NigWeb.Bosses.EternalSummoner;
using Content.Shared._NigWeb.Religion;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Parallax.Biomes;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.State;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Client._NigWeb.Audio;

/// <summary>
/// Crossfades smoothly between the desert shrine ambience and the desert planet playlist,
/// picking planet tracks randomly without consecutive repeats and suppressing vanilla ambient music.
/// </summary>
public sealed class DesertPlanetMusicSystem : EntitySystem
{
    private static readonly ResolvedPathSpecifier DefaultShrineTrack = new("/Audio/_NigWeb/Ambience/more_disturbance.ogg");

    private static readonly ResolvedSoundSpecifier[] DefaultPlanetTracks =
    [
        new ResolvedPathSpecifier("/Audio/_NigWeb/Ambience/cog_wheel_machinery.ogg"),
        new ResolvedPathSpecifier("/Audio/_NigWeb/Ambience/my_lonely_brain.ogg"),
    ];

    private static readonly ResolvedSoundSpecifier[] WahhabitePlanetTracks =
    [
        new ResolvedPathSpecifier("/Audio/_NigWeb/Ambience/tileor-_1_.ogg"),
        new ResolvedPathSpecifier("/Audio/_NigWeb/Ambience/tileor-_2_.ogg"),
        new ResolvedPathSpecifier("/Audio/_NigWeb/Ambience/tileor-_3_.ogg"),
        new ResolvedPathSpecifier("/Audio/_NigWeb/Ambience/tileor-_4_.ogg"),
        new ResolvedPathSpecifier("/Audio/_NigWeb/Ambience/tileor-_5_.ogg"),
    ];

    private const float DefaultVolumeDb = -10.0f;
    private const float WahhabitePlanetVolumeDb = -12.0f;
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
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly IResourceCache _res = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;

    private float _sliderGain = 1.5f;
    private EntityUid? _shrineStream;
    private EntityUid? _planetStream;
    private ResolvedSoundSpecifier? _activeShrineTrack;
    private ResolvedSoundSpecifier? _activePlanetTrack;
    private ResolvedSoundSpecifier? _selectedPlanetTrack;
    private ResolvedSoundSpecifier? _lastPlanetTrack;

    private float _shrineWeight;
    private float _planetWeight;
    private bool _wasOnPlanet;

    private MapId _cachedMapId = MapId.Nullspace;
    private bool _cachedMapIsDesertPlanet;
    private float _probeCooldown;

    private readonly List<ResolvedSoundSpecifier> _planetTracksBuffer = new(4);
    private readonly List<ResolvedSoundSpecifier> _candidateTracksBuffer = new(4);

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, CCVars.AmbientMusicVolume, gain => _sliderGain = MathF.Max(0f, gain), true);
        SubscribeLocalEvent<PlayAmbientMusicEvent>(OnPlayAmbientMusic);
        SubscribeNetworkEvent<RoundEndMessageEvent>(OnRoundEnd);
        _state.OnStateChanged += OnStateChanged;

        PreloadTracks();
    }

    private void PreloadTracks()
    {
        PreloadTrack(DefaultShrineTrack);
        foreach (var track in DefaultPlanetTracks)
            PreloadTrack(track);
        foreach (var track in WahhabitePlanetTracks)
            PreloadTrack(track);

        PreloadCollection("WahhabiteChatShort");
        PreloadCollection("WahhabiteChatLong");
        PreloadCollection("WahhabiteTakbirSounds");
    }

    private void PreloadCollection(string id)
    {
        if (!_proto.TryIndex<SoundCollectionPrototype>(id, out var col))
            return;

        foreach (var file in col.PickFiles)
            _res.TryGetResource<AudioResource>(file, out _);
    }

    private void PreloadTrack(ResolvedSoundSpecifier specifier)
    {
        if (specifier is ResolvedPathSpecifier path)
            _res.TryGetResource<AudioResource>(path.Path, out _);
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
            _shrineWeight,
            loop: true);

        var planetTrack = ResolveDesiredPlanetTrack(state.PlanetTracks, allowPick: targetPlanet > 0f);
        var loopPlanet = state.PlanetTracks.Count <= 1;

        UpdateTrackStream(
            ref _planetStream,
            ref _activePlanetTrack,
            planetTrack,
            state.PlanetVolumeDb,
            _planetWeight,
            loop: loopPlanet);

        if (_planetWeight <= 0.0005f && targetPlanet <= 0f)
            _selectedPlanetTrack = null;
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
            _shrineWeight,
            loop: true);

        UpdateTrackStream(
            ref _planetStream,
            ref _activePlanetTrack,
            _activePlanetTrack ?? DefaultPlanetTracks[0],
            DefaultVolumeDb,
            _planetWeight,
            loop: false);

        if (_planetWeight <= 0.0005f)
            _selectedPlanetTrack = null;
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
        _planetTracksBuffer.Clear();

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
            CollectPlaylist(musicComp);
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

        if (_planetTracksBuffer.Count == 0)
            _planetTracksBuffer.AddRange(DefaultPlanetTracks);

        if (HasComp<WahhabiteFaithfulComponent>(player))
        {
            _planetTracksBuffer.Clear();
            _planetTracksBuffer.AddRange(WahhabitePlanetTracks);
            planetVol = WahhabitePlanetVolumeDb;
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
            _planetTracksBuffer,
            shrineVol,
            planetVol,
            fadeDuration);
    }

    private void CollectPlaylist(DesertPlanetMusicComponent musicComp)
    {
        _planetTracksBuffer.Clear();
        AddUniqueTrack(_audio.ResolveSound(musicComp.PlanetSound));

        foreach (var extra in musicComp.ExtraPlanetSounds)
        {
            AddUniqueTrack(_audio.ResolveSound(extra));
        }
    }

    private void AddUniqueTrack(ResolvedSoundSpecifier? track)
    {
        if (track == null || ContainsTrack(_planetTracksBuffer, track))
            return;

        _planetTracksBuffer.Add(track);
    }

    private ResolvedSoundSpecifier? ResolveDesiredPlanetTrack(
        IReadOnlyList<ResolvedSoundSpecifier> playlist,
        bool allowPick)
    {
        if (playlist.Count == 0)
            return null;

        var streamPlaying = _planetStream != null &&
                            TryComp<AudioComponent>(_planetStream.Value, out var audioComp) &&
                            audioComp.Playing;

        if (_selectedPlanetTrack != null &&
            ContainsTrack(playlist, _selectedPlanetTrack) &&
            streamPlaying)
        {
            return _selectedPlanetTrack;
        }

        if (!allowPick)
            return _selectedPlanetTrack;

        _candidateTracksBuffer.Clear();
        foreach (var track in playlist)
        {
            if (playlist.Count > 1 && Equals(track, _lastPlanetTrack))
                continue;

            _candidateTracksBuffer.Add(track);
        }

        if (_candidateTracksBuffer.Count == 0)
        {
            foreach (var track in playlist)
            {
                _candidateTracksBuffer.Add(track);
            }
        }

        var next = _random.Pick(_candidateTracksBuffer);
        _selectedPlanetTrack = next;
        _lastPlanetTrack = next;
        return next;
    }

    private static bool ContainsTrack(IReadOnlyList<ResolvedSoundSpecifier> tracks, ResolvedSoundSpecifier target)
    {
        for (var i = 0; i < tracks.Count; i++)
        {
            if (Equals(tracks[i], target))
                return true;
        }

        return false;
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
        float weight,
        bool loop)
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
                AudioParams.Default.WithLoop(loop).WithVolume(volumeDb))?.Entity;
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
        _selectedPlanetTrack = null;
        _lastPlanetTrack = null;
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
        IReadOnlyList<ResolvedSoundSpecifier> PlanetTracks,
        float ShrineVolumeDb,
        float PlanetVolumeDb,
        float FadeDuration);
}
