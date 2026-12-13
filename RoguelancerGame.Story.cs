#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Roguelancer {
    /// <summary>
    /// STORY1 development integration: the Liberty Navy detention facility.
    ///
    /// Entry is development-only (<c>--story-detention</c>); default startup,
    /// docking, station sessions and spaceflight are untouched. The facility
    /// reuses the station on-foot stack — <see cref="PlayerCharacter"/>,
    /// <see cref="CharacterCamera"/>, <see cref="StationInteraction"/> and
    /// <see cref="StationDoorController"/> — through <see cref="IInteriorEnvironment"/>.
    /// While the facility is active the space simulation is paused exactly as it
    /// is for a station session.
    /// </summary>
    public partial class RoguelancerGame {
        private StoryLaunchOptions _storyOptions = StoryLaunchOptions.None;
        private bool _storyMode;
        private DetentionFacilityScene? _storyScene;
        private PlayerCharacter? _storyPlayer;
        private CharacterCamera? _storyCamera;
        private readonly List<StationInteraction> _storyInteractions = new();
        private string _storyMessage = string.Empty;
        private float _storyMessageRemaining;
        private bool _storyShowMarkers;
        private bool _storyShowHelp = true;
        private bool _storyEscapeHeld;
        private bool _storyInteractHeld;
        private bool _storyEntryKeyHeld;
        private int _storyEntryCount;
        private StoryTourState? _storyTour;
        // STORY2: on-foot NPC population (reusable character infrastructure).
        private readonly DetentionPopulation _storyPopulation = new();
        private StoryCharacterAssetLibrary? _storyCharacterLibrary;
        private bool _storyShowNpcDiagnostics;
        private StoryCharacterPreview? _storyPreview;
        private bool _storyPreviewAttempted;

        // ------------------------------------------------------------------
        // Entry / exit
        // ------------------------------------------------------------------

        private void InitializeStoryDevelopmentEntry()
        {
            if (!_storyOptions.EnterDetentionAtStartup) return;
            Console.WriteLine("[STORY1] Development entry requested: Liberty Navy detention facility (--story-detention)");
            if (!EnterStoryMode(Keyboard.GetState(), "startup")) return;
            if (_storyOptions.RunTour) BeginStoryTour();
        }

        private bool EnsureStorySceneLoaded()
        {
            if (_storyScene != null && _storyPlayer != null && _storyCamera != null) return true;
            try
            {
                _storyScene = new DetentionFacilityScene();
                IReadOnlyList<string> report = _storyScene.LoadGraphics(Content, GraphicsDevice);
                foreach (string line in report) Console.WriteLine($"[STORY1] material {line}");
                Console.WriteLine($"[STORY1] Geometry baked: surfaces={_storyScene.Geometry.SurfaceCount}, colliders={_storyScene.Geometry.ColliderCount}, vertices={_storyScene.Geometry.VertexCount}, lights={_storyScene.Geometry.Lights.Count}, doors={_storyScene.Doors.Count}");

                _storyCamera = new CharacterCamera(GraphicsDevice) { FirstPerson = !_storyOptions.StartThirdPerson };
                string root = ResolveStationCharacterAssetRoot();
                string modelPath = Path.Combine(root, "Models", "GuyWalking2.glb");
                if (File.Exists(modelPath))
                {
                    _storyPlayer = new PlayerCharacter(GetOrLoadPrototypeAdamAsset(root, modelPath), _storyScene, _stationCharacterSkinningEffect);
                    _storyPlayer.LoadGraphics(GraphicsDevice);
                    Console.WriteLine("[STORY1] Adam uses the shared Prototype Adam character model.");
                }
                else
                {
                    _storyPlayer = new PlayerCharacter(_storyScene);
                    Console.WriteLine($"[STORY1] Prototype Adam model not found at {modelPath}; using the TEMPORARY placeholder body (movement and collision unchanged).");
                }
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[STORY1] Detention facility failed to load: {ex}");
                _storyScene?.Dispose();
                _storyScene = null;
                _storyPlayer = null;
                _storyCamera = null;
                _notificationManager?.ShowMessage("Detention facility unavailable; see debug console", 4f);
                return false;
            }
        }

        private bool EnterStoryMode(KeyboardState keyboardState, string reason)
        {
            if (_stationTestMode || _stationDockUI?.IsDocked == true || _systemMap?.IsVisible == true || _jumpHoleManager?.IsInTransit == true)
            {
                _notificationManager?.ShowMessage("Leave the current station/overlay before entering the detention facility", 3f);
                return false;
            }
            if (!EnsureStorySceneLoaded()) return false;

            _storyScene!.ResetSession();
            _storyPlayer!.ResetToSpawn();
            _storyCamera!.Reset(_storyPlayer.Position, _storyScene.SpawnYawDegrees);
            _storyCamera.SetOrientation(_storyScene.SpawnYawDegrees, _storyScene.SpawnPitchDegrees);
            _storyCamera.Update(_storyPlayer.Position, 0.0f, recenterMouse: false, _storyScene);
            _storyInteractions.Clear();
            _storyInteractions.AddRange(_storyScene.BuildInteractions(SayStory));
            PopulateStoryFacility();
            _storyMessage = "You wake in cell A-3. Liberty Navy Detention Facility LNDF-04.";
            _storyMessageRemaining = 6.0f;
            _storyEscapeHeld = keyboardState.IsKeyDown(Keys.Escape);
            _storyInteractHeld = keyboardState.IsKeyDown(Keys.E);
            _storyEntryKeyHeld = keyboardState.IsKeyDown(Keys.F9);
            _storyMode = true;
            _storyEntryCount++;
            IsMouseVisible = false;
            Window.Title = $"Roguelancer - {DetentionFacilityScene.FacilityDisplayName} (STORY1 development)";
            Mouse.SetPosition(GraphicsDevice.Viewport.Width / 2, GraphicsDevice.Viewport.Height / 2);
            Console.WriteLine($"[STORY1] Entered {DetentionFacilityScene.FacilityId} ({reason}); entry #{_storyEntryCount}; spawn={DetentionFacilityScene.AdamSpawnId} at {FormatVector(_storyPlayer.Position)} dwelling={DetentionFacilityScene.AdamDwellingId}");
            return true;
        }

        private void ExitStoryMode()
        {
            if (!_storyMode) return;
            _storyMode = false;
            _storyInteractions.Clear();
            _storyPopulation.Clear();
            Console.WriteLine("[STORY2] Population cleared on exit (shared character assets stay cached).");
            _storyMessage = string.Empty;
            _storyMessageRemaining = 0.0f;
            IsMouseVisible = !_playerShip.IsFreeFlightMode;
            Window.Title = "Roguelancer";
            _camera?.Follow(_playerShip.Position, _playerShip.Forward, _playerShip.Up, 1.0f);
            _notificationManager?.ShowMessage("Left the detention facility (development). F9 re-enters.", 3f);
            Console.WriteLine("[STORY1] Left the detention facility; space flight resumed unchanged.");
        }

        private void DisposeStoryMode()
        {
            _storyPopulation.Dispose();
            _storyPreview?.Dispose();
            _storyPreview = null;
            _storyCharacterLibrary?.Dispose();
            _storyCharacterLibrary = null;
            _storyPlayer?.Renderer?.Dispose();
            _storyScene?.Dispose();
            _storyScene = null;
            _storyPlayer = null;
            _storyCamera = null;
        }

        private (int Passed, int Failed) RunStory1DetentionSmokeTest()
        {
            try
            {
                return new Story1DetentionSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[STORY1 DETENTION SMOKE] FAIL exception: {ex}");
                return (0, 1);
            }
        }

        /// <summary>
        /// STORY2: (re)builds the NPC population for a fresh visit. Populate is
        /// idempotent, so re-entry replaces rather than duplicates NPCs.
        /// Genuine character models are used automatically when their GLBs are
        /// present; otherwise each NPC is a labelled role placeholder.
        /// </summary>
        private void PopulateStoryFacility()
        {
            if (_storyScene == null) return;
            // Adam resolves from the same directory the Prototype Adam loader uses
            // (Content/Characters/Prototype or the owner's lab content folder).
            _storyCharacterLibrary ??= new StoryCharacterAssetLibrary(
                StoryCharacterCatalog.DefaultRoots(),
                _stationCharacterAssets,
                new Dictionary<string, string> { [StoryCharacterCatalog.AdamId] = ResolveStationCharacterAssetRoot() });
            try
            {
                // Owner-requested temporary stand-in: until each role's own model
                // is supplied, NPCs without one wear the shared Prototype Adam
                // asset (the player's own, parsed once). --story-no-adam-standins
                // restores the labelled role mannequins.
                CharacterAsset? standIn = null;
                if (!_storyOptions.DisableAdamStandIns && _storyPlayer?.HasCharacterModel == true)
                {
                    string adamRoot = ResolveStationCharacterAssetRoot();
                    standIn = GetOrLoadPrototypeAdamAsset(adamRoot, Path.Combine(adamRoot, "Models", "GuyWalking2.glb"));
                }
                _storyPopulation.Populate(_storyScene, _storyCharacterLibrary, GraphicsDevice, _stationCharacterSkinningEffect, standIn);
            }
            catch (Exception ex)
            {
                // A broken genuine asset must not take the facility down.
                Console.WriteLine($"[STORY2] Population failed, facility continues unpopulated: {ex}");
                _storyPopulation.Clear();
                return;
            }
            Console.WriteLine($"[STORY2] Populated {DetentionPopulationPlan.PopulationId}: npcs={_storyPopulation.Characters.Count}, genuine={_storyPopulation.GenuineCount}, adamStandIns={_storyPopulation.StandInCount}, placeholders={_storyPopulation.PlaceholderCount}, populate#={_storyPopulation.PopulateCount}, obstacles={_storyScene.CharacterObstacles.Count}");
            foreach (IGrouping<string, OnFootCharacter> group in _storyPopulation.Characters.GroupBy(c => c.DefinitionId))
                Console.WriteLine($"[STORY2]   {group.Key}: {group.Count()} npc(s), {group.First().Resolution.Summary}");
            LoadStoryCharacterPreview();
            StoryCharacterResolution adam = _storyCharacterLibrary.Resolve(StoryCharacterCatalog.AdamId);
            Console.WriteLine($"[STORY2] Adam presentation: {(_storyPlayer?.HasCharacterModel == true ? "GENUINE Prototype Adam" : "PLACEHOLDER")} ({adam.Summary})");
            foreach (string missing in adam.MissingFiles) Console.WriteLine($"[STORY2]   missing Adam file: {missing}");
        }

        private (int Passed, int Failed) RunStory2CharacterSmokeTest()
        {
            try
            {
                return new Story2CharacterPopulationSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[STORY2 CHARACTER SMOKE] FAIL exception: {ex}");
                return (0, 1);
            }
        }

        /// <summary>Development-only GLB character preview (--story-character-preview=DIR). Loaded once.</summary>
        private void LoadStoryCharacterPreview()
        {
            if (_storyPreviewAttempted || _storyOptions.CharacterPreviewDirectory == null) return;
            _storyPreviewAttempted = true;
            try
            {
                _storyPreview = StoryCharacterPreview.Load(_storyOptions.CharacterPreviewDirectory);
                _storyPreview.LoadGraphics(GraphicsDevice, _stationCharacterSkinningEffect);
                Console.WriteLine($"[STORY2 PREVIEW] DEV character preview from {_storyPreview.Directory}: model {_storyPreview.ModelFile}, clips={_storyPreview.ClipCount}, gpuSkinning={_storyPreview.Instances[0].Renderer?.IsGpuSkinningEnabled}, bounds r={_storyPreview.Asset.LocalBounds.Radius:0.00} c={FormatVector(_storyPreview.Asset.LocalBounds.Center)}");
                foreach (string line in _storyPreview.Report) Console.WriteLine($"[STORY2 PREVIEW]   {line}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[STORY2 PREVIEW] Preview unavailable: {ex.Message}");
                _storyPreview = null;
            }
        }

        private void SayStory(string message)
        {
            _storyMessage = message;
            _storyMessageRemaining = 5.0f;
            Console.WriteLine($"[STORY1] {message}");
        }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------

        private void UpdateStoryMode(GameTime gameTime, KeyboardState keyboard, MouseState mouse)
        {
            float dt = Math.Clamp((float)gameTime.ElapsedGameTime.TotalSeconds, 0.0f, 0.1f);
            if (_storyScene == null || _storyPlayer == null || _storyCamera == null) return;
            _notificationManager?.Update(gameTime);
            if (_storyMessageRemaining > 0.0f)
            {
                _storyMessageRemaining = MathF.Max(0.0f, _storyMessageRemaining - dt);
                if (_storyMessageRemaining <= 0.0f) _storyMessage = string.Empty;
            }

            if (_storyTour != null)
            {
                UpdateStoryTour(dt);
                return;
            }

            if (_storyEscapeHeld && keyboard.IsKeyUp(Keys.Escape)) _storyEscapeHeld = false;
            if (_storyInteractHeld && keyboard.IsKeyUp(Keys.E)) _storyInteractHeld = false;
            if (_storyEntryKeyHeld && keyboard.IsKeyUp(Keys.F9)) _storyEntryKeyHeld = false;
            bool Pressed(Keys key) => keyboard.IsKeyDown(key) && _prevKeys.IsKeyUp(key);

            if ((!_storyEscapeHeld && Pressed(Keys.Escape)) || (!_storyEntryKeyHeld && Pressed(Keys.F9)))
            {
                ExitStoryMode();
                return;
            }
            if (Pressed(Keys.F8))
            {
                _storyScene.InspectionOverride = !_storyScene.InspectionOverride;
                SayStory(_storyScene.InspectionOverride
                    ? "DEV INSPECTION OVERRIDE ON: restricted doors can be opened (development only, not an escape)."
                    : "Dev inspection override off: restricted doors are locked again.");
            }
            if (Pressed(Keys.V))
            {
                _storyCamera.FirstPerson = !_storyCamera.FirstPerson;
                _storyCamera.SetOrientation(_storyCamera.YawDegrees, _storyCamera.FirstPerson ? 0.0f : -12.0f);
            }
            if (Pressed(Keys.F6)) _storyShowMarkers = !_storyShowMarkers;
            if (Pressed(Keys.F7)) _storyShowNpcDiagnostics = !_storyShowNpcDiagnostics;
            if (Pressed(Keys.F5) && _storyPreview != null) SayStory($"DEV preview clip: {_storyPreview.NextClip()}");
            if (Pressed(Keys.H)) _storyShowHelp = !_storyShowHelp;
            if (Pressed(Keys.F12)) _storyPlayer.CapsuleDebugVisible = !_storyPlayer.CapsuleDebugVisible;
            if (Pressed(Keys.R))
            {
                _storyPlayer.ResetToSpawn();
                SayStory("Returned to cell A-3.");
            }

            _storyScene.Update(dt);
            _storyPopulation.Update(dt);
            _storyPreview?.Update(dt);
            _storyPlayer.Update(keyboard, _storyCamera, dt, _performanceDiagnostics);
            _storyCamera.Update(_storyPlayer.Position, dt, recenterMouse: IsActive, _storyScene);

            if (!_storyInteractHeld && Pressed(Keys.E))
            {
                StationInteraction? interaction = StationInteractionResolver.FindNearest(_storyInteractions, _storyPlayer.Position, _storyCamera.MovementForward);
                interaction?.Action?.Invoke();
            }
            IsMouseVisible = false;
        }

        // ------------------------------------------------------------------
        // Draw
        // ------------------------------------------------------------------

        private void DrawStoryMode(GameTime gameTime)
        {
            GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(6, 8, 12), 1.0f, 0);
            if (_storyScene == null || _storyPlayer == null || _storyCamera == null) return;
            Matrix view = _storyCamera.View;
            Matrix projection = _storyCamera.Projection;

            _storyScene.Draw(view, projection);
            DrawStoryHangarCraft(view, projection);
            DrawStoryPopulation(view, projection);

            if (!_storyCamera.FirstPerson)
            {
                Matrix world = _storyPlayer.HasCharacterModel
                    ? _storyPlayer.WorldMatrix
                    : Matrix.CreateRotationY(MathHelper.ToRadians(_storyPlayer.YawDegrees)) * Matrix.CreateTranslation(_storyPlayer.Position);
                if (_storyPlayer.HasCharacterModel)
                {
                    _storyPlayer.UpdatePose(_performanceDiagnostics);
                    _storyPlayer.Renderer.Draw(_stationCharacterEffect, world, view, projection, Color.White,
                        new Vector3(0.30f, 0.34f, 0.44f), new Vector3(0.58f, 0.64f, 0.78f), new Vector3(-0.35f, -0.85f, -0.40f), _performanceDiagnostics);
                }
                else
                {
                    _storyScene.DrawPlaceholderBody(world, view, projection);
                }
            }
            if (_storyShowMarkers) _storyScene.DrawNpcMarkers(view, projection);
            if (_stationCharacterEffect != null) _storyPlayer.DrawDebug(GraphicsDevice, _stationCharacterEffect, view, projection);

            GraphicsDevice.DepthStencilState = DepthStencilState.None;
            GraphicsDevice.BlendState = BlendState.AlphaBlend;
            GraphicsDevice.SamplerStates[0] = SamplerState.LinearClamp;
            DrawStoryHud();
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;

            if (_storyTour?.PendingCapturePath != null) CaptureStoryScreenshot(_storyTour.PendingCapturePath);
        }

        /// <summary>
        /// STORY2: draws every NPC. Genuine characters use the shared station
        /// character renderer (GPU skinning when available); missing models use
        /// the scene's labelled role placeholder bodies.
        /// </summary>
        private void DrawStoryPopulation(Matrix view, Matrix projection)
        {
            if (_storyScene == null) return;
            BoundingFrustum frustum = new(view * projection);
            IEnumerable<OnFootCharacter> characters = _storyPreview == null ? _storyPopulation.Characters : _storyPopulation.Characters.Concat(_storyPreview.Instances);
            foreach (OnFootCharacter npc in characters)
            {
                if (frustum.Contains(new BoundingSphere(npc.Position + new Vector3(0, 0.9f, 0), 1.2f)) == ContainmentType.Disjoint) continue;
                if (npc.Renderer != null && _stationCharacterEffect != null)
                {
                    npc.UpdatePose();
                    npc.Renderer.Draw(_stationCharacterEffect, npc.WorldMatrix, view, projection, Color.White,
                        new Vector3(0.30f, 0.34f, 0.44f), new Vector3(0.58f, 0.64f, 0.78f), new Vector3(-0.35f, -0.85f, -0.40f), _performanceDiagnostics);
                }
                else
                {
                    _storyScene.DrawCharacterPlaceholder(npc.PlaceholderLook, npc.PlaceholderWorldMatrix, view, projection);
                }
            }
        }

        /// <summary>
        /// The hangar pad shows the player's current ship model as a clearly
        /// labelled PLACEHOLDER for the future stolen craft. It uses the same
        /// ship material helper as the station bay.
        /// </summary>
        private void DrawStoryHangarCraft(Matrix view, Matrix projection)
        {
            Model? model = _playerShip?.Model;
            if (model == null || _storyScene == null) return;
            Matrix world = Ship.CreateModelWorldMatrix(_storyScene.HangarCraftPosition, Matrix.CreateRotationY(MathHelper.Pi), _playerShip!.ModelRotationCorrection);
            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.RasterizerState = RasterizerState.CullNone;
            GraphicsDevice.SamplerStates[0] = SamplerState.LinearWrap;
            foreach (ModelMesh mesh in model.Meshes)
            {
                foreach (Effect effect in mesh.Effects)
                {
                    if (effect is not BasicEffect basic) continue;
                    Ship.ConfigureModelEffect(basic, world, view, projection, new Vector3(-0.3f, -0.9f, 0.2f),
                        new Vector3(0.78f, 0.78f, 0.86f), new Vector3(0.40f, 0.40f, 0.46f), new Vector3(0.20f, 0.21f, 0.25f));
                    basic.TextureEnabled = basic.Texture != null;
                }
                mesh.Draw();
            }
        }

        private void DrawStoryHud()
        {
            if (_font == null || _pixel == null || _storyScene == null || _storyPlayer == null || _storyCamera == null) return;
            _spriteBatch.Begin();
            int width = GraphicsDevice.Viewport.Width;
            int height = GraphicsDevice.Viewport.Height;
            Vector3 eye = _storyCamera.Position;

            // World signage, occluded by walls.
            foreach (DetentionSign sign in _storyScene.Signs)
            {
                float distance = Vector3.Distance(eye, sign.Position);
                if (distance > 22.0f) continue;
                Vector3 screen = GraphicsDevice.Viewport.Project(sign.Position, _storyCamera.Projection, _storyCamera.View, Matrix.Identity);
                if (screen.Z < 0.0f || screen.Z > 1.0f || screen.X < -300 || screen.X > width + 300 || screen.Y < -100 || screen.Y > height + 100) continue;
                if (!_storyScene.IsSignVisibleFrom(eye, sign)) continue;
                float scale = MathHelper.Clamp(5.5f / MathF.Max(distance, 0.5f), 0.32f, 1.0f);
                Vector2 size = _font.MeasureString(sign.Text) * scale;
                Rectangle back = new((int)(screen.X - size.X * 0.5f - 6), (int)(screen.Y - size.Y * 0.5f - 3), (int)(size.X + 12), (int)(size.Y + 6));
                _spriteBatch.Draw(_pixel, back, new Color(8, 12, 20) * 0.78f);
                _spriteBatch.Draw(_pixel, new Rectangle(back.X, back.Bottom - 2, back.Width, 2), sign.Color * 0.9f);
                _spriteBatch.DrawString(_font, sign.Text, new Vector2(screen.X - size.X * 0.5f, screen.Y - size.Y * 0.5f), sign.Color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
            if (_storyShowMarkers)
            {
                foreach (DetentionNpcMarker marker in _storyScene.NpcMarkers)
                {
                    Vector3 p = marker.Position + new Vector3(0, 2.1f, 0);
                    if (Vector3.Distance(eye, p) > 18.0f) continue;
                    Vector3 screen = GraphicsDevice.Viewport.Project(p, _storyCamera.Projection, _storyCamera.View, Matrix.Identity);
                    if (screen.Z < 0.0f || screen.Z > 1.0f) continue;
                    string text = $"{marker.Role} [{marker.Id}]";
                    Vector2 size = _font.MeasureString(text) * 0.42f;
                    _spriteBatch.DrawString(_font, text, new Vector2(screen.X - size.X * 0.5f, screen.Y), DetentionFacilityScene.MarkerColor(marker.Role), 0f, Vector2.Zero, 0.42f, SpriteEffects.None, 0f);
                }
            }

            // STORY2 development NPC diagnostics (F7): identity, role, model, animation, asset status.
            if (_storyShowNpcDiagnostics)
            {
                foreach (OnFootCharacter npc in _storyPopulation.Characters)
                {
                    Vector3 p = npc.Position + new Vector3(0, 2.05f, 0);
                    float distance = Vector3.Distance(eye, p);
                    if (distance > 16.0f) continue;
                    Vector3 screen = GraphicsDevice.Viewport.Project(p, _storyCamera.Projection, _storyCamera.View, Matrix.Identity);
                    if (screen.Z < 0.0f || screen.Z > 1.0f || screen.X < -200 || screen.X > width + 200) continue;
                    if (!_storyScene.Geometry.IsSegmentClear(eye, npc.Position + new Vector3(0, 1.6f, 0))) continue;
                    string[] lines =
                    {
                        npc.Id,
                        $"{npc.Role} | {npc.FactionId.Replace("story.faction.", string.Empty)}",
                        $"{npc.DefinitionId.Replace("story.character.", string.Empty)} | {npc.AnimationLabel}",
                        npc.PresentationLabel,
                    };
                    float scale = MathHelper.Clamp(4.5f / MathF.Max(distance, 0.5f), 0.34f, 0.55f);
                    float y = screen.Y - lines.Length * 20 * scale * 1.6f;
                    foreach (string line in lines)
                    {
                        Vector2 size = _font.MeasureString(line) * scale;
                        Color color = line.StartsWith("PLACEHOLDER", StringComparison.Ordinal) ? new Color(255, 170, 60) : line.StartsWith("STAND-IN", StringComparison.Ordinal) ? new Color(255, 220, 110) : line == "GENUINE MODEL" ? new Color(120, 230, 140) : new Color(210, 225, 255);
                        _spriteBatch.Draw(_pixel, new Rectangle((int)(screen.X - size.X * 0.5f - 4), (int)y - 1, (int)size.X + 8, (int)size.Y + 2), Color.Black * 0.6f);
                        _spriteBatch.DrawString(_font, line, new Vector2(screen.X - size.X * 0.5f, y), color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                        y += size.Y + 2;
                    }
                }
            }

            // Status panel.
            DetentionArea? area = _storyScene.AreaAt(_storyPlayer.Position);
            int panelHeight = _storyShowHelp ? 240 : 118;
            Rectangle panel = new(16, 16, 560, panelHeight);
            _spriteBatch.Draw(_pixel, panel, Color.Black * 0.62f);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, panel.Width, 3), new Color(90, 140, 230));
            _spriteBatch.DrawString(_font, "LIBERTY NAVY DETENTION FACILITY LNDF-04", new Vector2(panel.X + 12, panel.Y + 9), new Color(170, 200, 255));
            _spriteBatch.DrawString(_font, $"Location: {area?.DisplayName ?? "Threshold"}", new Vector2(panel.X + 12, panel.Y + 31), Color.White, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
            string body = _storyPlayer.HasCharacterModel ? "Adam (Prototype Adam model)" : "PLACEHOLDER BODY - Adam model unavailable";
            _spriteBatch.DrawString(_font, $"{(_storyCamera.FirstPerson ? "First person" : "Third person")}  |  {body}", new Vector2(panel.X + 12, panel.Y + 52), Color.LightGray, 0f, Vector2.Zero, 0.7f, SpriteEffects.None, 0f);
            string population = _storyPopulation.Characters.Count == 0
                ? "NPCs: none"
                : _storyPopulation.GenuineCount == _storyPopulation.Characters.Count
                    ? $"NPCs: {_storyPopulation.Characters.Count} (genuine models)"
                    : $"NPCs: {_storyPopulation.Characters.Count} - {_storyPopulation.GenuineCount} genuine, {_storyPopulation.StandInCount} ADAM STAND-INS, {_storyPopulation.PlaceholderCount} placeholders (role models missing)";
            _spriteBatch.DrawString(_font, population, new Vector2(panel.X + 12, panel.Y + 70), _storyPopulation.GenuineCount < _storyPopulation.Characters.Count ? new Color(255, 200, 120) : Color.LightGray, 0f, Vector2.Zero, 0.7f, SpriteEffects.None, 0f);
            if (_storyPreview != null)
            {
                string previewLine = $"DEV CHARACTER PREVIEW: {_storyPreview.ModelFile} [{_storyPreview.CurrentClipName}] / [{_storyPreview.SecondClipName}]  F5 next clip  (not Adam, not a story NPC)";
                Vector2 previewSize = _font.MeasureString(previewLine) * 0.62f;
                _spriteBatch.Draw(_pixel, new Rectangle(16, height - 92, (int)previewSize.X + 20, (int)previewSize.Y + 10), Color.Black * 0.65f);
                _spriteBatch.DrawString(_font, previewLine, new Vector2(26, height - 87), new Color(140, 230, 255), 0f, Vector2.Zero, 0.62f, SpriteEffects.None, 0f);
            }
            if (_storyScene.InspectionOverride)
                _spriteBatch.DrawString(_font, "DEV INSPECTION OVERRIDE ACTIVE (not campaign escape)", new Vector2(panel.X + 12, panel.Y + 90), new Color(255, 170, 60), 0f, Vector2.Zero, 0.7f, SpriteEffects.None, 0f);
            if (_storyShowHelp)
            {
                string[] help =
                {
                    "WASD move  Shift run  Space jump  Mouse look  E interact",
                    "V first/third person   F8 dev inspection override (restricted doors)",
                    "F6 NPC markers  F7 NPC diagnostics  R back to cell  F12 capsule  H help",
                    "Esc / F9 leave facility (F9 re-enters from flight)",
                };
                for (int i = 0; i < help.Length; i++)
                    _spriteBatch.DrawString(_font, help[i], new Vector2(panel.X + 12, panel.Y + 120 + i * 26), new Color(200, 200, 200), 0f, Vector2.Zero, 0.68f, SpriteEffects.None, 0f);
            }

            // Interaction prompt.
            StationInteraction? interaction = StationInteractionResolver.FindNearest(_storyInteractions, _storyPlayer.Position, _storyCamera.MovementForward);
            if (interaction != null && _storyTour == null)
            {
                string action = _storyScene.Doors.ContainsKey(interaction.Id) ? _storyScene.DoorPrompt(interaction.Id) : interaction.ActionLabel;
                string prompt = $"{interaction.DisplayLabel}  -  {action}";
                Vector2 size = _font.MeasureString(prompt) * 0.9f;
                Vector2 position = new((width - size.X) * 0.5f, height * 0.70f);
                _spriteBatch.Draw(_pixel, new Rectangle((int)position.X - 12, (int)position.Y - 6, (int)size.X + 24, (int)size.Y + 12), Color.Black * 0.6f);
                _spriteBatch.DrawString(_font, prompt, position, Color.White, 0f, Vector2.Zero, 0.9f, SpriteEffects.None, 0f);
            }
            if (!string.IsNullOrEmpty(_storyMessage))
            {
                Vector2 size = _font.MeasureString(_storyMessage) * 0.8f;
                Vector2 position = new((width - size.X) * 0.5f, height * 0.80f);
                _spriteBatch.Draw(_pixel, new Rectangle((int)position.X - 12, (int)position.Y - 6, (int)size.X + 24, (int)size.Y + 12), new Color(10, 16, 30) * 0.75f);
                _spriteBatch.DrawString(_font, _storyMessage, position, new Color(230, 230, 210), 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
            }
            if (_storyTour?.Caption is { Length: > 0 } caption)
            {
                Vector2 size = _font.MeasureString(caption) * 0.75f;
                _spriteBatch.Draw(_pixel, new Rectangle(width - (int)size.X - 40, height - 52, (int)size.X + 24, 36), Color.Black * 0.65f);
                _spriteBatch.DrawString(_font, caption, new Vector2(width - size.X - 28, height - 46), new Color(170, 200, 255), 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
            }
            // Centre dot in first person.
            if (_storyCamera.FirstPerson) _spriteBatch.Draw(_pixel, new Rectangle(width / 2 - 2, height / 2 - 2, 4, 4), Color.White * 0.7f);
            _spriteBatch.End();
        }

        private static string FormatVector(Vector3 v) =>
            string.Create(CultureInfo.InvariantCulture, $"({v.X:0.00}, {v.Y:0.00}, {v.Z:0.00})");

        // ------------------------------------------------------------------
        // Scripted traversal + screenshot tour (--story-detention-tour)
        // ------------------------------------------------------------------

        private sealed record StoryWalkStep(string Label, float X, float Z, string? OpenDoor = null);
        private sealed record StoryProbe(string Label, Vector3 Start, float YawDegrees, string ExpectedAreaId);

        private sealed class StoryTourState
        {
            public string Directory = string.Empty;
            public int Phase;              // 0 walk, 1 probes, 2 re-entry, 3 screenshots, 4 done
            public int Index;
            public float Timer;
            public float BestDistance = float.MaxValue;
            public float SinceProgress;
            public int Frames;
            public string? PendingCapturePath;
            public string Caption = string.Empty;
            public readonly List<string> Log = new();
            public int Passed;
            public int Failed;
            public readonly List<StoryWalkStep> Walk = new();
            public readonly List<StoryProbe> Probes = new();
            public readonly List<(string Id, string Caption, Vector3 Position, float Yaw, float Pitch, bool Override, bool ThirdPerson)> Shots = new();
            public readonly HashSet<string> DiagnosticShots = new(StringComparer.Ordinal);
            public float[] Npc2StartTimes = Array.Empty<float>();
        }

        private void BeginStoryTour()
        {
            string directory = _storyOptions.ScreenshotDirectory ?? Path.Combine(Directory.GetCurrentDirectory(), "story-screenshots");
            System.IO.Directory.CreateDirectory(directory);
            StoryTourState tour = new() { Directory = directory };
            // Walk route through every room; restricted doors use the dev override.
            tour.Walk.AddRange(new[]
            {
                new StoryWalkStep("Adam's cell door (inside A-3)", -3.15f, 13.1f, DetentionFacilityScene.AdamCellDoorId),
                new StoryWalkStep("Corridor outside A-3", -0.9f, 13.1f),
                new StoryWalkStep("North end of cell block", 0.0f, 22.6f),
                new StoryWalkStep("Common area", 0.0f, 26.5f),
                new StoryWalkStep("Common area east", 8.6f, 26.2f),
                new StoryWalkStep("Common area by the mess arch", 8.6f, 31.0f),
                new StoryWalkStep("Mess hall", 12.0f, 31.0f),
                new StoryWalkStep("Mess hall aisle", 12.0f, 33.2f),
                new StoryWalkStep("Mess hall aisle east", 22.4f, 33.2f),
                new StoryWalkStep("Mess hall serving line", 22.4f, 31.9f),
                new StoryWalkStep("Mess hall aisle east (return)", 22.4f, 33.2f),
                new StoryWalkStep("Mess hall aisle (return)", 12.0f, 33.2f),
                new StoryWalkStep("Back through the mess arch", 8.6f, 31.0f),
                new StoryWalkStep("Common area north-east", 8.6f, 36.5f),
                new StoryWalkStep("Common area north", 0.0f, 36.9f),
                new StoryWalkStep("Common area west", -8.4f, 36.7f, DetentionFacilityScene.MaintenanceDoorId),
                new StoryWalkStep("Maintenance entry", -12.0f, 36.0f),
                new StoryWalkStep("Maintenance interior", -16.0f, 31.5f),
                new StoryWalkStep("Maintenance exit", -12.0f, 36.0f),
                new StoryWalkStep("Common area west (return)", -8.4f, 36.7f),
                new StoryWalkStep("Common area west aisle", -8.4f, 31.2f),
                new StoryWalkStep("Common area centre aisle", 0.0f, 31.2f),
                new StoryWalkStep("Cell block north (return)", 0.0f, 22.6f),
                new StoryWalkStep("Cell block south gate", 0.0f, 1.6f, DetentionFacilityScene.CellBlockGateId),
                new StoryWalkStep("Security checkpoint", 0.0f, -2.0f),
                new StoryWalkStep("Checkpoint walkway", 0.0f, -3.5f),
                new StoryWalkStep("Administration door", -5.2f, -5.25f, DetentionFacilityScene.AdminDoorId),
                new StoryWalkStep("Administration office", -9.0f, -5.25f),
                new StoryWalkStep("Back to checkpoint", -5.2f, -5.25f),
                new StoryWalkStep("Past the scanner arch", 0.0f, -7.5f),
                new StoryWalkStep("Hangar access gate", 0.0f, -8.8f, DetentionFacilityScene.HangarAccessGateId),
                new StoryWalkStep("Hangar connector", 0.0f, -16.0f),
                new StoryWalkStep("Hangar blast door", 0.0f, -20.6f, DetentionFacilityScene.HangarBlastDoorId),
                new StoryWalkStep("Hangar 2 deck", 0.0f, -25.0f),
                new StoryWalkStep("Hangar deck east", 10.0f, -27.0f),
                new StoryWalkStep("Hangar beside the pad", 10.0f, -35.0f),
            });
            // Boundary probes: run straight into walls/closed doors with doors reset.
            tour.Probes.AddRange(new[]
            {
                new StoryProbe("Cell A-3 west wall", new Vector3(-4.0f, 0, 12.0f), -90.0f, DetentionFacilityScene.AdamCellAreaId),
                new StoryProbe("Cell A-3 north partition", new Vector3(-4.0f, 0, 12.0f), 0.0f, DetentionFacilityScene.AdamCellAreaId),
                new StoryProbe("Cell A-3 closed door / bars", new Vector3(-4.0f, 0, 13.1f), 90.0f, DetentionFacilityScene.AdamCellAreaId),
                new StoryProbe("Corridor into closed cell B-3 bars", new Vector3(0.5f, 0, 12.0f), 90.0f, "lndf04.cellblock_a"),
                new StoryProbe("Locked cell-block security gate", new Vector3(0.0f, 0, 3.0f), 180.0f, "lndf04.cellblock_a"),
                new StoryProbe("Common area north wall", new Vector3(-1.0f, 0, 36.0f), 0.0f, "lndf04.common"),
                new StoryProbe("Locked maintenance door", new Vector3(-7.0f, 0, 36.7f), -90.0f, "lndf04.common"),
                new StoryProbe("Mess hall east kitchen wall", new Vector3(20.0f, 0, 33.2f), 90.0f, "lndf04.mess_hall"),
                new StoryProbe("Cell block east outer wall (vestibule)", new Vector3(4.0f, 0, 1.0f), 90.0f, "lndf04.cellblock_a"),
            });
            foreach (DetentionViewpoint viewpoint in _storyScene!.Viewpoints)
                tour.Shots.Add((viewpoint.Id, viewpoint.Caption, viewpoint.Position, viewpoint.YawDegrees, viewpoint.PitchDegrees, viewpoint.RequiresInspectionOverride, false));
            tour.Shots.Add(("09_adam_presentation_third_person", "Adam's current on-foot presentation (third-person view)", new Vector3(-0.3f, 0, 7.0f), 0.0f, -14.0f, false, true));
            // STORY2 population evidence.
            tour.Shots.Add(("s2_01_adam_cell_third_person", "STORY2: Adam in cell A-3, third person", _storyScene.SpawnPosition, 90.0f, -12.0f, false, true));
            tour.Shots.Add(("s2_02_adam_cell_block", "STORY2: Adam in Cell Block A near prisoners and the block guard", new Vector3(-0.6f, 0, 12.4f), 20.0f, -10.0f, false, true));
            tour.Shots.Add(("s2_03_security_cell_block", "STORY2: Liberty Navy guard and prisoners in Cell Block A", new Vector3(-1.0f, 0, 22.0f), 170.0f, -5.0f, false, false));
            tour.Shots.Add(("s2_04_prisoners_common", "STORY2: prisoners and staff in the common area", new Vector3(0.5f, 0, 25.0f), 0.0f, -7.0f, false, false));
            tour.Shots.Add(("s2_05_prisoners_mess", "STORY2: prisoners and the mess guard in the mess hall", new Vector3(11.2f, 0, 25.2f), 55.0f, -8.0f, false, false));
            tour.Shots.Add(("s2_06_security_checkpoint", "STORY2: guard and armoured response at the checkpoint (override)", new Vector3(0.0f, 0, -1.4f), 180.0f, -8.0f, true, false));
            tour.Shots.Add(("s2_07_npc_diagnostics", "STORY2: F7 NPC diagnostics (identity, role, model, animation, status)", new Vector3(0.5f, 0, 25.0f), 0.0f, -7.0f, false, false));
            tour.DiagnosticShots.Add("s2_07_npc_diagnostics");
            tour.Shots.Add(("s2_08_first_person_npcs", "STORY2: first person facing the B-2 prisoner through the open cell door", new Vector3(1.0f, 0, 9.3f), 80.0f, -6.0f, false, false));
            tour.Shots.Add(("s2_09_third_person_near_guard", "STORY2: third person beside the block guard", new Vector3(-0.2f, 0, 15.6f), 25.0f, -10.0f, false, true));
            if (_storyPreview != null)
            {
                tour.Shots.Add(("s2_11_preview_skinned_pair", "STORY2 DEV PREVIEW: two skinned instances of one shared asset, independent clips", new Vector3(0.0f, 0, 34.6f), 180.0f, -8.0f, false, false));
                tour.Shots.Add(("s2_12_preview_with_population", "STORY2 DEV PREVIEW: skinned preview pair among the population (third person)", new Vector3(-0.2f, 0, 25.2f), 0.0f, -9.0f, false, true));
            }
            tour.Shots.Add(("s2_10_officer_admin", "STORY2: duty officer in administration (override)", new Vector3(-7.4f, 0, -5.2f), -95.0f, -6.0f, true, false));
            _storyTour = tour;
            TourLog($"Tour started; output {directory}");
            TourLog($"Facility {DetentionFacilityScene.FacilityId}; spawn {FormatVector(_storyPlayer!.Position)}; area {_storyScene.AreaAt(_storyPlayer.Position)?.Id}");
            bool spawnClear = !_storyScene.Geometry.OverlapsSolid(_storyPlayer.Position, CapsuleControllerMath.Radius, CapsuleControllerMath.StandingHeight, out string spawnHit);
            TourCheck("Spawn capsule is clear of geometry", spawnClear, spawnHit);
            TourCheck("Spawn is inside Adam's cell", _storyScene.AreaAt(_storyPlayer.Position)?.Id == DetentionFacilityScene.AdamCellAreaId, _storyScene.AreaAt(_storyPlayer.Position)?.Id ?? "none");
            TourCheck("Spawn ground support at floor level", _storyScene.GetGround(_storyPlayer.Position).Found && MathF.Abs(_storyPlayer.Position.Y) < 0.01f, FormatVector(_storyPlayer.Position));

            // STORY2 runtime population checks (real GraphicsDevice, real asset resolution).
            IReadOnlyList<OnFootCharacter> npcs = _storyPopulation.Characters;
            TourCheck("STORY2 population is present on entry", npcs.Count > 0, $"{npcs.Count} npcs, {_storyPopulation.GenuineCount} genuine, {_storyPopulation.StandInCount} adam stand-in, {_storyPopulation.PlaceholderCount} placeholder");
            TourCheck("STORY2 NPC ids are unique", npcs.Select(n => n.Id).Distinct().Count() == npcs.Count);
            TourCheck("STORY2 every NPC has graphics loaded", npcs.All(n => n.IsGraphicsLoaded));
            TourCheck("STORY2 every NPC has a collision footprint", _storyScene.CharacterObstacles.Count == npcs.Count, $"{_storyScene.CharacterObstacles.Count}");
            TourCheck("STORY2 presentation matches asset resolution", npcs.All(n => n.HasGenuineModel == n.Resolution.IsGenuine && (n.IsStandIn || n.IsPlaceholder || n.HasGenuineModel)));
            bool expectStandIns = !_storyOptions.DisableAdamStandIns && _storyPlayer.HasCharacterModel;
            TourCheck("STORY2 missing role models use the Adam stand-in exactly when Adam is available", npcs.Where(n => !n.Resolution.IsGenuine).All(n => n.IsStandIn == expectStandIns && n.IsPlaceholder == !expectStandIns),
                $"{_storyPopulation.StandInCount} stand-ins, expected {(expectStandIns ? "yes" : "no")}");
            TourCheck("STORY2 stand-ins share the player's Adam asset", npcs.Where(n => n.IsStandIn).All(n => ReferenceEquals(n.Asset, _storyPlayer.Assets)));
            TourCheck("STORY2 spawn is not blocked by an NPC", !_storyScene.OverlapsCharacter(_storyPlayer.Position, CapsuleControllerMath.Radius, out string blocker), blocker);
            tour.Npc2StartTimes = npcs.Select(n => n.AnimationTime).ToArray();
            if (_storyPreview != null)
            {
                IReadOnlyList<OnFootCharacter> pv = _storyPreview.Instances;
                TourCheck("STORY2 DEV preview: skinned instances share one asset", pv.Count == 2 && ReferenceEquals(pv[0].Asset, pv[1].Asset) && pv.All(p => p.IsGraphicsLoaded && p.Renderer != null));
                TourCheck("STORY2 DEV preview: instances run different clips", _storyPreview.ClipCount < 2 || pv[0].Animation!.State != pv[1].Animation!.State, $"{_storyPreview.CurrentClipName} / {_storyPreview.SecondClipName}");
                TourCheck("STORY2 DEV preview: character height is human scale", _storyPreview.Asset.LocalBounds.Radius is > 0.8f and < 3.5f, $"bounds radius {_storyPreview.Asset.LocalBounds.Radius:0.00}");
            }
        }

        private void TourLog(string line)
        {
            _storyTour?.Log.Add(line);
            Console.WriteLine($"[STORY1 TOUR] {line}");
        }

        private void TourCheck(string label, bool ok, string detail = "")
        {
            if (_storyTour == null) return;
            if (ok) _storyTour.Passed++; else _storyTour.Failed++;
            TourLog($"{(ok ? "PASS" : "FAIL")} {label}{(string.IsNullOrEmpty(detail) ? string.Empty : $" [{detail}]")}");
        }

        private void UpdateStoryTour(float dt)
        {
            StoryTourState tour = _storyTour!;
            DetentionFacilityScene scene = _storyScene!;
            PlayerCharacter player = _storyPlayer!;
            CharacterCamera camera = _storyCamera!;
            dt = 1.0f / 60.0f; // deterministic stepping
            scene.Update(dt);
            _storyPopulation.Update(dt);
            _storyPreview?.Update(dt);
            tour.Frames++;

            switch (tour.Phase)
            {
                case 0: UpdateTourWalk(tour, scene, player, camera, dt); break;
                case 1: UpdateTourProbes(tour, scene, player, camera, dt); break;
                case 2:
                {
                    tour.Caption = "Exit and re-entry check";
                    Vector3 before = player.Position;
                    float[] advanced = _storyPopulation.Characters.Select(n => n.AnimationTime).ToArray();
                    bool independent = advanced.Length == tour.Npc2StartTimes.Length && advanced.Length > 1
                        && advanced.Zip(tour.Npc2StartTimes, (a, b) => a - b).All(d => MathF.Abs(d) > 0.01f) // looping clip clocks wrap, so require change, not growth
                        && advanced.Distinct().Count() == advanced.Length;
                    TourCheck("STORY2 NPC animation clocks advanced independently during the walk", independent, $"{advanced.Distinct().Count()} distinct clocks over {advanced.Length} npcs");
                    int populateBefore = _storyPopulation.PopulateCount;
                    int countBefore = _storyPopulation.Characters.Count;
                    ExitStoryMode();
                    bool flightRestored = !_storyMode;
                    TourCheck("STORY2 exit clears the NPC population and its collision", _storyPopulation.Characters.Count == 0 && scene.CharacterObstacles.Count == 0);
                    EnterStoryMode(new KeyboardState(), "tour re-entry");
                    TourCheck("STORY2 re-entry repopulates without duplication", _storyPopulation.Characters.Count == countBefore && _storyPopulation.PopulateCount == populateBefore + 1 && scene.CharacterObstacles.Count == countBefore, $"{countBefore} -> {_storyPopulation.Characters.Count}");
                    TourCheck("Facility exits to spaceflight cleanly", flightRestored);
                    TourCheck("Re-entry respawns Adam in cell A-3", scene.AreaAt(player.Position)?.Id == DetentionFacilityScene.AdamCellAreaId, $"{FormatVector(before)} -> {FormatVector(player.Position)}");
                    TourCheck("Re-entry resets Adam's cell door to closed", scene.GetDoorController(DetentionFacilityScene.AdamCellDoorId).State == StationDoorState.Closed);
                    TourCheck("Re-entry clears the dev inspection override", !scene.InspectionOverride);
                    TourCheck("Scene and geometry were reused, not rebuilt", ReferenceEquals(scene, _storyScene));
                    tour.Phase = 3;
                    tour.Index = 0;
                    tour.Frames = 0;
                    break;
                }
                case 3: UpdateTourShots(tour, scene, player, camera, dt); break;
                case 4:
                    FinishStoryTour(tour);
                    break;
            }
        }

        private void UpdateTourWalk(StoryTourState tour, DetentionFacilityScene scene, PlayerCharacter player, CharacterCamera camera, float dt)
        {
            if (tour.Index >= tour.Walk.Count)
            {
                TourLog("Walk route complete.");
                tour.Phase = 1;
                tour.Index = 0;
                tour.Timer = 0;
                return;
            }
            StoryWalkStep step = tour.Walk[tour.Index];
            tour.Caption = $"Traversal {tour.Index + 1}/{tour.Walk.Count}: {step.Label}";
            if (step.OpenDoor != null)
            {
                StationDoorController door = scene.GetDoorController(step.OpenDoor);
                if (door.State == StationDoorState.Closed)
                {
                    bool restricted = scene.Doors[step.OpenDoor].Restricted;
                    if (restricted)
                    {
                        scene.InspectionOverride = false; // prove the prisoner policy first
                        bool deniedWithoutOverride = !scene.TryOperateDoor(step.OpenDoor, out string denial);
                        TourCheck($"{scene.Doors[step.OpenDoor].DisplayName} refuses the prisoner without override", deniedWithoutOverride && door.State == StationDoorState.Closed, denial);
                        scene.InspectionOverride = true;
                    }
                    bool opened = scene.TryOperateDoor(step.OpenDoor, out string message);
                    TourCheck($"{scene.Doors[step.OpenDoor].DisplayName} opens{(restricted ? " with dev override" : string.Empty)}", opened, message);
                }
                if (door.State != StationDoorState.Open) return; // wait for the animation
            }

            Vector3 target = new(step.X, 0.0f, step.Z);
            Vector3 offset = target - player.Position;
            offset.Y = 0;
            float distance = offset.Length();
            if (distance < 0.35f)
            {
                DetentionArea? area = scene.AreaAt(player.Position);
                TourCheck($"Reached '{step.Label}'", true, $"{FormatVector(player.Position)} {area?.Id}");
                NextWalkStep(tour);
                return;
            }
            float yaw = MathHelper.ToDegrees(MathF.Atan2(offset.X, offset.Z));
            camera.SetOrientation(yaw, 0.0f);
            KeyboardState keys = distance > 2.0f ? new KeyboardState(Keys.W, Keys.LeftShift) : new KeyboardState(Keys.W);
            player.Update(keys, camera, dt, _performanceDiagnostics);
            camera.Update(player.Position, dt, recenterMouse: false, scene);
            if (scene.IsOutOfBounds(player.Position) || !scene.GetGround(player.Position).Found)
                TourCheck($"Stayed within facility bounds walking to '{step.Label}'", false, FormatVector(player.Position));

            if (distance < tour.BestDistance - 0.02f)
            {
                tour.BestDistance = distance;
                tour.SinceProgress = 0;
            }
            else tour.SinceProgress += dt;
            if (tour.SinceProgress > 3.0f)
            {
                TourCheck($"Reached '{step.Label}'", false, $"stuck at {FormatVector(player.Position)} {distance:0.00} m short");
                player.Teleport(target, yaw);
                NextWalkStep(tour);
            }
        }

        private static void NextWalkStep(StoryTourState tour)
        {
            tour.Index++;
            tour.BestDistance = float.MaxValue;
            tour.SinceProgress = 0;
        }

        private void UpdateTourProbes(StoryTourState tour, DetentionFacilityScene scene, PlayerCharacter player, CharacterCamera camera, float dt)
        {
            if (tour.Index == 0 && tour.Timer == 0)
            {
                scene.ResetSession(); // all doors back to their initial state; override off
                scene.Update(10.0f);
            }
            if (tour.Index >= tour.Probes.Count)
            {
                tour.Phase = 2;
                return;
            }
            StoryProbe probe = tour.Probes[tour.Index];
            tour.Caption = $"Boundary probe {tour.Index + 1}/{tour.Probes.Count}: {probe.Label}";
            if (tour.Timer == 0)
            {
                player.Teleport(probe.Start, probe.YawDegrees);
                camera.SetOrientation(probe.YawDegrees, 0.0f);
            }
            tour.Timer += dt;
            player.Update(new KeyboardState(Keys.W, Keys.LeftShift), camera, dt, _performanceDiagnostics);
            camera.Update(player.Position, dt, recenterMouse: false, scene);
            if (tour.Timer >= 2.0f)
            {
                string? areaId = scene.AreaAt(player.Position)?.Id;
                bool contained = areaId == probe.ExpectedAreaId && !scene.IsOutOfBounds(player.Position);
                bool clear = !scene.Geometry.OverlapsSolid(player.Position, CapsuleControllerMath.Radius - 0.02f, CapsuleControllerMath.StandingHeight, out string hit);
                TourCheck($"Boundary holds: {probe.Label}", contained && clear, $"stopped at {FormatVector(player.Position)} area={areaId ?? "none"}{(clear ? string.Empty : $" overlapping {hit}")}");
                tour.Index++;
                tour.Timer = 0;
            }
        }

        private void UpdateTourShots(StoryTourState tour, DetentionFacilityScene scene, PlayerCharacter player, CharacterCamera camera, float dt)
        {
            if (tour.PendingCapturePath != null) return; // waiting for Draw
            if (tour.Index >= tour.Shots.Count)
            {
                tour.Phase = 4;
                return;
            }
            var shot = tour.Shots[tour.Index];
            if (tour.Frames == 1)
            {
                if (shot.Override && !scene.InspectionOverride)
                {
                    scene.InspectionOverride = true;
                    scene.OpenAllDoorsImmediately();
                }
                player.Teleport(shot.Position, shot.Yaw);
                _storyShowNpcDiagnostics = tour.DiagnosticShots.Contains(shot.Id);
                camera.FirstPerson = !shot.ThirdPerson;
                camera.SetOrientation(shot.Yaw, shot.Pitch);
                tour.Caption = shot.Id.StartsWith("s2_", StringComparison.Ordinal) ? $"STORY2 runtime evidence {shot.Id}: {shot.Caption}" : $"STORY1 runtime evidence {shot.Id}: {shot.Caption}";
                _storyMessage = string.Empty;
                _storyMessageRemaining = 0.0f;
            }
            player.Update(new KeyboardState(), camera, dt, _performanceDiagnostics);
            camera.Update(player.Position, dt, recenterMouse: false, scene);
            if (tour.Frames >= 45)
            {
                tour.PendingCapturePath = Path.Combine(tour.Directory, $"{shot.Id}.png");
            }
        }

        private void CaptureStoryScreenshot(string path)
        {
            StoryTourState tour = _storyTour!;
            try
            {
                PresentationParameters pp = GraphicsDevice.PresentationParameters;
                Color[] data = new Color[pp.BackBufferWidth * pp.BackBufferHeight];
                GraphicsDevice.GetBackBufferData(data);
                using Texture2D texture = new(GraphicsDevice, pp.BackBufferWidth, pp.BackBufferHeight, false, SurfaceFormat.Color);
                texture.SetData(data);
                using (FileStream stream = File.Create(path)) texture.SaveAsPng(stream, pp.BackBufferWidth, pp.BackBufferHeight);
                var shot = tour.Shots[tour.Index];
                DetentionArea? area = _storyScene!.AreaAt(_storyPlayer!.Position);
                TourCheck($"Screenshot {Path.GetFileName(path)}", File.Exists(path) && new FileInfo(path).Length > 10_000, $"{shot.Caption}; player {FormatVector(_storyPlayer.Position)} in {area?.Id ?? "none"}; {pp.BackBufferWidth}x{pp.BackBufferHeight}");
            }
            catch (Exception ex)
            {
                TourCheck($"Screenshot {Path.GetFileName(path)}", false, ex.Message);
            }
            tour.PendingCapturePath = null;
            tour.Index++;
            tour.Frames = 0;
        }

        private void FinishStoryTour(StoryTourState tour)
        {
            TourLog($"RESULT: {tour.Passed} passed, {tour.Failed} failed");
            StringBuilder report = new();
            report.AppendLine("# STORY1 + STORY2 detention facility runtime tour");
            report.AppendLine();
            report.AppendLine($"Generated by `--story-detention-tour` at {DateTime.Now:yyyy-MM-dd HH:mm:ss}. Renderer: MonoGame {GraphicsDevice.Adapter.Description}, back buffer {GraphicsDevice.PresentationParameters.BackBufferWidth}x{GraphicsDevice.PresentationParameters.BackBufferHeight}.");
            report.AppendLine();
            report.AppendLine($"**Result: {tour.Passed} passed, {tour.Failed} failed**");
            report.AppendLine();
            report.AppendLine("```");
            foreach (string line in tour.Log) report.AppendLine(line);
            report.AppendLine("```");
            File.WriteAllText(Path.Combine(tour.Directory, "story1_tour_report.md"), report.ToString());
            _storyTour = null;
            Console.WriteLine($"[STORY1 TOUR] Report written to {Path.Combine(tour.Directory, "story1_tour_report.md")}");
            Environment.ExitCode = tour.Failed == 0 ? 0 : 1;
            Exit();
        }
    }
}
