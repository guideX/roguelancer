#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Roguelancer;

/// <summary>A static point light baked into interior vertex colours.</summary>
public readonly record struct InteriorLight(Vector3 Position, Vector3 Color, float Radius);

/// <summary>
/// Reusable box-built interior kit: axis-aligned surfaces, capsule colliders,
/// sliding doors driven by <see cref="StationDoorController"/>, camera
/// sweeps and batched rendering with baked point lighting.
///
/// It generalises the primitives first written for <see cref="StationTestScene"/>
/// (same 1 unit = 1 metre scale, same AABB-vs-capsule rules, same camera sweep)
/// so new interiors do not need their own renderer or collision code.
/// Geometry and collision are built without a <see cref="GraphicsDevice"/>,
/// which lets headless smoke tests validate traversal.
/// </summary>
public sealed class InteriorGeometry : IDisposable
{
    private readonly List<Surface> _surfaces = new();
    private readonly List<Collider> _colliders = new();
    private readonly Dictionary<string, Door> _doors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Material> _materials = new(StringComparer.Ordinal);
    private readonly List<InteriorLight> _lights = new();
    private readonly List<Batch> _staticBatches = new();
    private Vector3 _ambient = new(0.22f, 0.24f, 0.28f);
    private GraphicsDevice? _graphicsDevice;
    private BasicEffect? _effect;
    private bool _baked;

    /// <summary>Faces larger than this are subdivided so baked lighting has resolution.</summary>
    public float MaxCellSize { get; set; } = 1.0f;

    public int SurfaceCount => _surfaces.Count;
    public int ColliderCount => _colliders.Count;
    public int VertexCount { get; private set; }
    public IReadOnlyCollection<string> DoorIds => _doors.Keys;

    public void DefineMaterial(string key, string? textureAsset, Color tint, float tileMetres, bool unlit = false)
    {
        _materials[key] = new Material(key, textureAsset, tint, MathF.Max(0.05f, tileMetres), unlit);
    }

    public void SetAmbient(Vector3 ambient) => _ambient = ambient;
    public void AddLight(Vector3 position, Color color, float radius, float intensity = 1.0f)
        => _lights.Add(new InteriorLight(position, color.ToVector3() * intensity, MathF.Max(0.5f, radius)));
    public IReadOnlyList<InteriorLight> Lights => _lights;

    public void AddDoor(string doorId, Vector3 openOffset, float animationSeconds = 0.9f)
    {
        _doors[doorId] = new Door(new StationDoorController(animationSeconds, 0.65f), openOffset);
    }

    public StationDoorController GetDoor(string doorId) => _doors[doorId].Controller;
    public bool HasDoor(string doorId) => _doors.ContainsKey(doorId);

    /// <summary>Adds a textured box. Solid boxes block the capsule and the camera.</summary>
    public void AddBox(Vector3 center, Vector3 size, string material, bool solid = true, string? doorId = null, bool emissive = false, string? label = null)
    {
        Vector3 min = center - size * 0.5f;
        Vector3 max = center + size * 0.5f;
        AddBoxMinMax(min, max, material, solid, doorId, emissive, label);
    }

    public void AddBoxMinMax(Vector3 min, Vector3 max, string material, bool solid = true, string? doorId = null, bool emissive = false, string? label = null)
    {
        if (!_materials.ContainsKey(material)) throw new ArgumentException($"Unknown interior material '{material}'.", nameof(material));
        if (doorId != null && !_doors.ContainsKey(doorId)) throw new ArgumentException($"Unknown interior door '{doorId}'.", nameof(doorId));
        _surfaces.Add(new Surface(Vector3.Min(min, max), Vector3.Max(min, max), material, doorId, emissive));
        if (solid)
        {
            _colliders.Add(new Collider(
                new Vector2(MathF.Min(min.X, max.X), MathF.Min(min.Z, max.Z)),
                new Vector2(MathF.Max(min.X, max.X), MathF.Max(min.Z, max.Z)),
                MathF.Min(min.Y, max.Y),
                MathF.Max(min.Y, max.Y),
                label ?? material,
                doorId));
        }
        _baked = false;
    }

    /// <summary>Adds a collider with no visible surface (e.g. an invisible safety boundary).</summary>
    public void AddInvisibleCollider(Vector3 min, Vector3 max, string label)
    {
        _colliders.Add(new Collider(new Vector2(min.X, min.Z), new Vector2(max.X, max.Z), min.Y, max.Y, label, null));
    }

