// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Shared._NigWeb.Altar;
using Content.Shared._NigWeb.Enemies.BlindChild;
using Content.Shared.CCVar;
using Robust.Client.ComponentTrees;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Client._NigWeb.Atmosphere;

/// <summary>
/// Dead Cells-inspired atmospheric particle & light-halo overlay:
/// renders soft volumetric light halos, horizontal flares & rising embers around active lights,
/// sacred wisps around shrines/altars, and drifting ambient dust motes & wind-blown leaves.
/// Runs in WorldSpaceBelowFOV so walls occlude particles cleanly with zero server overhead.
/// </summary>
public sealed class WorldAtmosphereParticlesOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> AdditiveShaderId = "NigWebAdditiveUnshaded";

    [Dependency] private readonly IConfigurationManager _config = default!;
    [Dependency] private readonly IEntityManager _entManager = default!;
    [Dependency] private readonly IPrototypeManager _protoManager = default!;
    [Dependency] private readonly IResourceCache _resourceCache = default!;
    [Dependency] private readonly IRobustRandom _random = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    private readonly ShaderInstance _additiveShader;
    private readonly Texture _softGlowTex;
    private readonly Texture _sparkTex;

    private readonly SharedTransformSystem _xformSys;
    private readonly EntityLookupSystem _lookup;
    private readonly LightTreeSystem _lightTree;
    private readonly SharedContainerSystem _container;

    private readonly EntityQuery<TransformComponent> _xformQuery;
    private readonly EntityQuery<MetaDataComponent> _metaQuery;
    private readonly EntityQuery<SpriteComponent> _spriteQuery;
    private readonly EntityQuery<BlindChildComponent> _blindChildQuery;
    private readonly EntityQuery<LadyAltarComponent> _ladyAltarQuery;
    private readonly EntityQuery<ChaliceComponent> _chaliceQuery;

    private readonly HashSet<EntityUid> _entities = new();
    private readonly List<Entity<PointLightComponent, TransformComponent>> _lights = new();

    private enum ParticleKind : byte
    {
        Ember,
        AmbientMote,
        WindLeaf,
        ShrineWisp,
    }

    private struct Particle
    {
        public ParticleKind Kind;
        public MapId MapId;
        public Vector2 Position;
        public Vector2 Velocity;
        public Vector2 SizeStart;
        public Vector2 SizeEnd;
        public Color Color;
        public float Age;
        public float Lifetime;
        public float Phase;
        public float Angle;
        public float Spin;
    }

    private const int MaxParticles = 700;
    private readonly List<Particle> _particles = new(384);

    private readonly List<(Box2 Box, Color Modulate)> _additiveGlows = new();
    private readonly List<(Box2 Box, Color Modulate)> _additiveSparks = new();
    private readonly List<(Box2Rotated Quad, Color Color)> _leafQuads = new();

    private MapId _lastMapId = MapId.Nullspace;
    private Box2 _lastWorldAabb;
    private float _elapsed;
    private float _spawnAccumEmber;
    private float _spawnAccumAmbient;
    private float _spawnAccumShrine;

    public WorldAtmosphereParticlesOverlay()
    {
        IoCManager.InjectDependencies(this);

        _additiveShader = _protoManager.Index(AdditiveShaderId).InstanceUnique();
        _softGlowTex = _resourceCache.GetResource<TextureResource>("/Textures/_NigWeb/Effects/Particles/dc_glow_soft.png").Texture;
        _sparkTex = _resourceCache.GetResource<TextureResource>("/Textures/_NigWeb/Effects/Particles/dc_spark.png").Texture;

        _xformSys = _entManager.System<SharedTransformSystem>();
        _lookup = _entManager.System<EntityLookupSystem>();
        _lightTree = _entManager.System<LightTreeSystem>();
        _container = _entManager.System<SharedContainerSystem>();

        _xformQuery = _entManager.GetEntityQuery<TransformComponent>();
        _metaQuery = _entManager.GetEntityQuery<MetaDataComponent>();
        _spriteQuery = _entManager.GetEntityQuery<SpriteComponent>();
        _blindChildQuery = _entManager.GetEntityQuery<BlindChildComponent>();
        _ladyAltarQuery = _entManager.GetEntityQuery<LadyAltarComponent>();
        _chaliceQuery = _entManager.GetEntityQuery<ChaliceComponent>();

        ZIndex = 900;
    }

    public void Update(float frameTime)
    {
        if (!_config.GetCVar(CCVars.GrimAtmosphere))
            return;

        _elapsed += frameTime;
        _spawnAccumEmber += frameTime;
        _spawnAccumAmbient += frameTime;
        _spawnAccumShrine += frameTime;

        for (var i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Age += frameTime;
            if (p.Age >= p.Lifetime)
            {
                _particles.RemoveAt(i);
                continue;
            }

            var swirl = MathF.Sin(_elapsed * 2.2f + p.Phase + p.Position.Y * 1.4f);
            p.Position += (p.Velocity + new Vector2(swirl * 0.25f, 0f)) * frameTime;
            p.Angle += p.Spin * frameTime;

            _particles[i] = p;
        }

        if (_lastMapId == MapId.Nullspace || _lastWorldAabb.Width <= 0f || _lastWorldAabb.Height <= 0f)
            return;

        if (_spawnAccumAmbient >= 0.08f)
        {
            _spawnAccumAmbient = 0f;
            if (_particles.Count < MaxParticles)
                SpawnAmbientMotes(_lastMapId, _lastWorldAabb);
        }
    }

    private void SpawnAmbientMotes(MapId mapId, Box2 bounds)
    {
        var expanded = bounds.Enlarged(2.5f);
        var count = _particles.Count < 140 ? 4 : 2;

        for (var i = 0; i < count && _particles.Count < MaxParticles; i++)
        {
            var px = _random.NextFloat(expanded.Left, expanded.Right);
            var py = _random.NextFloat(expanded.Bottom, expanded.Top);

            if (_random.Prob(0.24f))
            {
                var leafCol = _random.Prob(0.45f)
                    ? Color.FromHex("#4f1c24")
                    : Color.FromHex("#241b1e");
                _particles.Add(new Particle
                {
                    Kind = ParticleKind.WindLeaf,
                    MapId = mapId,
                    Position = new Vector2(px, py),
                    Velocity = new Vector2(_random.NextFloat(0.55f, 1.35f), _random.NextFloat(-0.65f, -0.25f)),
                    SizeStart = new Vector2(0.07f, 0.045f),
                    SizeEnd = new Vector2(0.07f, 0.045f),
                    Color = leafCol,
                    Age = 0f,
                    Lifetime = _random.NextFloat(3.5f, 6.0f),
                    Phase = _random.NextFloat(0f, MathF.Tau),
                    Angle = _random.NextFloat(0f, MathF.Tau),
                    Spin = _random.NextFloat(-3.2f, 3.2f),
                });
            }
            else
            {
                var moteCol = _random.Prob(0.6f)
                    ? Color.FromHex("#ffd899")
                    : Color.FromHex("#92f2dd");
                var size = _random.NextFloat(0.10f, 0.22f);
                _particles.Add(new Particle
                {
                    Kind = ParticleKind.AmbientMote,
                    MapId = mapId,
                    Position = new Vector2(px, py),
                    Velocity = new Vector2(_random.NextFloat(-0.18f, 0.35f), _random.NextFloat(0.10f, 0.34f)),
                    SizeStart = new Vector2(size, size),
                    SizeEnd = new Vector2(size * 0.7f, size * 0.7f),
                    Color = moteCol,
                    Age = 0f,
                    Lifetime = _random.NextFloat(3.0f, 5.5f),
                    Phase = _random.NextFloat(0f, MathF.Tau),
                });
            }
        }
    }

    private void SpawnParticle(Particle particle)
    {
        if (_particles.Count >= MaxParticles)
            _particles.RemoveAt(0);

        _particles.Add(particle);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.Viewport.Eye == null || args.MapId == MapId.Nullspace)
            return;

        if (!_config.GetCVar(CCVars.GrimAtmosphere))
            return;

        var intensity = Math.Clamp(_config.GetCVar(CCVars.GrimAtmosphereIntensity), 0f, 1.5f);
        if (intensity <= 0.001f)
            return;

        _lastMapId = args.MapId;
        _lastWorldAabb = args.WorldAABB;

        _additiveGlows.Clear();
        _additiveSparks.Clear();
        _leafQuads.Clear();
        _entities.Clear();
        _lights.Clear();

        var spawnEmber = _spawnAccumEmber >= 0.16f;
        if (spawnEmber)
            _spawnAccumEmber = 0f;

        var spawnShrine = _spawnAccumShrine >= 0.22f;
        if (spawnShrine)
            _spawnAccumShrine = 0f;

        // 1. Sacred shrine motes around statues & altars
        if (spawnShrine)
        {
            _lookup.GetEntitiesIntersecting(args.MapId, args.WorldAABB.Enlarged(1.5f), _entities);
            foreach (var ent in _entities)
            {
                if (_entManager.Deleted(ent) ||
                    !_xformQuery.TryGetComponent(ent, out var xform) ||
                    xform.MapUid == null ||
                    !_metaQuery.TryGetComponent(ent, out var meta))
                    continue;

                if (_container.IsEntityOrParentInContainer(ent, meta, xform))
                    continue;

                if (_spriteQuery.TryGetComponent(ent, out var sprite) && !sprite.Visible)
                    continue;

                var isBlindChild = _blindChildQuery.HasComponent(ent);
                if (!isBlindChild && !_ladyAltarQuery.HasComponent(ent) && !_chaliceQuery.HasComponent(ent))
                    continue;

                var pos = _xformSys.GetWorldPosition(xform);
                var col = isBlindChild
                    ? (_random.Prob(0.6f) ? Color.FromHex("#34C759") : Color.FromHex("#E6C245"))
                    : Color.FromHex("#d42038");

                var spreadX = isBlindChild ? 2.2f : 1.4f;
                var spreadY = isBlindChild ? 2.6f : 1.2f;
                var sz = _random.NextFloat(0.14f, 0.28f);
                SpawnParticle(new Particle
                {
                    Kind = ParticleKind.ShrineWisp,
                    MapId = args.MapId,
                    Position = pos + new Vector2(_random.NextFloat(-spreadX, spreadX), _random.NextFloat(-spreadY * 0.6f, spreadY)),
                    Velocity = new Vector2(_random.NextFloat(-0.12f, 0.12f), _random.NextFloat(0.35f, 0.75f)),
                    SizeStart = new Vector2(sz, sz),
                    SizeEnd = new Vector2(sz * 0.4f, sz * 0.4f),
                    Color = col,
                    Age = 0f,
                    Lifetime = _random.NextFloat(1.6f, 2.8f),
                    Phase = _random.NextFloat(0f, MathF.Tau),
                });
            }
        }

        // 2. Active PointLights -> Soft light mist halos, flare glints, and rising embers
        _lightTree.QueryAabb(_lights, args.MapId, args.WorldAABB.Enlarged(4f));
        foreach (var light in _lights)
        {
            var lc = light.Comp1;
            if (!lc.Enabled || lc.Radius < 1.3f || lc.Energy < 0.35f)
                continue;

            var pos = _xformSys.GetWorldPosition(light.Comp2);
            var lightColor = lc.Color;
            var haloSize = Math.Clamp(lc.Radius * 0.68f, 1.4f, 5.2f);
            var haloAlpha = Math.Clamp(lc.Energy * 0.085f * intensity, 0.04f, 0.20f);
            _additiveGlows.Add((Box2.CenteredAround(pos, new Vector2(haloSize, haloSize)),
                lightColor.WithAlpha(haloAlpha)));

            if (lc.Energy >= 1.0f)
            {
                var flicker = 0.85f + 0.15f * MathF.Sin(_elapsed * 7.5f + light.Owner.Id);
                var flareAlpha = Math.Clamp(lc.Energy * 0.12f * flicker * intensity, 0.06f, 0.26f);
                _additiveSparks.Add((Box2.CenteredAround(pos, new Vector2(1.05f * flicker, 0.24f)),
                    lightColor.WithAlpha(flareAlpha)));
            }

            if (spawnEmber && lc.Energy >= 0.7f && _random.Prob(0.32f))
            {
                var sz = _random.NextFloat(0.11f, 0.20f);
                SpawnParticle(new Particle
                {
                    Kind = ParticleKind.Ember,
                    MapId = args.MapId,
                    Position = pos + new Vector2(_random.NextFloat(-0.28f, 0.28f), _random.NextFloat(-0.15f, 0.2f)),
                    Velocity = new Vector2(_random.NextFloat(-0.15f, 0.15f), _random.NextFloat(0.45f, 0.95f)),
                    SizeStart = new Vector2(sz, sz),
                    SizeEnd = new Vector2(0.03f, 0.03f),
                    Color = lightColor,
                    Age = 0f,
                    Lifetime = _random.NextFloat(1.0f, 1.9f),
                    Phase = _random.NextFloat(0f, MathF.Tau),
                });
            }
        }

        // 3. Bucket simulated particles for batched GPU draws
        for (var i = 0; i < _particles.Count; i++)
        {
            var p = _particles[i];
            if (p.MapId != args.MapId)
                continue;

            var t = Math.Clamp(p.Age / p.Lifetime, 0f, 1f);
            var fade = t < 0.2f ? t / 0.2f : (1f - t) / 0.8f;
            fade = Math.Clamp(fade, 0f, 1f);

            var curSize = Vector2.Lerp(p.SizeStart, p.SizeEnd, t);
            var box = Box2.CenteredAround(p.Position, curSize);
            if (!args.WorldAABB.Intersects(in box))
                continue;

            switch (p.Kind)
            {
                case ParticleKind.Ember:
                case ParticleKind.ShrineWisp:
                    _additiveSparks.Add((box, p.Color.WithAlpha(0.75f * fade * intensity)));
                    break;
                case ParticleKind.AmbientMote:
                    _additiveGlows.Add((box, p.Color.WithAlpha(0.38f * fade * intensity)));
                    break;
                case ParticleKind.WindLeaf:
                    _leafQuads.Add((new Box2Rotated(box, p.Angle, p.Position), p.Color.WithAlpha(0.75f * fade)));
                    break;
            }
        }

        var handle = args.WorldHandle;

        handle.UseShader(null);
        foreach (var (quad, col) in _leafQuads)
        {
            handle.DrawRect(quad, col);
        }

        if (_additiveGlows.Count > 0 || _additiveSparks.Count > 0)
        {
            handle.UseShader(_additiveShader);
            foreach (var (box, mod) in _additiveGlows)
            {
                handle.DrawTextureRect(_softGlowTex, box, mod);
            }

            foreach (var (box, mod) in _additiveSparks)
            {
                handle.DrawTextureRect(_sparkTex, box, mod);
            }
        }

        handle.UseShader(null);
    }
}
