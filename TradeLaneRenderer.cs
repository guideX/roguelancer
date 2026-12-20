using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Roguelancer
{
    /// <summary>
    /// Presentation for trade lanes built from the LANE_RING asset
    /// (Content/BASES/LANE_RING, source in its source/ folder).
    ///
    /// One physical ring structure is drawn per ring index, centred between the
    /// forward and reverse rails (they share the ring's opening). Gameplay data
    /// is read only: positions, pulses, disruption and the player's transit.
    ///
    /// Layers
    ///  * Structure (opaque, custom shader, 3 LODs, frustum culled)
    ///  * Emitters  (opaque emissive: chase lights, lane-wide light sequence,
    ///               pass-through pulse, blinking nav beacons)
    ///  * Effects   (additive, depth-read): corridor energy ribbons with
    ///               scrolling streaks, emitter halos, pass-through flash, and
    ///               in-lane speed streaks with an acceleration ramp
    /// </summary>
    public sealed class TradeLaneRenderer
    {
        public const string AssetBasePath = "BASES/LANE_RING/lane_ring";

        /// <summary>The asset is authored for ring_scale 5 (1 Blender unit = 1 world unit).</summary>
        private const float AuthoredRingScale = 5f;
        private const float NozzleRadius = 78f;     // authored units (R_IN - 18)
        private const float StructureRadius = 200f; // authored bounding radius
        private const float Lod0Distance = 2400f;
        private const float Lod1Distance = 7500f;
        private const float EffectFadeDistance = 32000f;

        // Lane-wide light sequence: a pulse of light runs ring to ring along the route.
        private const float SequenceRate = 0.32f;     // sequences per second
        private const float SequenceSpacing = 0.11f;  // phase delay between neighbouring rings

        private static readonly Vector3 BeaconColor = new(1.0f, 0.55f, 0.25f);
        private static readonly Vector3 HullLight = new(1.0f, 0.96f, 0.9f);
        private static readonly Vector3 HullAmbient = new(0.15f, 0.17f, 0.21f);

        private enum PartKind { Hull, EmitStatic, EmitChase, Beacon }

        private sealed class PartInfo
        {
            public ModelMeshPart Part;
            public PartKind Kind;
            public Vector3 BaseColor;
            public Matrix Bone;
        }

        private readonly GraphicsDevice _device;
        private readonly List<PartInfo>[] _lodParts = new List<PartInfo>[3];
        private Effect _effect;
        private EffectTechnique _hullTechnique;
        private EffectTechnique _emitTechnique;
        private Texture2D _panelTexture;
        private Texture2D _streakTexture;
        private Texture2D _glowTexture;
        private BasicEffect _additive;

        private float _time;
        private VertexPositionColorTexture[] _vertices = new VertexPositionColorTexture[4096];
        private int _vertexCount;

        // In-lane travel presentation
        private const int StreakCount = 130;
        private readonly Vector3[] _streaks = new Vector3[StreakCount];
        private readonly float[] _streakSeed = new float[StreakCount];
        private readonly Random _random = new(2003);
        private bool _wasInTransit;
        private float _transitTime;
        private float _exitTime = 10f;
        private Vector3 _travelDirection = Vector3.Forward;
        private Vector3 _shipPosition;

        public bool IsReady { get; private set; }

        /// <summary>0..1 eased travel intensity: ramps up on lane entry, decays on exit.</summary>
        public float TransitIntensity { get; private set; }

        /// <summary>0..1 brief flash on lane entry (HUD overlay).</summary>
        public float EntryFlash { get; private set; }

        private TradeLaneRenderer(GraphicsDevice device)
        {
            _device = device;
        }

        public static TradeLaneRenderer TryCreate(ContentManager content, GraphicsDevice device)
        {
            if (content == null || device == null)
                return null;
            var renderer = new TradeLaneRenderer(device);
            try
            {
                renderer.Load(content);
                return renderer;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TRADELANES] Lane ring renderer unavailable, using legacy rings: {ex.Message}");
                return null;
            }
        }

        public static bool UsesLaneRingAsset(TradeLane lane)
        {
            string path = lane?.Config?.ModelPath;
            return string.IsNullOrWhiteSpace(path) ||
                   string.Equals(path.Trim(), AssetBasePath, StringComparison.OrdinalIgnoreCase);
        }

        private void Load(ContentManager content)
        {
            _effect = content.Load<Effect>("SHADERS/TradeLaneRing");
            _hullTechnique = _effect.Techniques["Hull"];
            _emitTechnique = _effect.Techniques["Emissive"];
            _panelTexture = content.Load<Texture2D>("BASES/LANE_RING/lane_ring_panels");
            _streakTexture = content.Load<Texture2D>("BASES/LANE_RING/lane_streak");
            _glowTexture = content.Load<Texture2D>("BASES/LANE_RING/lane_glow");

            for (int lod = 0; lod < 3; lod++)
            {
                Model model = content.Load<Model>($"{AssetBasePath}_lod{lod}");
                var bones = new Matrix[model.Bones.Count];
                model.CopyAbsoluteBoneTransformsTo(bones);
                var parts = new List<PartInfo>();
                foreach (ModelMesh mesh in model.Meshes)
                {
                    PartKind kind = ClassifyMesh(mesh.Name);
                    foreach (ModelMeshPart part in mesh.MeshParts)
                    {
                        if (kind == PartKind.Hull && !HasElement(part, VertexElementUsage.Color))
                            throw new InvalidOperationException($"{mesh.Name} has no vertex colour (baked AO) channel");
                        if (!HasElement(part, VertexElementUsage.TextureCoordinate))
                            throw new InvalidOperationException($"{mesh.Name} has no UV channel");
                        Vector3 color = part.Effect is BasicEffect basic ? basic.DiffuseColor : new Vector3(0.6f);
                        parts.Add(new PartInfo { Part = part, Kind = kind, BaseColor = color, Bone = bones[mesh.ParentBone.Index] });
                    }
                }
                // opaque hull first, emitters after (keeps state changes low)
                parts.Sort((a, b) => a.Kind.CompareTo(b.Kind));
                if (lod == 0)
                {
                    float radius = 0f;
                    foreach (ModelMesh mesh in model.Meshes)
                        radius = Math.Max(radius, mesh.BoundingSphere.Radius);
                    Console.WriteLine($"[TRADELANES] lane ring LOD0 model-space radius {radius:0.##} (authored ~{StructureRadius:0})");
                }
                _lodParts[lod] = parts;
            }

            _additive = new BasicEffect(_device)
            {
                TextureEnabled = true,
                VertexColorEnabled = true,
                LightingEnabled = false,
                FogEnabled = false,
            };

            for (int i = 0; i < StreakCount; i++)
                _streakSeed[i] = (float)_random.NextDouble();

            IsReady = true;
            Console.WriteLine($"[TRADELANES] Lane ring renderer ready ({_lodParts[0].Count}/{_lodParts[1].Count}/{_lodParts[2].Count} parts per LOD)");
        }

        private static PartKind ClassifyMesh(string name)
        {
            name ??= string.Empty;
            if (name.Contains("EmitChase", StringComparison.OrdinalIgnoreCase)) return PartKind.EmitChase;
            if (name.Contains("EmitStatic", StringComparison.OrdinalIgnoreCase)) return PartKind.EmitStatic;
            if (name.Contains("Beacon", StringComparison.OrdinalIgnoreCase)) return PartKind.Beacon;
            return PartKind.Hull;
        }

        private static bool HasElement(ModelMeshPart part, VertexElementUsage usage)
        {
            foreach (VertexElement element in part.VertexBuffer.VertexDeclaration.GetVertexElements())
            {
                if (element.VertexElementUsage == usage && element.UsageIndex == 0)
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ update

        public void Update(float deltaTime, Ship playerShip, TradeLane activeLane)
        {
            if (!IsReady)
                return;
            deltaTime = MathHelper.Clamp(deltaTime, 0f, 0.1f);
            _time += deltaTime;
            if (_time > 100000f)
                _time -= 100000f;

            bool inTransit = activeLane != null && activeLane.IsActive && playerShip != null;
            if (inTransit)
            {
                _shipPosition = playerShip.Position;
                Vector3 forward = activeLane.GetTravelForward();
                if (forward.LengthSquared() > 0.0001f)
                    _travelDirection = Vector3.Normalize(forward);
                if (!_wasInTransit)
                {
                    _transitTime = 0f;
                    EntryFlash = 1f;
                    SeedStreaks();
                }
                _transitTime += deltaTime;
                _exitTime = 0f;
                // eased ramp: the lane "catches" the ship and accelerates it
                float t = MathHelper.Clamp(_transitTime / 1.4f, 0f, 1f);
                TransitIntensity = t * t * (3f - 2f * t);
            }
            else
            {
                if (playerShip != null)
                    _shipPosition = playerShip.Position;
                _exitTime += deltaTime;
                TransitIntensity = MathHelper.Max(0f, TransitIntensity - deltaTime / 0.9f);
            }
            _wasInTransit = inTransit;
            EntryFlash = MathHelper.Max(0f, EntryFlash - deltaTime / 0.45f);

            if (TransitIntensity > 0f)
                RecycleStreaks();
        }

        private void SeedStreaks()
        {
            for (int i = 0; i < StreakCount; i++)
                _streaks[i] = SpawnStreak(-150f, 1800f);
        }

        private Vector3 SpawnStreak(float minAhead, float maxAhead)
        {
            BuildBasis(_travelDirection, out Vector3 right, out Vector3 up);
            float angle = (float)(_random.NextDouble() * MathHelper.TwoPi);
            // bias toward a tube around the ship, leaving the immediate flight path clear
            float radius = MathHelper.Lerp(34f, 190f, (float)Math.Pow(_random.NextDouble(), 0.8));
            float ahead = MathHelper.Lerp(minAhead, maxAhead, (float)_random.NextDouble());
            return _shipPosition + _travelDirection * ahead +
                   (right * (float)Math.Cos(angle) + up * (float)Math.Sin(angle)) * radius;
        }

        private void RecycleStreaks()
        {
            for (int i = 0; i < StreakCount; i++)
            {
                float along = Vector3.Dot(_streaks[i] - _shipPosition, _travelDirection);
                Vector3 lateral = _streaks[i] - _shipPosition - _travelDirection * along;
                if (along < -220f || along > 2600f || lateral.LengthSquared() > 260f * 260f)
                    _streaks[i] = SpawnStreak(900f, 1900f);
            }
        }

        // ------------------------------------------------------------------ helpers

        private static float Wave(float phase)
        {
            float c = 0.5f + 0.5f * (float)Math.Cos(phase * MathHelper.TwoPi);
            c *= c; c *= c; c *= c; // ^8: short, distinct pulse
            return c;
        }

        internal static Matrix CreateOrientation(Vector3 forward)
        {
            if (forward.LengthSquared() < 0.0001f || !TradeLaneStateSanitizer.IsFinite(forward))
                forward = Vector3.Forward;
            BuildBasis(Vector3.Normalize(forward), out Vector3 right, out Vector3 up);
            return new Matrix(
                right.X, right.Y, right.Z, 0,
                up.X, up.Y, up.Z, 0,
                forward.X, forward.Y, forward.Z, 0,
                0, 0, 0, 1);
        }

        private static void BuildBasis(Vector3 forward, out Vector3 right, out Vector3 up)
        {
            Vector3 tentativeUp = Math.Abs(Vector3.Dot(forward, Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up;
            right = Vector3.Normalize(Vector3.Cross(tentativeUp, forward));
            up = Vector3.Cross(forward, right);
        }

        private struct RingVisual
        {
            public Vector3 Center;
            public float Scale;
            public float Energy;
            public float Pulse;
            public bool Operational;
            public int Index;
        }

        private static readonly List<RingVisual> Scratch = new(64);

        private void CollectRings(TradeLane lane, bool laneActive)
        {
            Scratch.Clear();
            int count = Math.Min(lane.ForwardRings.Count, lane.ReverseRings.Count);
            for (int i = 0; i < count; i++)
            {
                TradelaneRing fwd = lane.ForwardRings[i];
                TradelaneRing rev = lane.ReverseRings[i];
                if (fwd == null || rev == null || (fwd.IsDestroyed && rev.IsDestroyed))
                    continue;
                bool operational = lane.IsRingSegmentOperational(i);
                float pulse = Math.Max(fwd.PulseIntensity, rev.PulseIntensity);
                float energy;
                if (!operational)
                {
                    // disrupted: dim, unsteady emitters
                    float flicker = (float)Math.Sin(_time * 23f + i * 1.7f) * (float)Math.Sin(_time * 7.3f + i);
                    energy = 0.12f + 0.18f * Math.Max(0f, flicker);
                }
                else
                {
                    float seqFwd = Wave(_time * SequenceRate - i * SequenceSpacing);
                    float seqRev = Wave(_time * SequenceRate * 0.85f - (count - 1 - i) * SequenceSpacing + 0.5f);
                    energy = 0.8f + 0.5f * seqFwd + 0.28f * seqRev + 1.3f * pulse;
                    if (laneActive)
                        energy *= 1.12f;
                }
                Scratch.Add(new RingVisual
                {
                    Center = (fwd.Position + rev.Position) * 0.5f,
                    Scale = fwd.Scale / AuthoredRingScale,
                    Energy = energy,
                    Pulse = operational ? pulse : 0f,
                    Operational = operational,
                    Index = i,
                });
            }
        }

        // ------------------------------------------------------------------ structure pass

        public void DrawStructures(IEnumerable<TradeLane> lanes, Matrix view, Matrix projection, Vector3 lightDirection, TradeLane activeLane)
        {
            if (!IsReady || lanes == null)
                return;

            Vector3 cameraPosition = Matrix.Invert(view).Translation;
            var frustum = new BoundingFrustum(view * projection);
            Matrix viewProjection = view * projection;
            Vector3 light = lightDirection.LengthSquared() > 0.0001f ? Vector3.Normalize(lightDirection) : new Vector3(-0.5f, -0.6f, -0.6f);

            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;
            _device.SamplerStates[0] = SamplerState.LinearWrap;

            EffectParameterCollection p = _effect.Parameters;
            p["ViewProjection"].SetValue(viewProjection);
            p["CameraPosition"].SetValue(cameraPosition);
            p["LightDirection"].SetValue(light);
            p["LightColor"].SetValue(HullLight);
            p["AmbientColor"].SetValue(HullAmbient);
            p["PanelTexture"].SetValue(_panelTexture);

            foreach (TradeLane lane in lanes)
            {
                if (lane == null || !UsesLaneRingAsset(lane))
                    continue;
                Matrix orientation = CreateOrientation(lane.LaneDirection);
                Vector3 energyColor = lane.Config.RingColor.ToVector3();
                CollectRings(lane, ReferenceEquals(lane, activeLane) && lane.IsActive);

                for (int r = 0; r < Scratch.Count; r++)
                {
                    RingVisual ring = Scratch[r];
                    if (frustum.Contains(new BoundingSphere(ring.Center, StructureRadius * ring.Scale)) == ContainmentType.Disjoint)
                        continue;
                    float distance = Vector3.Distance(cameraPosition, ring.Center) / Math.Max(ring.Scale, 0.01f);
                    int lod = distance < Lod0Distance ? 0 : distance < Lod1Distance ? 1 : 2;
                    Matrix ringWorld = Matrix.CreateScale(ring.Scale) * orientation * Matrix.CreateTranslation(ring.Center);
                    DrawRing(_lodParts[lod], ringWorld, ring, energyColor);
                }
            }
        }

        private void DrawRing(List<PartInfo> parts, Matrix ringWorld, RingVisual ring, Vector3 energyColor)
        {
            EffectParameterCollection p = _effect.Parameters;
            float chase = (_time * 0.22f + ring.Index * 0.37f) % 1f;
            float beaconPhase = (_time * 0.62f + ring.Index * 0.13f) % 1f;
            float beacon = beaconPhase < 0.1f ? 1.6f : 0.12f;

            for (int i = 0; i < parts.Count; i++)
            {
                PartInfo info = parts[i];
                ModelMeshPart part = info.Part;
                if (part.PrimitiveCount <= 0)
                    continue;
                p["World"].SetValue(info.Bone * ringWorld);
                switch (info.Kind)
                {
                    case PartKind.Hull:
                        _effect.CurrentTechnique = _hullTechnique;
                        p["BaseColor"].SetValue(info.BaseColor);
                        p["EnergyColor"].SetValue(energyColor);
                        p["BounceLevel"].SetValue(ring.Operational ? 0.10f + 0.06f * ring.Energy : 0.02f);
                        break;
                    case PartKind.Beacon:
                        _effect.CurrentTechnique = _emitTechnique;
                        p["EnergyColor"].SetValue(BeaconColor);
                        p["EnergyLevel"].SetValue(beacon);
                        p["ChaseAmount"].SetValue(0f);
                        break;
                    default:
                        _effect.CurrentTechnique = _emitTechnique;
                        p["EnergyColor"].SetValue(Vector3.Lerp(energyColor, new Vector3(0.75f), 0.18f) * 0.72f);
                        p["EnergyLevel"].SetValue(ring.Energy);
                        p["ChaseAmount"].SetValue(info.Kind == PartKind.EmitChase && ring.Operational ? 0.75f : 0f);
                        p["ChasePosition"].SetValue(chase);
                        break;
                }

                _device.SetVertexBuffer(part.VertexBuffer);
                _device.Indices = part.IndexBuffer;
                foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, part.VertexOffset, part.StartIndex, part.PrimitiveCount);
                }
            }
        }

        // ------------------------------------------------------------------ effects pass

        public void DrawEffects(IEnumerable<TradeLane> lanes, Matrix view, Matrix projection, TradeLane activeLane)
        {
            if (!IsReady || lanes == null)
                return;

            Matrix inverseView = Matrix.Invert(view);
            Vector3 cameraPosition = inverseView.Translation;
            Vector3 cameraRight = inverseView.Right;
            Vector3 cameraUp = inverseView.Up;

            BlendState oldBlend = _device.BlendState;
            DepthStencilState oldDepth = _device.DepthStencilState;
            RasterizerState oldRaster = _device.RasterizerState;
            _device.BlendState = BlendState.Additive;
            _device.DepthStencilState = DepthStencilState.DepthRead;
            _device.RasterizerState = RasterizerState.CullNone;

            _additive.View = view;
            _additive.Projection = projection;
            _additive.World = Matrix.Identity;

            // 1) corridor ribbons
            _vertexCount = 0;
            foreach (TradeLane lane in lanes)
            {
                if (lane == null || !UsesLaneRingAsset(lane))
                    continue;
                bool laneActive = ReferenceEquals(lane, activeLane) && lane.IsActive;
                CollectRings(lane, laneActive);
                AppendCorridor(lane, laneActive, cameraPosition);
            }
            Flush(_streakTexture, SamplerState.LinearWrap);

            // 2) emitter halos + pass-through flash
            _vertexCount = 0;
            foreach (TradeLane lane in lanes)
            {
                if (lane == null || !UsesLaneRingAsset(lane))
                    continue;
                bool laneActive = ReferenceEquals(lane, activeLane) && lane.IsActive;
                CollectRings(lane, laneActive);
                AppendHalos(lane, cameraPosition, cameraRight, cameraUp);
            }

            // 3) in-lane speed streaks (same glow texture, same batch)
            if (TransitIntensity > 0.01f)
                AppendSpeedStreaks(cameraPosition);
            Flush(_glowTexture, SamplerState.LinearClamp);

            _device.BlendState = oldBlend;
            _device.DepthStencilState = oldDepth;
            _device.RasterizerState = oldRaster;
        }

        private void AppendCorridor(TradeLane lane, bool laneActive, Vector3 cameraPosition)
        {
            if (Scratch.Count < 2)
                return;
            Color baseColor = lane.Config.RingColor;
            Vector3 energy = baseColor.ToVector3();
            Matrix orientation = CreateOrientation(lane.LaneDirection);
            float scroll = _time * (laneActive ? 2.6f : 0.35f) * (lane.ActiveDirection == TradeLaneDirection.Reverse ? -1f : 1f);
            float baseAlpha = laneActive ? 0.42f : 0.34f;
            const int Slices = 10;

            for (int r = 0; r + 1 < Scratch.Count; r++)
            {
                RingVisual a = Scratch[r];
                RingVisual b = Scratch[r + 1];
                if (b.Index != a.Index + 1 || !a.Operational || !b.Operational)
                    continue; // no corridor across a missing or disrupted ring
                float width = 9f * a.Scale;
                Vector3 legDir = b.Center - a.Center;
                float legLength = legDir.Length();
                if (legLength < 1f)
                    continue;
                // two crossed ribbons; the one facing the camera more is brighter, the other fills edge-on views
                for (int plane = 0; plane < 2; plane++)
                {
                    Vector3 side = (plane == 0 ? orientation.Right : orientation.Up) * width;
                    for (int s = 0; s < Slices; s++)
                    {
                        float t0 = (float)s / Slices;
                        float t1 = (float)(s + 1) / Slices;
                        Vector3 p0 = Vector3.Lerp(a.Center, b.Center, t0);
                        Vector3 p1 = Vector3.Lerp(a.Center, b.Center, t1);
                        float alpha0 = CorridorAlpha(a.Index + t0, Scratch.Count, baseAlpha, p0, cameraPosition, t0);
                        float alpha1 = CorridorAlpha(a.Index + t1, Scratch.Count, baseAlpha, p1, cameraPosition, t1);
                        float u0 = (a.Index + t0) * legLength / 900f - scroll;
                        float u1 = (a.Index + t1) * legLength / 900f - scroll;
                        Color c0 = new Color(energy * alpha0);
                        Color c1 = new Color(energy * alpha1);
                        AppendQuad(p0 - side, p0 + side, p1 + side, p1 - side,
                            new Vector2(u0, 0), new Vector2(u0, 1), new Vector2(u1, 1), new Vector2(u1, 0),
                            c0, c0, c1, c1);
                    }
                }
            }
        }

        private float CorridorAlpha(float ringPosition, int ringCount, float baseAlpha, Vector3 point, Vector3 cameraPosition, float legT)
        {
            float wave = Wave(_time * SequenceRate - ringPosition * SequenceSpacing);
            float waveRev = Wave(_time * SequenceRate * 0.85f - (ringCount - 1 - ringPosition) * SequenceSpacing + 0.5f);
            // brighter near the rings that feed the corridor, softer mid-leg
            float feed = 0.75f + 0.25f * (float)Math.Cos(legT * MathHelper.TwoPi);
            float distance = Vector3.Distance(point, cameraPosition);
            float fade = MathHelper.Clamp(1f - distance / EffectFadeDistance, 0f, 1f);
            float near = MathHelper.Clamp((distance - 80f) / 520f, 0f, 1f); // don't flare across the lens
            return (baseAlpha * feed + 0.55f * wave + 0.3f * waveRev) * fade * near;
        }

        private void AppendHalos(TradeLane lane, Vector3 cameraPosition, Vector3 cameraRight, Vector3 cameraUp)
        {
            Vector3 energy = lane.Config.RingColor.ToVector3();
            Matrix orientation = CreateOrientation(lane.LaneDirection);
            for (int r = 0; r < Scratch.Count; r++)
            {
                RingVisual ring = Scratch[r];
                float distance = Vector3.Distance(cameraPosition, ring.Center);
                float fade = MathHelper.Clamp(1f - distance / EffectFadeDistance, 0f, 1f);
                if (fade <= 0f)
                    continue;
                float level = MathHelper.Clamp(ring.Energy, 0f, 3f);
                // field nozzles at the four diagonal pylons
                for (int k = 0; k < 4; k++)
                {
                    float angle = MathHelper.ToRadians(45f + 90f * k);
                    Vector3 local = new Vector3((float)Math.Cos(angle), (float)Math.Sin(angle), 0f) * NozzleRadius * ring.Scale;
                    Vector3 world = ring.Center + Vector3.TransformNormal(local, orientation);
                    float farBoost = MathHelper.Clamp((distance - 3000f) / 9000f, 0f, 1f);
                    float size = 26f * ring.Scale * (0.85f + 0.25f * level) * (1f + 2.2f * farBoost);
                    AppendBillboard(world, size, new Color(energy * ((0.28f + 0.22f * farBoost) * level * fade)), cameraRight, cameraUp);
                }
                // pass-through flash: the opening fills with light as a ship is launched
                if (ring.Pulse > 0.01f)
                {
                    float size = 150f * ring.Scale * (1.15f - 0.35f * ring.Pulse);
                    AppendBillboard(ring.Center, size, new Color(energy * (0.55f * ring.Pulse * fade)), cameraRight, cameraUp);
                    AppendBillboard(ring.Center, size * 0.35f, new Color(Vector3.Lerp(energy, Vector3.One, 0.5f) * (0.6f * ring.Pulse * fade)), cameraRight, cameraUp);
                }
            }
        }

        private void AppendSpeedStreaks(Vector3 cameraPosition)
        {
            float intensity = TransitIntensity;
            float length = MathHelper.Lerp(25f, 170f, intensity);
            for (int i = 0; i < StreakCount; i++)
            {
                Vector3 head = _streaks[i];
                Vector3 tail = head - _travelDirection * length * (0.6f + 0.8f * _streakSeed[i]);
                Vector3 mid = (head + tail) * 0.5f;
                Vector3 toCamera = cameraPosition - mid;
                float distance = toCamera.Length();
                if (distance < 1f)
                    continue;
                Vector3 side = Vector3.Cross(_travelDirection, toCamera / distance);
                if (side.LengthSquared() < 0.0001f)
                    continue;
                side.Normalize();
                float width = 0.35f + 0.7f * _streakSeed[i];
                float along = Vector3.Dot(head - _shipPosition, _travelDirection);
                float fadeIn = MathHelper.Clamp((1900f - along) / 500f, 0f, 1f);
                float nearFade = MathHelper.Clamp((distance - 40f) / 120f, 0f, 1f); // no lens-wide smears
                float alpha = intensity * fadeIn * nearFade * (0.22f + 0.38f * _streakSeed[i]);
                Color headColor = new Color(new Vector3(0.55f, 0.85f, 1f) * alpha);
                Color tailColor = Color.Transparent;
                // UV.y across the width samples the glow centre line, so edges stay soft
                AppendQuad(head - side * width, head + side * width, tail + side * width, tail - side * width,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                    headColor, headColor, tailColor, tailColor);
            }
        }

        private void AppendBillboard(Vector3 center, float size, Color color, Vector3 right, Vector3 up)
        {
            Vector3 r = right * size;
            Vector3 u = up * size;
            AppendQuad(center - r - u, center + r - u, center + r + u, center - r + u,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0),
                color, color, color, color);
        }

        private void AppendQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud,
            Color ca, Color cb, Color cc, Color cd)
        {
            if (_vertexCount + 6 > _vertices.Length)
                Array.Resize(ref _vertices, _vertices.Length * 2);
            _vertices[_vertexCount++] = new VertexPositionColorTexture(a, ca, ua);
            _vertices[_vertexCount++] = new VertexPositionColorTexture(b, cb, ub);
            _vertices[_vertexCount++] = new VertexPositionColorTexture(c, cc, uc);
            _vertices[_vertexCount++] = new VertexPositionColorTexture(a, ca, ua);
            _vertices[_vertexCount++] = new VertexPositionColorTexture(c, cc, uc);
            _vertices[_vertexCount++] = new VertexPositionColorTexture(d, cd, ud);
        }

        private void Flush(Texture2D texture, SamplerState sampler)
        {
            if (_vertexCount == 0)
                return;
            _additive.Texture = texture;
            _device.SamplerStates[0] = sampler;
            foreach (EffectPass pass in _additive.CurrentTechnique.Passes)
            {
                pass.Apply();
                _device.DrawUserPrimitives(PrimitiveType.TriangleList, _vertices, 0, _vertexCount / 3);
            }
            _vertexCount = 0;
        }
    }
}