    public void Update(float deltaSeconds)
    {
        foreach (Door door in _doors.Values)
        {
            float before = door.Controller.Progress;
            door.Controller.Update(deltaSeconds);
            if (MathF.Abs(before - door.Controller.Progress) > 0.00001f) door.Dirty = true;
        }
    }

    public void ResetDoors()
    {
        foreach (Door door in _doors.Values)
        {
            door.Controller.Reset();
            door.Dirty = true;
        }
    }

    // ------------------------------------------------------------------
    // Collision (same rules as StationTestScene)
    // ------------------------------------------------------------------

    public Vector3 ResolveMovement(Vector3 current, Vector3 desired, float capsuleHeight, bool grounded, Vector3 groundNormal, out Vector3 wallNormal)
    {
        Vector3 result = current;
        wallNormal = Vector3.Zero;
        Vector3 xCandidate = new(desired.X, result.Y, result.Z);
        if (!TryResolveAxis(result, xCandidate, capsuleHeight, grounded, ref result, ref wallNormal, axisX: true)) result.X = current.X;
        Vector3 zCandidate = new(result.X, result.Y, desired.Z);
        if (!TryResolveAxis(result, zCandidate, capsuleHeight, grounded, ref result, ref wallNormal, axisX: false)) result.Z = current.Z;
        return result;
    }

    /// <summary>True when a capsule at <paramref name="position"/> overlaps any active solid collider.</summary>
    public bool OverlapsSolid(Vector3 position, float radius, float height, out string label)
    {
        foreach (Collider collider in _colliders)
        {
            if (!IsActive(collider)) continue;
            if (!OverlapsVertical(position.Y, height, collider)) continue;
            if (!CircleOverlapsBox(position, radius, collider)) continue;
            label = collider.Label;
            return true;
        }
        label = string.Empty;
        return false;
    }

    public StationCameraCollision ResolveCameraPosition(Vector3 pivot, Vector3 desired, float cameraRadius = 0.30f, float safetyOffset = 0.12f, float minimumDistance = 0.58f)
    {
        Vector3 delta = desired - pivot;
        float desiredDistance = delta.Length();
        if (desiredDistance <= 0.0001f) return new StationCameraCollision(false, desired, string.Empty);

        Vector3 direction = delta / desiredDistance;
        float nearestDistance = desiredDistance;
        string nearestLabel = string.Empty;
        foreach (Collider collider in _colliders)
        {
            if (!IsActive(collider)) continue;
            Vector3 min = new(collider.Min.X - cameraRadius, collider.MinY - cameraRadius, collider.Min.Y - cameraRadius);
            Vector3 max = new(collider.Max.X + cameraRadius, collider.MaxY + cameraRadius, collider.Max.Y + cameraRadius);
            if (!SegmentIntersectsAabb(pivot, delta, min, max, out float entry)) continue;
            float hitDistance = MathHelper.Clamp(entry * desiredDistance - safetyOffset, minimumDistance, desiredDistance);
            if (hitDistance < nearestDistance)
            {
                nearestDistance = hitDistance;
                nearestLabel = collider.Label;
            }
        }

        bool hit = !string.IsNullOrEmpty(nearestLabel);
        return new StationCameraCollision(hit, pivot + direction * nearestDistance, nearestLabel);
    }

    /// <summary>Line-of-sight test against active solid colliders (used for world signage occlusion).</summary>
    public bool IsSegmentClear(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        foreach (Collider collider in _colliders)
        {
            if (!IsActive(collider)) continue;
            Vector3 min = new(collider.Min.X, collider.MinY, collider.Min.Y);
            Vector3 max = new(collider.Max.X, collider.MaxY, collider.Max.Y);
            if (SegmentIntersectsAabb(from, delta, min, max, out float entry) && entry > 0.001f && entry < 0.995f) return false;
        }
        return true;
    }

    private bool TryResolveAxis(Vector3 current, Vector3 candidate, float capsuleHeight, bool grounded, ref Vector3 result, ref Vector3 wallNormal, bool axisX)
    {
        foreach (Collider collider in _colliders)
        {
            if (!IsActive(collider)) continue;
            if (!OverlapsVertical(candidate.Y, capsuleHeight, collider) || !CircleOverlapsBox(candidate, CapsuleControllerMath.Radius, collider)) continue;
            float step = collider.MaxY - current.Y;
            if (grounded && step > 0.0f && step <= CapsuleControllerMath.MaxStepHeight)
            {
                result = new Vector3(candidate.X, collider.MaxY, candidate.Z);
                continue;
            }
            Vector2 center = new(candidate.X, candidate.Z);
            Vector2 nearest = new(MathHelper.Clamp(center.X, collider.Min.X, collider.Max.X), MathHelper.Clamp(center.Y, collider.Min.Y, collider.Max.Y));
            Vector2 difference = center - nearest;
            if (difference.LengthSquared() > 0.00001f)
            {
                difference.Normalize();
                wallNormal = new Vector3(difference.X, 0.0f, difference.Y);
            }
            else
            {
                wallNormal = axisX
                    ? new Vector3(candidate.X > (collider.Min.X + collider.Max.X) * 0.5f ? 1 : -1, 0, 0)
                    : new Vector3(0, 0, candidate.Z > (collider.Min.Y + collider.Max.Y) * 0.5f ? 1 : -1);
            }
            return false;
        }
        result = candidate;
        return true;
    }

    private bool IsActive(Collider collider)
    {
        if (collider.DoorId == null) return true;
        return _doors[collider.DoorId].Controller.BlocksTraversal;
    }

    private static bool OverlapsVertical(float bottom, float height, Collider collider) =>
        bottom < collider.MaxY - CapsuleControllerMath.Skin && bottom + height > collider.MinY + CapsuleControllerMath.Skin;

    private static bool CircleOverlapsBox(Vector3 position, float radius, Collider collider)
    {
        Vector2 nearest = new(MathHelper.Clamp(position.X, collider.Min.X, collider.Max.X), MathHelper.Clamp(position.Z, collider.Min.Y, collider.Max.Y));
        return Vector2.DistanceSquared(new Vector2(position.X, position.Z), nearest) < radius * radius;
    }

    private static bool SegmentIntersectsAabb(Vector3 origin, Vector3 delta, Vector3 min, Vector3 max, out float entry)
    {
        float tMin = 0.0f;
        float tMax = 1.0f;
        for (int axis = 0; axis < 3; axis++)
        {
            float o = axis == 0 ? origin.X : axis == 1 ? origin.Y : origin.Z;
            float d = axis == 0 ? delta.X : axis == 1 ? delta.Y : delta.Z;
            float lo = axis == 0 ? min.X : axis == 1 ? min.Y : min.Z;
            float hi = axis == 0 ? max.X : axis == 1 ? max.Y : max.Z;
            if (MathF.Abs(d) < 0.00001f)
            {
                if (o < lo || o > hi)
                {
                    entry = 0.0f;
                    return false;
                }
                continue;
            }
            float inverse = 1.0f / d;
            float t0 = (lo - o) * inverse;
            float t1 = (hi - o) * inverse;
            if (t0 > t1) (t0, t1) = (t1, t0);
            tMin = MathF.Max(tMin, t0);
            tMax = MathF.Min(tMax, t1);
            if (tMin > tMax)
            {
                entry = 0.0f;
                return false;
            }
        }
        entry = tMin;
        return tMax >= 0.0f && tMin <= 1.0f;
    }

    // ------------------------------------------------------------------
    // Rendering
    // ------------------------------------------------------------------

    /// <summary>
    /// Resolves material textures through the content pipeline and bakes
    /// geometry. A missing texture falls back to a flat 1x1 tint (and is
    /// reported) rather than failing the scene.
    /// </summary>
    public IReadOnlyList<string> LoadGraphics(Microsoft.Xna.Framework.Content.ContentManager content, GraphicsDevice graphicsDevice, IReadOnlyDictionary<string, Texture2D>? proceduralTextures = null)
    {
        List<string> report = new();
        _graphicsDevice = graphicsDevice;
        _effect = new BasicEffect(graphicsDevice)
        {
            TextureEnabled = true,
            VertexColorEnabled = true,
            LightingEnabled = false,
            FogEnabled = false,
        };
        Texture2D white = new(graphicsDevice, 1, 1);
        white.SetData(new[] { Color.White });
        foreach (Material material in _materials.Values)
        {
            material.OwnedTexture?.Dispose();
            material.OwnedTexture = null;
            if (material.TextureAsset == null)
            {
                material.Texture = white;
                continue;
            }
            if (material.TextureAsset.StartsWith("procedural:", StringComparison.Ordinal))
            {
                string key = material.TextureAsset.Substring("procedural:".Length);
                if (proceduralTextures != null && proceduralTextures.TryGetValue(key, out Texture2D? generated))
                {
                    material.Texture = generated;
                    report.Add($"{material.Key}: procedural '{key}'");
                }
                else
                {
                    material.Texture = white;
                    report.Add($"{material.Key}: procedural '{key}' unavailable; flat tint");
                }
                continue;
            }
            try
            {
                material.Texture = content.Load<Texture2D>(material.TextureAsset);
                report.Add($"{material.Key}: loaded {material.TextureAsset} ({material.Texture.Width}x{material.Texture.Height}, {material.Texture.Format})");
            }
            catch (Exception ex)
            {
                material.Texture = white;
                report.Add($"{material.Key}: MISSING {material.TextureAsset} -> flat tint ({ex.GetType().Name}: {ex.Message})");
            }
        }
        _whiteTexture = white;
        Bake();
        return report;
    }

    private Texture2D? _whiteTexture;

    /// <summary>Builds static batches and door meshes with baked lighting.</summary>
    public void Bake()
    {
        _staticBatches.Clear();
        foreach (Door door in _doors.Values) door.Batches.Clear();
        Dictionary<string, BatchBuilder> staticBuilders = new(StringComparer.Ordinal);
        Dictionary<(string Door, string Material), BatchBuilder> doorBuilders = new();
        int vertexCount = 0;

        foreach (Surface surface in _surfaces)
        {
            Material material = _materials[surface.Material];
            BatchBuilder builder;
            if (surface.DoorId == null)
            {
                if (!staticBuilders.TryGetValue(surface.Material, out builder!))
                {
                    builder = new BatchBuilder(material);
                    staticBuilders[surface.Material] = builder;
                }
            }
            else
            {
                if (!doorBuilders.TryGetValue((surface.DoorId, surface.Material), out builder!))
                {
                    builder = new BatchBuilder(material);
                    doorBuilders[(surface.DoorId, surface.Material)] = builder;
                }
            }
            vertexCount += EmitBox(builder, surface, material);
        }

        foreach (BatchBuilder builder in staticBuilders.Values) _staticBatches.AddRange(builder.Build());
        foreach (((string doorId, string _), BatchBuilder builder) in doorBuilders)
        {
            Door door = _doors[doorId];
            foreach (Batch batch in builder.Build())
            {
                batch.ClosedPositions = new Vector3[batch.Vertices.Length];
                for (int i = 0; i < batch.Vertices.Length; i++) batch.ClosedPositions[i] = batch.Vertices[i].Position;
                door.Batches.Add(batch);
            }
            door.Dirty = true;
        }

        VertexCount = vertexCount;
        _baked = true;
    }

    public void Draw(Matrix view, Matrix projection)
    {
        if (_graphicsDevice == null || _effect == null) return;
        if (!_baked) Bake();
        foreach (Door door in _doors.Values)
        {
            if (!door.Dirty) continue;
            Vector3 offset = door.OpenOffset * door.Controller.Progress;
            foreach (Batch batch in door.Batches)
            {
                for (int i = 0; i < batch.Vertices.Length; i++)
                {
                    VertexPositionColorTexture v = batch.Vertices[i];
                    batch.Vertices[i] = new VertexPositionColorTexture(batch.ClosedPositions![i] + offset, v.Color, v.TextureCoordinate);
                }
            }
            door.Dirty = false;
        }

        _graphicsDevice.BlendState = BlendState.Opaque;
        _graphicsDevice.DepthStencilState = DepthStencilState.Default;
        _graphicsDevice.RasterizerState = RasterizerState.CullNone;
        _graphicsDevice.SamplerStates[0] = SamplerState.AnisotropicWrap;
        _effect.View = view;
        _effect.Projection = projection;
        _effect.World = Matrix.Identity;
        _effect.DiffuseColor = Vector3.One;
        _effect.Alpha = 1.0f;

        foreach (Batch batch in _staticBatches) DrawBatch(batch);
        foreach (Door door in _doors.Values)
            foreach (Batch batch in door.Batches) DrawBatch(batch);

        // Emissive fixtures get a soft additive bloom pass.
        _graphicsDevice.BlendState = BlendState.Additive;
        _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
        _effect.Alpha = 0.35f;
        foreach (Batch batch in _staticBatches) if (batch.Emissive) DrawBatch(batch);
        _effect.Alpha = 1.0f;
        _graphicsDevice.BlendState = BlendState.Opaque;
        _graphicsDevice.DepthStencilState = DepthStencilState.Default;
    }

    private void DrawBatch(Batch batch)
    {
        _effect!.Texture = batch.Material.Texture ?? _whiteTexture;
        _effect.CurrentTechnique.Passes[0].Apply();
        _graphicsDevice!.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, batch.Vertices, 0, batch.Vertices.Length, batch.Indices, 0, batch.Indices.Length / 3);
    }

    private int EmitBox(BatchBuilder builder, Surface surface, Material material)
    {
        Vector3 min = surface.Min;
        Vector3 max = surface.Max;
        int before = builder.VertexCount;
        // +X / -X faces span Z (u) and Y (v).
        EmitFace(builder, surface, material, new Vector3(max.X, min.Y, min.Z), Vector3.UnitZ * (max.Z - min.Z), Vector3.UnitY * (max.Y - min.Y), Vector3.UnitX);
        EmitFace(builder, surface, material, new Vector3(min.X, min.Y, max.Z), -Vector3.UnitZ * (max.Z - min.Z), Vector3.UnitY * (max.Y - min.Y), -Vector3.UnitX);
        // +Z / -Z faces span X (u) and Y (v).
        EmitFace(builder, surface, material, new Vector3(max.X, min.Y, max.Z), -Vector3.UnitX * (max.X - min.X), Vector3.UnitY * (max.Y - min.Y), Vector3.UnitZ);
        EmitFace(builder, surface, material, new Vector3(min.X, min.Y, min.Z), Vector3.UnitX * (max.X - min.X), Vector3.UnitY * (max.Y - min.Y), -Vector3.UnitZ);
        // +Y / -Y faces span X (u) and Z (v).
        EmitFace(builder, surface, material, new Vector3(min.X, max.Y, min.Z), Vector3.UnitX * (max.X - min.X), Vector3.UnitZ * (max.Z - min.Z), Vector3.UnitY);
        EmitFace(builder, surface, material, new Vector3(min.X, min.Y, max.Z), Vector3.UnitX * (max.X - min.X), -Vector3.UnitZ * (max.Z - min.Z), -Vector3.UnitY);
        return builder.VertexCount - before;
    }

    private void EmitFace(BatchBuilder builder, Surface surface, Material material, Vector3 origin, Vector3 uAxis, Vector3 vAxis, Vector3 normal)
    {
        float uLength = uAxis.Length();
        float vLength = vAxis.Length();
        if (uLength < 0.0001f || vLength < 0.0001f) return;
        float cell = surface.Emissive ? 1000.0f : MathF.Max(0.25f, MaxCellSize);
        int uCells = Math.Max(1, (int)MathF.Ceiling(uLength / cell));
        int vCells = Math.Max(1, (int)MathF.Ceiling(vLength / cell));
        float tile = material.TileMetres;

        int start = builder.Reserve((uCells + 1) * (vCells + 1));
        for (int vy = 0; vy <= vCells; vy++)
        {
            for (int ux = 0; ux <= uCells; ux++)
            {
                Vector3 position = origin + uAxis * (ux / (float)uCells) + vAxis * (vy / (float)vCells);
                Vector2 uv = WorldUv(position, normal, tile);
                Color color = surface.Emissive || material.Unlit
                    ? new Color(material.Tint.ToVector3())
                    : new Color(material.Tint.ToVector3() * Light(position, normal));
                builder.Add(new VertexPositionColorTexture(position, color, uv));
            }
        }
        for (int vy = 0; vy < vCells; vy++)
        {
            for (int ux = 0; ux < uCells; ux++)
            {
                int a = start + vy * (uCells + 1) + ux;
                int b = a + 1;
                int c = a + (uCells + 1) + 1;
                int d = a + (uCells + 1);
                builder.AddTriangle(a, b, c);
                builder.AddTriangle(a, c, d);
            }
        }
        if (surface.Emissive) builder.Emissive = true;
    }

    private static Vector2 WorldUv(Vector3 position, Vector3 normal, float tile)
    {
        // Planar world-space projection keeps texel density constant across
        // every wall, floor and prop, regardless of box size.
        if (MathF.Abs(normal.X) > 0.5f) return new Vector2(position.Z / tile, -position.Y / tile);
        if (MathF.Abs(normal.Z) > 0.5f) return new Vector2(position.X / tile, -position.Y / tile);
        return new Vector2(position.X / tile, position.Z / tile);
    }

    /// <summary>Lambert + distance falloff from the baked point lights, plus ambient.</summary>
    public Vector3 Light(Vector3 position, Vector3 normal)
    {
        Vector3 total = _ambient;
        foreach (InteriorLight light in _lights)
        {
            Vector3 toLight = light.Position - position;
            float distance = toLight.Length();
            if (distance >= light.Radius || distance < 0.0001f) continue;
            float lambert = Vector3.Dot(normal, toLight / distance);
            if (lambert <= 0.0f) continue;
            // Between linear and quadratic: keeps rooms evenly lit without a hard hotspot.
            float falloff = 1.0f - distance / light.Radius;
            falloff *= 0.45f + 0.55f * falloff;
            total += light.Color * (0.25f + 0.75f * lambert) * falloff;
        }
        return Vector3.Min(total, new Vector3(1.6f));
    }

    public void Dispose()
    {
        _effect?.Dispose();
        _effect = null;
        _whiteTexture?.Dispose();
        _whiteTexture = null;
        _staticBatches.Clear();
        foreach (Door door in _doors.Values) door.Batches.Clear();
        _graphicsDevice = null;
        _baked = false;
    }

    private sealed record Surface(Vector3 Min, Vector3 Max, string Material, string? DoorId, bool Emissive);

    private sealed record Collider(Vector2 Min, Vector2 Max, float MinY, float MaxY, string Label, string? DoorId);

    private sealed class Material
    {
        public Material(string key, string? textureAsset, Color tint, float tileMetres, bool unlit)
        {
            Key = key;
            TextureAsset = textureAsset;
            Tint = tint;
            TileMetres = tileMetres;
            Unlit = unlit;
        }

        public string Key { get; }
        public string? TextureAsset { get; }
        public Color Tint { get; }
        public float TileMetres { get; }
        public bool Unlit { get; }
        public Texture2D? Texture { get; set; }
        public Texture2D? OwnedTexture { get; set; }
    }

    private sealed class Door
    {
        public Door(StationDoorController controller, Vector3 openOffset)
        {
            Controller = controller;
            OpenOffset = openOffset;
        }

        public StationDoorController Controller { get; }
        public Vector3 OpenOffset { get; }
        public List<Batch> Batches { get; } = new();
        public bool Dirty { get; set; } = true;
    }

    private sealed class Batch
    {
        public Batch(Material material, VertexPositionColorTexture[] vertices, short[] indices, bool emissive)
        {
            Material = material;
            Vertices = vertices;
            Indices = indices;
            Emissive = emissive;
        }

        public Material Material { get; }
        public VertexPositionColorTexture[] Vertices { get; }
        public short[] Indices { get; }
        public bool Emissive { get; }
        public Vector3[]? ClosedPositions { get; set; }
    }

    /// <summary>Accumulates vertices, splitting at the 16-bit index limit (Reach profile safe).</summary>
    private sealed class BatchBuilder
    {
        private const int MaxVertices = 32000;
        private readonly Material _material;
        private readonly List<(List<VertexPositionColorTexture> Vertices, List<short> Indices)> _chunks = new();
        private List<VertexPositionColorTexture> _vertices = new();
        private List<short> _indices = new();
        private int _chunkBase;

        public BatchBuilder(Material material)
        {
            _material = material;
            _chunks.Add((_vertices, _indices));
        }

        public bool Emissive { get; set; }
        public int VertexCount { get; private set; }

        /// <summary>Ensures the next <paramref name="count"/> vertices land in one chunk; returns the absolute start index.</summary>
        public int Reserve(int count)
        {
            if (_vertices.Count + count > MaxVertices)
            {
                _vertices = new List<VertexPositionColorTexture>();
                _indices = new List<short>();
                _chunks.Add((_vertices, _indices));
                _chunkBase = VertexCount;
            }
            return VertexCount;
        }

        public void Add(VertexPositionColorTexture vertex)
        {
            _vertices.Add(vertex);
            VertexCount++;
        }

        public void AddTriangle(int a, int b, int c)
        {
            _indices.Add((short)(a - _chunkBase));
            _indices.Add((short)(b - _chunkBase));
            _indices.Add((short)(c - _chunkBase));
        }

        public IEnumerable<Batch> Build()
        {
            foreach ((List<VertexPositionColorTexture> vertices, List<short> indices) in _chunks)
            {
                if (vertices.Count == 0) continue;
                yield return new Batch(_material, vertices.ToArray(), indices.ToArray(), Emissive);
            }
        }
    }
}
