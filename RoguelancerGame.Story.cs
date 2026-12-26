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
        // STORY2 opening objective ("Settling In") and its story save slot.
        // Persistent progress survives exit/re-entry; transient state does not.
        private StoryOpeningObjective? _storyObjective;
        private StoryProgressStore? _storyProgressStore;
        // STORY3 escape planning: persistent steps live in the same story progress;
        // the open choice and the observation are per-visit only.
        private StoryEscapePlanning? _storyPlanning;
        // STORY4 storage and barter: no state of its own, everything is in the story progress.
        private StoryBarter? _storyBarter;
        private StoryChoicePrompt? _storyPrompt;
        private int _storyPromptIndex;
        private readonly StoryRoundWatch _storyWatch = new();
        private string _storySaveStatus = string.Empty;
        private float _storySaveStatusRemaining;

        // ------------------------------------------------------------------
        // Entry / exit
        // ------------------------------------------------------------------

        private void InitializeStoryDevelopmentEntry()
        {
            if (!_storyOptions.EnterDetentionAtStartup) return;
            Console.WriteLine("[STORY1] Development entry requested: Liberty Navy detention facility (--story-detention)");
            if (_storyOptions.RunTour && _storyOptions.StorySavePath == null)
            {
                // The tour owns its own story save beside its report and always starts the opening fresh.
                string tourSave = ResolveStorySavePath();
                if (File.Exists(tourSave)) File.Delete(tourSave);
            }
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

        private bool CanEnterStoryNow()
        {
            if (!_stationTestMode && _stationDockUI?.IsDocked != true && _systemMap?.IsVisible != true && _jumpHoleManager?.IsInTransit != true) return true;
            _notificationManager?.ShowMessage("Leave the current station/overlay before entering the detention facility", 3f);
            return false;
        }

        /// <summary>
        /// Everything temporary about being in the facility, rebuilt from the
        /// campaign: Adam in his cell, doors shut, everybody in place, nobody
        /// fighting. Reads nothing from disk and changes no campaign fact.
        /// </summary>
        private void ResetStoryVisit()
        {
            _storyScene!.ResetSession();
            _storyPlayer!.ResetToSpawn();
            _storyCamera!.Reset(_storyPlayer.Position, _storyScene.SpawnYawDegrees);
            _storyCamera.SetOrientation(_storyScene.SpawnYawDegrees, _storyScene.SpawnPitchDegrees);
            _storyCamera.Update(_storyPlayer.Position, 0.0f, recenterMouse: false, _storyScene);
            PopulateStoryFacility();
            _storyObjective!.ResetTransientState();
            _storyPlanning!.ResetTransientState();
            _storyBarter!.ResetTransientState();
            _storyBrawl!.ResetTransientState();
            _storyPrompt = null;
            _storyWatch.Stop();
            PrepareStoryFight();
            RebuildStoryInteractions();
        }

        private bool EnterStoryMode(KeyboardState keyboardState, string reason, bool fromMenu = false)
        {
            if (!CanEnterStoryNow() || !EnsureStorySceneLoaded()) return false;

            _storyFromMenu = fromMenu;
            _storyRecovery.Cancel();
            _storyAttempt.End();
            EnsureStoryProgressLoaded();
            ResetStoryVisit();
            _storyMessage = _storyBarter!.IsUnlocked && !_storyBarter.IsComplete
                ? $"Cell A-3, Liberty Navy Detention Facility LNDF-04. {_storyBarter.StepText}."
                : _storyBrawl!.IsUnlocked && !_storyBrawl.IsComplete
                ? $"Cell A-3, Liberty Navy Detention Facility LNDF-04. {_storyBrawl.StepText}."
                : _storyPlanning!.IsComplete
                ? "Cell A-3, Liberty Navy Detention Facility LNDF-04."
                : _storyPlanning.IsUnlocked
                ? $"Cell A-3, Liberty Navy Detention Facility LNDF-04. {_storyPlanning.StepText}."
                : $"You wake in cell A-3. Liberty Navy Detention Facility LNDF-04. Objective: {_storyObjective!.StepText}.";
            _storyMessageRemaining = 7.0f;
            _storyEscapeHeld = keyboardState.IsKeyDown(Keys.Escape);
            _storyInteractHeld = keyboardState.IsKeyDown(Keys.E);
            _storyEntryKeyHeld = keyboardState.IsKeyDown(Keys.F9);
            _storyMode = true;
            _storyEntryCount++;
            IsMouseVisible = false;
            Window.Title = $"Roguelancer - {DetentionFacilityScene.FacilityDisplayName}{(fromMenu ? string.Empty : " (STORY1 development)")}";
            Mouse.SetPosition(GraphicsDevice.Viewport.Width / 2, GraphicsDevice.Viewport.Height / 2);
            Console.WriteLine($"[STORY1] Entered {DetentionFacilityScene.FacilityId} ({reason}); entry #{_storyEntryCount}; spawn={DetentionFacilityScene.AdamSpawnId} at {FormatVector(_storyPlayer!.Position)} checkpoint={StoryCheckpoints.Reached(_storyObjective!).Id} dwelling={DetentionFacilityScene.AdamDwellingId}");
            return true;
        }

        private void ExitStoryMode()
        {
            if (!_storyMode) return;
            if (_storySaveFailed) SaveStoryProgress("retry on leaving");
            _storyMode = false;
            _storyRecovery.Cancel();
            _storyAttempt.End();
            _storyInteractions.Clear();
            _storyPrompt = null;
            _storyWatch.Stop();
            ClearStoryFight();
            _storyPopulation.Clear();
            Console.WriteLine("[STORY2] Population cleared on exit (shared character assets stay cached).");
            _storyMessage = string.Empty;
            _storyMessageRemaining = 0.0f;
            IsMouseVisible = !_playerShip.IsFreeFlightMode;
            Window.Title = "Roguelancer";
            _camera?.Follow(_playerShip.Position, _playerShip.Forward, _playerShip.Up, 1.0f);
            if (!_storyFromMenu) _notificationManager?.ShowMessage("Left the detention facility (development). F9 re-enters.", 3f);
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
            _storyMessageRemaining = MathF.Max(5.0f, message.Length / 16.0f);
            Console.WriteLine($"[STORY1] {message}");
        }

        // ------------------------------------------------------------------
        // STORY2 opening objective and story save slot
        // ------------------------------------------------------------------

        private string ResolveStorySavePath()
        {
            if (_storyOptions.StorySavePath != null) return _storyOptions.StorySavePath;
            if (_storyOptions.RunTour)
                return Path.Combine(_storyOptions.ScreenshotDirectory ?? Path.Combine(Directory.GetCurrentDirectory(), "story-screenshots"), "story_save_tour.json");
            return StoryProgressStore.GetDefaultPath();
        }

        /// <summary>Loads story progress once per game session (first facility entry).</summary>
        private void EnsureStoryProgressLoaded()
        {
            if (_storyObjective != null) return;
            _storyProgressStore = new StoryProgressStore(ResolveStorySavePath());
            if (_storyOptions.ResetStoryProgress && _storyProgressStore.Exists)
            {
                string aside = Path.ChangeExtension(_storyProgressStore.SavePath, $".reset-{DateTime.UtcNow:yyyyMMddHHmmss}.json");
                File.Move(_storyProgressStore.SavePath, aside);
                Console.WriteLine($"[STORY2] DEV --story-reset-progress: previous story save set aside as {aside}");
            }
            StoryProgressLoadStatus status = _storyProgressStore.TryLoad(out StoryProgressData? data, out string detail);
            List<string> warnings = new();
            UseStoryProgress(_storyProgressStore, StoryOpeningObjective.FromData(status == StoryProgressLoadStatus.Loaded ? data : null, warnings));
            Console.WriteLine($"[STORY2] Story save {_storyProgressStore.SavePath}: {status}{(string.IsNullOrEmpty(detail) ? string.Empty : $" ({detail})")}; objective step {_storyObjective!.Step}, escape planning {_storyPlanning!.Step}, holo-photo at {_storyObjective.LocationOf(StoryOpeningIds.PhotoItemId)}");
            foreach (string warning in warnings) Console.WriteLine($"[STORY2]   repaired: {warning}");
            if (status is StoryProgressLoadStatus.NewerVersion or StoryProgressLoadStatus.Corrupt)
            {
                _storySaveStatus = _storyProgressStore.IsReadOnly ? "Story save is unreadable or from a newer build; this session's progress will not be saved." : "Story save was unreadable; a copy was kept and the opening starts fresh.";
                _storySaveStatusRemaining = 10.0f;
            }
            else if (status == StoryProgressLoadStatus.Loaded && warnings.Count > 0)
            {
                SaveStoryProgress("repaired on load");
            }
        }

        /// <summary>Makes this the running campaign. Everything built on the old progress is replaced with it.</summary>
        private void UseStoryProgress(StoryProgressStore store, StoryOpeningObjective progress)
        {
            _storyProgressStore = store;
            _storyObjective = progress;
            _storyPlanning = new StoryEscapePlanning(progress);
            _storyBarter = new StoryBarter(progress, _storyPlanning);
            _storyBrawl = new StoryBrawl(progress, _storyBarter);
            _storyCheckpointId = StoryCheckpoints.Reached(progress).Id;
            _storySaveFailed = false;
        }

        private bool SaveStoryProgress(string reason)
        {
            if (_storyObjective == null || _storyProgressStore == null) return false;
            bool ok = _storyProgressStore.TrySave(_storyObjective.ToData(), out string failure);
            _storySaveFailed = !ok;
            StoryCheckpoint checkpoint = StoryCheckpoints.Reached(_storyObjective);
            _storySaveStatus = !ok ? $"Story progress NOT saved: {failure}" : checkpoint.Id == _storyCheckpointId ? "Progress saved" : $"Progress saved. Checkpoint: {checkpoint.Title}";
            if (ok) _storyCheckpointId = checkpoint.Id;
            _storySaveStatusRemaining = ok ? 3.0f : 8.0f;
            Console.WriteLine(ok
                ? $"[STORY2] Story progress saved ({reason}): step {_storyObjective.Step}, escape planning {_storyPlanning?.Step}, checkpoint {checkpoint.Id} -> {_storyProgressStore.SavePath}"
                : $"[STORY2] Story progress NOT saved ({reason}): {failure}");
            return ok;
        }

        /// <summary>Facility interactions plus the objective-aware locker and the interactive NPCs.</summary>
        private void RebuildStoryInteractions()
        {
            if (_storyScene == null || _storyObjective == null) return;
            _storyInteractions.Clear();
            _storyInteractions.AddRange(StoryOpeningInteractions.Build(_storyScene.BuildInteractions(SayStory), _storyPopulation.Characters, _storyObjective, HandleStoryInteractionResult,
                new StoryPlanningHooks(_storyPlanning!, OpenStoryPrompt, HoldStoryGuardForTalk, BeginStoryWatch, _storyBarter, _storyBrawl)));
        }

        // ------------------------------------------------------------------
        // STORY3 escape planning: choices, observation, guards
        // ------------------------------------------------------------------

        private void OpenStoryPrompt(StoryChoicePrompt prompt)
        {
            _storyPrompt = prompt;
            _storyPromptIndex = 0;
            _storyMessage = string.Empty;
            _storyMessageRemaining = 0.0f;
            Console.WriteLine($"[STORY3] {prompt.Speaker}: {prompt.Line} [{string.Join(" | ", prompt.Choices.Select(c => c.Text))}]");
        }

        private void ChooseStoryOption(int index)
        {
            if (_storyPrompt == null || index < 0 || index >= _storyPrompt.Choices.Count) return;
            StoryChoice choice = _storyPrompt.Choices[index];
            _storyPrompt = null;
            Console.WriteLine($"[STORY3] Adam: {choice.Text}");
            if (StoryBrawl.OwnsChoice(choice.Id))
            {
                HandleStoryInteractionResult(_storyBrawl!.Choose(choice.Id));
                if (choice.Id == StoryBrawlIds.FightChoiceId) BeginStoryFight();
                return;
            }
            if (!StoryBarter.OwnsChoice(choice.Id))
            {
                HandleStoryInteractionResult(_storyPlanning!.Choose(choice.Id));
                return;
            }
            HandleStoryInteractionResult(_storyBarter!.Choose(choice.Id, out StoryChoicePrompt? next));
            if (next != null) OpenStoryPrompt(next); // the locker stays open until Adam closes it
        }

        /// <summary>Digits pick directly; arrows or W/S and Enter pick the highlighted reply. E is ignored so a double press cannot choose. Esc steps away and changes nothing.</summary>
        private void UpdateStoryPromptInput(Func<Keys, bool> pressed)
        {
            int count = _storyPrompt!.Choices.Count;
            for (int i = 0; i < Math.Min(count, 9); i++)
            {
                if (!pressed(Keys.D1 + i) && !pressed(Keys.NumPad1 + i)) continue;
                ChooseStoryOption(i);
                return;
            }
            if (pressed(Keys.Down) || pressed(Keys.S)) _storyPromptIndex = (_storyPromptIndex + 1) % count;
            if (pressed(Keys.Up) || pressed(Keys.W)) _storyPromptIndex = (_storyPromptIndex + count - 1) % count;
            if (pressed(Keys.Enter)) ChooseStoryOption(_storyPromptIndex);
            else if (pressed(Keys.Escape))
            {
                _storyPrompt = null;
                _storyEscapeHeld = true; // the same key press must not also leave the facility
            }
        }

        private void HoldStoryGuardForTalk(string npcId)
        {
            _storyPopulation.FindPatrol(npcId)?.HoldForTalk(_storyPlayer!.Position, 4.0f);
            if (npcId == StoryBrawlIds.DrayNpcId) _storyFight?.TurnToPlayer();
        }

        private void BeginStoryWatch()
        {
            if (_storyWatch.IsWatching) return; // pressing E again must not discard what was already seen
            if (_storyScene!.InspectionOverride)
            {
                SayStory("DEV INSPECTION OVERRIDE is on: watching the block does not count until it is off (F8).");
                return;
            }
            _storyWatch.Begin();
            SayStory("You lean on the bars and watch the block. Keep Reyes in view until he has stopped at the arch and turned back.");
        }

        private void UpdateStoryWatch(float dt)
        {
            if (!_storyWatch.IsWatching) return;
            OnFootCharacter? guard = _storyPopulation.Find(StoryOpeningIds.BlockGuardNpcId);
            StoryGuardPatrol? patrol = _storyPopulation.FindPatrol(StoryOpeningIds.BlockGuardNpcId);
            if (guard == null || patrol == null)
            {
                _storyWatch.Stop();
                return;
            }
            switch (_storyWatch.Update(dt, _storyPlayer!.Position, _storyCamera!.MovementForward, guard, patrol, _storyScene!))
            {
                case StoryWatchEvent.LeftSpot: SayStory("You stop watching. Go back to the bars outside your cell to try again."); break;
                case StoryWatchEvent.OverrideActive: SayStory("DEV INSPECTION OVERRIDE is on: you stop watching, and this round does not count."); break;
                case StoryWatchEvent.MissedPause: SayStory("You lost sight of Reyes while he stood at the arch. Keep watching; he will be back."); break;
                case StoryWatchEvent.Learned: HandleStoryInteractionResult(_storyPlanning!.RecordRoundWatched()); break;
            }
        }

        private void HandleStoryInteractionResult(StoryInteractionResult result)
        {
            if (!string.IsNullOrEmpty(result.Line)) SayStory(result.Display);
            if (!result.ProgressChanged) return;
            SaveStoryProgress(result.ObjectiveCompleted ? "objective complete" : _storyBrawl!.IsUnlocked ? "fight outcome" : _storyBarter!.IsUnlocked ? "storage and barter" : $"checkpoint {(_storyPlanning!.IsUnlocked ? _storyPlanning.Step.ToString() : _storyObjective!.Step.ToString())}");
            RebuildStoryInteractions();
        }

        private StationInteraction? FindStoryInteractionTarget() =>
            _storyPlayer == null || _storyCamera == null || IsStoryFighting || _storyRecovery.IsActive
                ? null
                : StoryInteractionTargeting.FindTarget(
                    _storyFight?.OpponentIsAvailable == false ? _storyInteractions.Where(i => i.Id != StoryBrawlIds.DrayNpcId).ToList() : _storyInteractions, _storyPlayer.Position, _storyCamera.MovementForward);

        private (int Passed, int Failed) RunStory3EscapePlanningSmokeTest()
        {
            try
            {
                return new Story3EscapePlanningSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[STORY3 SMOKE] FAIL exception: {ex}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunStory4BarterSmokeTest()
        {
            try
            {
                return new Story4BarterSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[STORY4 SMOKE] FAIL exception: {ex}");
                return (0, 1);
            }
        }

        private (int Passed, int Failed) RunStory2ObjectiveSmokeTest()
        {
            try
            {
                return new Story2OpeningObjectiveSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[STORY2 OBJECTIVE SMOKE] FAIL exception: {ex}");
                return (0, 1);
            }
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
            if (_storySaveStatusRemaining > 0.0f)
            {
                _storySaveStatusRemaining = MathF.Max(0.0f, _storySaveStatusRemaining - dt);
                if (_storySaveStatusRemaining <= 0.0f) _storySaveStatus = string.Empty;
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

            if (_storyPrompt != null)
            {
                // Adam stands still while he answers; the prison keeps moving.
                UpdateStoryPromptInput(Pressed);
                UpdateStoryWorld(dt, new KeyboardState());
                return;
            }
            bool dev = !_storyFromMenu; // a campaign played from the menu has no development shortcuts through locked doors
            if ((!_storyEscapeHeld && Pressed(Keys.Escape)) || (dev && !_storyEntryKeyHeld && Pressed(Keys.F9)))
            {
                ExitStoryMode();
                if (_storyFromMenu) OpenStoryMenu("left the facility");
                return;
            }
            if (dev && Pressed(Keys.F8))
            {
                _storyScene.InspectionOverride = !_storyScene.InspectionOverride;
                SayStory(_storyScene.InspectionOverride
                    ? "DEV INSPECTION OVERRIDE ON: restricted doors can be opened (development only, not an escape)."
                    : "Dev inspection override off: restricted doors are locked again.");
            }
            if (Pressed(Keys.V))
            {
                _storyCamera.FirstPerson = !_storyCamera.FirstPerson;
                if (_storyViewBeforeFight != null) _storyViewBeforeFight = _storyCamera.FirstPerson; // a view picked during a fight is kept after it
                _storyCamera.SetOrientation(_storyCamera.YawDegrees, _storyCamera.FirstPerson ? 0.0f : -12.0f);
            }
            if (Pressed(Keys.F6)) _storyShowMarkers = !_storyShowMarkers;
            if (Pressed(Keys.F7)) _storyShowNpcDiagnostics = !_storyShowNpcDiagnostics;
            if (Pressed(Keys.F5) && _storyPreview != null) SayStory($"DEV preview clip: {_storyPreview.NextClip()}");
            if (Pressed(Keys.H)) _storyShowHelp = !_storyShowHelp;
            if (Pressed(Keys.F12)) _storyPlayer.CapsuleDebugVisible = !_storyPlayer.CapsuleDebugVisible;
            if (Pressed(Keys.R) && !_storyRecovery.IsActive)
            {
                _storyFight?.CallOff();
                _storyAdamMelee?.Stop();
                RestoreStoryView();
                _storyPlayer.ResetToSpawn();
                SayStory("Returned to cell A-3.");
            }

            UpdateStoryWorld(dt, keyboard, ReadStoryFightInput(keyboard, mouse));

            if (!_storyInteractHeld && Pressed(Keys.E))
            {
                StationInteraction? interaction = FindStoryInteractionTarget();
                interaction?.Action?.Invoke();
            }
        }

        private void UpdateStoryWorld(float dt, KeyboardState movement, MeleeInput combat = default)
        {
            _storyScene!.Update(dt);
            _storyPopulation.Update(dt, _storyPlayer!.Position);
            _storyPreview?.Update(dt);
            MoveStoryPlayer(dt, movement);
            UpdateStoryFight(dt, combat);
            _storyCamera!.Update(_storyPlayer.Position, dt, recenterMouse: IsActive, _storyScene);
            UpdateStoryWatch(dt);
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
                    npc.Renderer.Draw(_stationCharacterEffect, npc.WorldMatrix, view, projection, npc.Tint,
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
                string[] help = _storyFromMenu
                    ? new[]
                    {
                        "WASD move  Shift run  Space jump  Mouse look  E interact",
                        "V first/third person   R back to cell   H help",
                        "Esc  leave to the Story Mode menu",
                    }
                    : new[]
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
            StationInteraction? interaction = FindStoryInteractionTarget();
            if (interaction != null && _storyPrompt == null && !(_storyWatch.IsWatching && interaction.Id == StoryEscapeIds.WatchSpotId) && (_storyTour == null || _storyTour.ShowPrompt))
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
                const float scale = 0.8f;
                List<string> lines = WrapStoryText(_storyMessage, scale, width * 0.62f);
                float lineHeight = _font.LineSpacing * scale;
                float blockWidth = lines.Max(l => _font.MeasureString(l).X) * scale;
                Vector2 origin = new((width - blockWidth) * 0.5f, height * 0.78f);
                _spriteBatch.Draw(_pixel, new Rectangle((int)origin.X - 12, (int)origin.Y - 6, (int)blockWidth + 24, (int)(lineHeight * lines.Count) + 12), new Color(10, 16, 30) * 0.75f);
                for (int i = 0; i < lines.Count; i++)
                    _spriteBatch.DrawString(_font, lines[i], new Vector2(origin.X, origin.Y + i * lineHeight), new Color(230, 230, 210), 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
            DrawStoryObjectiveHud(width);
            DrawStoryFightHud(width, height);
            DrawStoryPrompt(width, height);
            DrawStoryRecoveryFade(width, height);
            if (_storyTour?.Caption is { Length: > 0 } caption)
            {
                Vector2 size = _font.MeasureString(caption) * 0.75f;
                _spriteBatch.Draw(_pixel, new Rectangle(width - (int)size.X - 40, height - 52, (int)size.X + 24, 36), Color.Black * 0.65f);
                _spriteBatch.DrawString(_font, caption, new Vector2(width - size.X - 28, height - 46), new Color(170, 200, 255), 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
            }
            // Centre dot in first person.
            if (_storyCamera.FirstPerson && _storyRecovery.Darkness <= 0.0f) _spriteBatch.Draw(_pixel, new Rectangle(width / 2 - 2, height / 2 - 2, 4, 4), Color.White * 0.7f);
            _spriteBatch.End();
        }

        /// <summary>STORY3: the open choice, in the same place and style as the story message box.</summary>
        private void DrawStoryPrompt(int width, int height)
        {
            if (_storyPrompt == null || _font == null || _pixel == null) return;
            const float scale = 0.8f;
            List<(string Text, Color Color, int Choice)> rows = WrapStoryText($"{_storyPrompt.Speaker}: {_storyPrompt.Line}", scale, width * 0.62f)
                .Select(l => (l, new Color(230, 230, 210), -1)).ToList();
            for (int i = 0; i < _storyPrompt.Choices.Count; i++)
                rows.Add(($"{i + 1}.  {_storyPrompt.Choices[i].Text}", i == _storyPromptIndex ? new Color(255, 205, 90) : Color.White, i));
            rows.Add(($"1-{Math.Min(_storyPrompt.Choices.Count, 9)} or Up/Down + Enter to answer   Esc to step away", new Color(160, 170, 190), -1));
            float lineHeight = _font.LineSpacing * scale + 4;
            float blockWidth = rows.Max(r => _font.MeasureString(r.Text).X) * scale;
            // A longer list (the locker) moves up so that it always fits above the bottom edge.
            Vector2 origin = new((width - blockWidth) * 0.5f, MathF.Min(height * 0.66f, height - lineHeight * rows.Count - 24));
            Rectangle back = new((int)origin.X - 16, (int)origin.Y - 10, (int)blockWidth + 32, (int)(lineHeight * rows.Count) + 18);
            _spriteBatch.Draw(_pixel, back, new Color(10, 16, 30) * 0.88f);
            _spriteBatch.Draw(_pixel, new Rectangle(back.X, back.Y, back.Width, 3), new Color(140, 220, 255));
            for (int i = 0; i < rows.Count; i++)
            {
                float y = origin.Y + i * lineHeight;
                if (rows[i].Choice >= 0 && rows[i].Choice == _storyPromptIndex)
                    _spriteBatch.Draw(_pixel, new Rectangle(back.X + 6, (int)y - 2, back.Width - 12, (int)lineHeight), new Color(255, 205, 90) * 0.16f);
                _spriteBatch.DrawString(_font, rows[i].Text, new Vector2(origin.X, y), rows[i].Color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
        }

        private List<string> WrapStoryText(string text, float scale, float maxWidth)
        {
            List<string> lines = new();
            string current = string.Empty;
            foreach (string word in text.Split(' '))
            {
                string candidate = current.Length == 0 ? word : $"{current} {word}";
                if (current.Length > 0 && _font!.MeasureString(candidate).X * scale > maxWidth)
                {
                    lines.Add(current);
                    current = word;
                }
                else current = candidate;
            }
            if (current.Length > 0) lines.Add(current);
            return lines;
        }

        /// <summary>
        /// STORY2 objective presentation: the objective panel (top right), name
        /// tags over interactive characters only, and a gold OBJECTIVE marker on
        /// the current target. Background characters get no tag.
        /// </summary>
        private void DrawStoryObjectiveHud(int width)
        {
            if (_font == null || _pixel == null || _storyObjective == null || _storyScene == null || _storyCamera == null) return;
            StoryOpeningObjective objective = _storyObjective;
            StoryEscapePlanning planning = _storyPlanning!;
            StoryBarter barter = _storyBarter!;
            StoryBrawl brawl = _storyBrawl!;
            string? targetId = brawl.IsUnlocked ? brawl.TargetId : planning.IsUnlocked ? planning.TargetId : objective.TargetId;
            IReadOnlyList<string> barterTargets = barter.TargetIds;
            Vector3 eye = _storyCamera.Position;
            int height = GraphicsDevice.Viewport.Height;
            Color gold = new(255, 205, 90);
            Color tagColor = new(140, 220, 255);

            void DrawTag(Vector3 world, string text, Color color, float maxDistance)
            {
                float distance = Vector3.Distance(eye, world);
                if (distance > maxDistance) return;
                Vector3 screen = GraphicsDevice.Viewport.Project(world, _storyCamera.Projection, _storyCamera.View, Matrix.Identity);
                if (screen.Z < 0.0f || screen.Z > 1.0f || screen.X < -200 || screen.X > width + 200 || screen.Y < -50 || screen.Y > height + 50) return;
                if (!_storyScene.Geometry.IsSegmentClear(eye, world)) return;
                float scale = MathHelper.Clamp(4.0f / MathF.Max(distance, 0.5f), 0.42f, 0.7f);
                Vector2 size = _font.MeasureString(text) * scale;
                _spriteBatch.Draw(_pixel, new Rectangle((int)(screen.X - size.X * 0.5f - 5), (int)(screen.Y - 2), (int)size.X + 10, (int)size.Y + 4), Color.Black * 0.55f);
                _spriteBatch.DrawString(_font, text, new Vector2(screen.X - size.X * 0.5f, screen.Y), color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }

            if (!_storyShowNpcDiagnostics)
            {
                foreach (OnFootCharacter npc in _storyPopulation.Characters)
                {
                    string? name = npc.Id == StoryBrawlIds.DrayNpcId && brawl.IsUnlocked ? StoryBrawlIds.DrayName : StoryOpeningObjective.InteractiveNpcNames.GetValueOrDefault(npc.Id);
                    if (name == null || IsStoryFighting) continue;
                    bool target = targetId == npc.Id || barterTargets.Contains(npc.Id);
                    DrawTag(npc.Position + new Vector3(0, 2.05f, 0), name, tagColor, 10.0f);
                    if (target) DrawTag(npc.Position + new Vector3(0, 2.45f, 0), "OBJECTIVE", gold, 30.0f);
                }
            }
            if (targetId == StoryEscapeIds.WatchSpotId && !_storyWatch.IsWatching)
                DrawTag(StoryRoundWatch.SpotPosition + new Vector3(0, 1.7f, 0), "OBJECTIVE: watch from here", gold, 30.0f);
            if (targetId == StoryOpeningIds.LockerInteractionId || barterTargets.Contains(StoryOpeningIds.LockerInteractionId))
            {
                StationInteraction? locker = _storyInteractions.FirstOrDefault(i => i.Id == StoryOpeningIds.LockerInteractionId);
                if (locker != null) DrawTag(locker.Position + new Vector3(0, 2.1f, 0), "OBJECTIVE: locker A-3", gold, 30.0f);
            }

            foreach (StationInteraction source in _storyInteractions.Where(i => i.Id is StoryBarterIds.BunkInteractionId or StoryBarterIds.CounterInteractionId && barterTargets.Contains(i.Id)))
                DrawTag(source.Position + new Vector3(0, 1.4f, 0), $"OBJECTIVE: {source.DisplayLabel.ToLowerInvariant()}", gold, 30.0f);

            List<string> lines = new()
            {
                brawl.IsUnlocked
                    ? brawl.IsComplete ? $"OBJECTIVE COMPLETE: {StoryBrawlIds.ObjectiveTitle}" : $"OBJECTIVE: {StoryBrawlIds.ObjectiveTitle}"
                    : barter.IsUnlocked
                    ? barter.IsComplete ? $"OBJECTIVE COMPLETE: {StoryBarterIds.ObjectiveTitle}"
                        : $"OBJECTIVE: {StoryBarterIds.ObjectiveTitle}  ({barter.StepNumber}/{StoryBarter.StepCount})"
                    : planning.IsUnlocked
                    ? planning.IsComplete ? $"OBJECTIVE COMPLETE: {StoryEscapeIds.ObjectiveTitle}"
                        : $"OBJECTIVE: {StoryEscapeIds.ObjectiveTitle}  ({planning.StepNumber}/{StoryEscapePlanning.StepCount}){(planning.IsDeferred ? "  - put off for now" : string.Empty)}"
                    : $"OBJECTIVE: {StoryOpeningIds.ObjectiveTitle}  ({objective.StepNumber}/{StoryOpeningObjective.StepCount})",
                brawl.IsUnlocked ? brawl.StepText : barter.IsUnlocked ? barter.StepText : planning.IsUnlocked ? planning.StepText : objective.StepText,
            };
            if (_storyWatch.IsWatching) lines.Add(_storyWatch.Status);
            if (barter.CanUseStorage)
                lines.Add($"Carrying ({barter.Carried.Count}/{StoryBarter.CarryCapacity}): {(barter.Carried.Count == 0 ? "nothing" : string.Join(", ", barter.Carried.Select(StoryBarter.NameOf)))}");
            if (!string.IsNullOrEmpty(_storySaveStatus)) lines.Add(_storySaveStatus);
            const float panelScale = 0.72f;
            float lineHeight = _font.LineSpacing * panelScale + 2;
            float panelWidth = MathF.Max(380.0f, lines.Max(l => _font.MeasureString(l).X) * panelScale + 24);
            Rectangle panel = new(width - (int)panelWidth - 16, 16, (int)panelWidth, (int)(lineHeight * lines.Count) + 18);
            _spriteBatch.Draw(_pixel, panel, Color.Black * 0.62f);
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, panel.Width, 3), gold);
            for (int i = 0; i < lines.Count; i++)
            {
                Color color = i == 0 ? gold : lines[i] == _storySaveStatus ? (_storySaveStatus.StartsWith("Progress", StringComparison.Ordinal) ? new Color(150, 220, 150) : new Color(255, 150, 90)) : Color.White;
                _spriteBatch.DrawString(_font, lines[i], new Vector2(panel.X + 12, panel.Y + 10 + i * lineHeight), color, 0f, Vector2.Zero, panelScale, SpriteEffects.None, 0f);
            }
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
            public int Phase;              // 0 walk, 1 probes, 2 re-entry, 5 objective walkthrough, 3 screenshots, 4 done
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
            // STORY2 objective walkthrough (phase 5).
            public bool ShowPrompt;
            public readonly List<(string Label, Func<StoryTourState, float, bool> Step)> ObjectiveActions = new();
            public bool CaptureDone;
            public float ActionTimer;
            /// <summary>Longest time one walkthrough action may take; watching a whole patrol round needs more than walking.</summary>
            public float ActionLimit = 20.0f;
            /// <summary>STORY5: the current step already moved Adam and advanced the fight this frame.</summary>
            public bool FightDriven;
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
            _storyPopulation.Update(dt, player.Position);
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
                    BuildObjectiveTourActions(tour);
                    tour.Phase = 5;
                    tour.Index = 0;
                    tour.Frames = 0;
                    break;
                }
                case 5: UpdateTourObjective(tour, dt); break;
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
            if (tour.Phase == 5)
            {
                try
                {
                    SaveBackBufferPng(path);
                    TourCheck($"Screenshot {Path.GetFileName(path)}", File.Exists(path) && new FileInfo(path).Length > 10_000, $"objective step {_storyObjective?.Step}; player {FormatVector(_storyPlayer!.Position)} in {_storyScene!.AreaAt(_storyPlayer.Position)?.Id ?? "none"}");
                }
                catch (Exception ex)
                {
                    TourCheck($"Screenshot {Path.GetFileName(path)}", false, ex.Message);
                }
                tour.PendingCapturePath = null;
                tour.CaptureDone = true;
                return;
            }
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

        private void SaveBackBufferPng(string path)
        {
            PresentationParameters pp = GraphicsDevice.PresentationParameters;
            Color[] data = new Color[pp.BackBufferWidth * pp.BackBufferHeight];
            GraphicsDevice.GetBackBufferData(data);
            using Texture2D texture = new(GraphicsDevice, pp.BackBufferWidth, pp.BackBufferHeight, false, SurfaceFormat.Color);
            texture.SetData(data);
            using FileStream stream = File.Create(path);
            texture.SaveAsPng(stream, pp.BackBufferWidth, pp.BackBufferHeight);
        }

        // ---------------------------------------------------- STORY2 objective walkthrough

        /// <summary>
        /// Plays the opening objective the way a player does: Adam walks with the
        /// real controller and collision, turns to face each target, and "presses
        /// E" through the same target selection and interaction actions as
        /// <see cref="UpdateStoryMode"/>. Then it proves save/load, exit/re-entry
        /// and a fresh-session reload from the story save.
        /// </summary>
        private void BuildObjectiveTourActions(StoryTourState tour)
        {
            var a = tour.ObjectiveActions;
            a.Clear();
            void Act(string label, Func<StoryTourState, float, bool> step) => a.Add((label, step));
            void Do(string label, Action action) => Act(label, (_, _) => { action(); return true; });
            void Walk(string label, float x, float z) => Act($"walk: {label}", (t, dt) => TourMoveToward(t, label, x, z, dt));
            void Face(float x, float z) => Do("face target", () =>
            {
                Vector3 o = new Vector3(x, 0, z) - _storyPlayer!.Position;
                _storyCamera!.SetOrientation(MathHelper.ToDegrees(MathF.Atan2(o.X, o.Z)), _storyCamera.FirstPerson ? -4.0f : -10.0f);
                _storyCamera.Update(_storyPlayer.Position, 1.0f / 60.0f, recenterMouse: false, _storyScene!);
            });
            void Press(string expectedId, string label) => Do($"press E: {label}", () =>
            {
                StationInteraction? target = FindStoryInteractionTarget();
                TourCheck($"E targets {label}", target?.Id == expectedId, $"target {target?.Id ?? "none"}, expected {expectedId}");
                target?.Action?.Invoke();
            });
            void Capture(string id) => Act($"capture {id}", (t, _) =>
            {
                if (t.CaptureDone) { t.CaptureDone = false; return true; }
                if (t.PendingCapturePath == null && t.ActionTimer > 0.4f) t.PendingCapturePath = Path.Combine(t.Directory, $"{id}.png");
                return false;
            });
            // STORY3: Reyes patrols, so wait until his round brings him within reach, then face him.
            void MeetReyes() => Act("wait for Reyes to come by", (t, _) =>
            {
                t.ActionLimit = 60.0f;
                Vector3 o = _storyPopulation.Find(StoryOpeningIds.BlockGuardNpcId)!.Position - _storyPlayer!.Position;
                o.Y = 0;
                if (o.Length() > 1.9f) return false;
                _storyCamera!.SetOrientation(MathHelper.ToDegrees(MathF.Atan2(o.X, o.Z)), -4.0f);
                _storyCamera.Update(_storyPlayer.Position, 1.0f / 60.0f, recenterMouse: false, _storyScene!);
                return true;
            });
            StoryOpeningObjective O() => _storyObjective!;
            OnFootCharacter Npc(string id) => _storyPopulation.Find(id)!;
            Vector3 kell = Npc(StoryOpeningIds.NeighbourNpcId).Position;
            Vector3 warden = Npc(StoryOpeningIds.WardenNpcId).Position;
            Vector3 vasko = Npc(StoryOpeningIds.GossipNpcId).Position;
            string savePath = _storyProgressStore!.SavePath;

            Do("preconditions", () =>
            {
                tour.ShowPrompt = true;
                _storyCamera!.FirstPerson = true; // the over-shoulder view puts Adam between the camera and the person he talks to
                TourCheck("STORY2 objective starts fresh: talk to Kell, holo-photo sealed in locker A-3",
                    O().Step == StoryOpeningStep.TalkToNeighbour && !O().LockerReleased && O().LocationOf(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.LockerLocation && !File.Exists(savePath), $"{O().Step}; save exists={File.Exists(savePath)}");
                List<string> npcTargets = _storyInteractions.Where(i => i.Id.StartsWith("npc.", StringComparison.Ordinal)).Select(i => i.Id).ToList();
                TourCheck("STORY2 exactly the four interactive characters are talkable; background NPCs are not",
                    npcTargets.Count == 4 && npcTargets.All(StoryOpeningObjective.IsInteractive) && npcTargets.Distinct().Count() == 4, string.Join(",", npcTargets));
                OnFootCharacter guard = Npc(StoryOpeningIds.BlockGuardNpcId), officer = Npc(StoryOpeningIds.WardenNpcId);
                TourCheck("STORY2 guards wear the genuine SWAT model (GPU skinned)", guard.HasGenuineModel && guard.Asset?.AssetId == StoryCharacterCatalog.SwatAssetKey && guard.Renderer?.IsGpuSkinningEnabled == true,
                    $"{guard.PresentationLabel}, asset {guard.Asset?.AssetId}, gpu={guard.Renderer?.IsGpuSkinningEnabled}");
                TourCheck("STORY2 the warden wears the genuine Alex model (GPU skinned)", officer.HasGenuineModel && officer.Asset?.AssetId == StoryCharacterCatalog.AlexAssetKey && officer.Renderer?.IsGpuSkinningEnabled == true,
                    $"{officer.PresentationLabel}, asset {officer.Asset?.AssetId}, gpu={officer.Renderer?.IsGpuSkinningEnabled}");
                List<OnFootCharacter> swat = _storyPopulation.Characters.Where(c => c.Asset?.AssetId == StoryCharacterCatalog.SwatAssetKey).ToList();
                TourCheck("STORY2 all SWAT-model NPCs share one parsed asset", swat.Count >= 2 && swat.All(c => ReferenceEquals(c.Asset, swat[0].Asset)), $"{swat.Count} SWAT npcs");
            });
            Capture("s2_15_objective_start_in_cell");

            // 1. The sealed locker refuses before the guard releases it.
            Walk("past the end of the bunk", -3.9f, 12.9f);
            Walk("locker A-3", -4.7f, 13.35f);
            Face(-5.6f, 13.4f);
            Press(StoryOpeningIds.LockerInteractionId, "locker A-3 (sealed)");
            Do("sealed check", () => TourCheck("Sealed locker grants nothing and does not advance", O().Step == StoryOpeningStep.TalkToNeighbour && O().LocationOf(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.LockerLocation && _storyMessage.Contains("seal", StringComparison.OrdinalIgnoreCase), _storyMessage));
            Capture("s2_16_locker_sealed");

            // 2. Leave the cell through the real door interaction.
            Walk("inside cell door", -3.3f, 13.1f);
            Face(-2.5f, 13.1f);
            Press(DetentionFacilityScene.AdamCellDoorId, "Adam's cell door");
            Act("cell door opens", (_, _) => _storyScene!.GetDoorController(DetentionFacilityScene.AdamCellDoorId).State == StationDoorState.Open);
            Walk("corridor outside A-3", -0.9f, 13.1f);

            // 3. Talk to Kell through the bars of open cell B-2.
            Walk("corridor facing cell B-2", 1.9f, 8.6f);
            Face(kell.X, kell.Z);
            Press(StoryOpeningIds.NeighbourNpcId, "Kell (looked at, beside his open cell door)");
            Do("kell check", () =>
            {
                TourCheck("Talking to Kell advances to asking the guard", O().Step == StoryOpeningStep.AskGuardToReleaseLocker, _storyMessage);
                StoryProgressStore reread = new(savePath);
                TourCheck("Checkpoint autosaved to the story save slot", reread.TryLoad(out StoryProgressData? d, out _) == StoryProgressLoadStatus.Loaded && d!.ObjectiveStep == nameof(StoryOpeningStep.AskGuardToReleaseLocker), savePath);
            });
            Capture("s2_17_talk_to_kell");
            Press(StoryOpeningIds.NeighbourNpcId, "Kell again");
            Do("kell repeat check", () => TourCheck("Repeating Kell does not skip a step", O().Step == StoryOpeningStep.AskGuardToReleaseLocker));

            // 4. Sergeant Reyes (SWAT model) releases the locker.
            Walk("corridor near the block guard", 0.0f, 16.0f);
            MeetReyes();
            Press(StoryOpeningIds.BlockGuardNpcId, "Sergeant Reyes");
            Do("reyes check", () =>
            {
                TourCheck("Reyes releases locker A-3", O().Step == StoryOpeningStep.CollectEffects && O().LockerReleased, _storyMessage);
                bool gateDenied = !_storyScene!.TryOperateDoor(DetentionFacilityScene.CellBlockGateId, out string denial);
                TourCheck("Restricted cell-block gate still refuses the prisoner", !_storyScene.InspectionOverride && gateDenied, denial);
            });
            Capture("s2_18_reyes_swat_releases_locker");

            // 5. Collect the effects.
            Walk("corridor outside A-3 (return)", -0.9f, 13.1f);
            Walk("inside cell door (return)", -3.3f, 13.1f);
            Walk("locker A-3 (return)", -4.7f, 13.35f);
            Face(-5.6f, 13.4f);
            Press(StoryOpeningIds.LockerInteractionId, "locker A-3 (released)");
            Do("complete check", () => TourCheck("Opening the released locker completes the objective with exactly one holo-photo on Adam",
                O().IsComplete && O().LocationOf(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.AdamLocation && O().CopiesOf(StoryOpeningIds.PhotoItemId) == 1, $"{O().Step}, copies {O().CopiesOf(StoryOpeningIds.PhotoItemId)}"));
            Capture("s2_19_objective_complete");
            Do("no duplicate", () =>
            {
                int revision = O().Revision;
                FindStoryInteractionTarget()?.Action?.Invoke();
                TourCheck("Opening the locker again grants nothing", O().CopiesOf(StoryOpeningIds.PhotoItemId) == 1 && O().Revision == revision, _storyMessage);
            });

            // 6. Save/load, exit/re-entry and a fresh-session reload.
            Do("save/load", () =>
            {
                List<string> warnings = new();
                StoryProgressStore reread = new(savePath);
                StoryProgressLoadStatus status = reread.TryLoad(out StoryProgressData? d, out _);
                StoryOpeningObjective loaded = StoryOpeningObjective.FromData(d, warnings);
                TourCheck("Story save reloads as complete with the holo-photo on Adam", status == StoryProgressLoadStatus.Loaded && warnings.Count == 0 && loaded.IsComplete && loaded.CopiesOf(StoryOpeningIds.PhotoItemId) == 1 && loaded.LocationOf(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.AdamLocation, string.Join("; ", warnings));
                loaded.UseLocker();
                TourCheck("A reloaded save cannot grant the reward again", loaded.CopiesOf(StoryOpeningIds.PhotoItemId) == 1 && loaded.Revision == 0);
                int interactions = _storyInteractions.Count, npcs = _storyPopulation.Characters.Count;
                ExitStoryMode();
                TourCheck("Exit clears interactions and population", _storyInteractions.Count == 0 && _storyPopulation.Characters.Count == 0);
                // Simulate a new game session: forget in-memory progress, re-enter, reload from disk.
                _storyObjective = null;
                _storyProgressStore = null;
                EnterStoryMode(new KeyboardState(), "tour fresh-session re-entry");
                TourCheck("Fresh-session re-entry restores completed progress from the story save", O().IsComplete && O().LocationOf(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.AdamLocation && O().CopiesOf(StoryOpeningIds.PhotoItemId) == 1, $"{O().Step}");
                TourCheck("Re-entry rebuilds interactions and NPCs without duplicates", _storyInteractions.Count == interactions && _storyInteractions.Select(i => i.Id).Distinct().Count() == interactions && _storyPopulation.Characters.Count == npcs, $"{interactions} interactions, {npcs} npcs");
                TourCheck("Re-entry starts Adam back in cell A-3 with transient state reset", _storyScene!.AreaAt(_storyPlayer!.Position)?.Id == DetentionFacilityScene.AdamCellAreaId && !_storyScene.InspectionOverride);
                tour.ShowPrompt = true;
                _storyCamera!.FirstPerson = true; // the over-shoulder view puts Adam between the camera and the person he talks to
            });

            // 7. Atmosphere characters: the warden (Alex) and Vasko.
            Walk("inside cell door", -3.3f, 13.1f);
            Face(-2.5f, 13.1f);
            Press(DetentionFacilityScene.AdamCellDoorId, "Adam's cell door");
            Act("cell door opens", (_, _) => _storyScene!.GetDoorController(DetentionFacilityScene.AdamCellDoorId).State == StationDoorState.Open);
            Walk("corridor outside A-3", -0.9f, 13.1f);
            Walk("north end of cell block", 0.0f, 22.6f);
            Walk("common area entrance", -1.2f, 24.9f);
            Face(warden.X, warden.Z);
            Press(StoryOpeningIds.WardenNpcId, "Warden Hollis");
            Do("warden check", () => TourCheck("The warden speaks (atmosphere only, no progress)", _storyMessage.StartsWith("Warden Hollis:", StringComparison.Ordinal) && O().IsComplete, _storyMessage));
            Capture("s2_20_warden_alex");
            Walk("west of the tables", -6.9f, 26.2f);
            Walk("beside Vasko", -6.9f, 27.3f);
            Face(vasko.X, vasko.Z);
            Press(StoryOpeningIds.GossipNpcId, "Vasko");
            Do("vasko check", () => TourCheck("Vasko hints at the checkpoint routine", _storyMessage.StartsWith("Vasko:", StringComparison.Ordinal), _storyMessage));
            Capture("s2_21_vasko_common_area");
            Do("background check", () =>
            {
                OnFootCharacter orderly = Npc("npc.medical.orderly");
                bool nearby = Vector3.Distance(orderly.Position, _storyPlayer!.Position) < StoryOpeningInteractions.TalkRadius;
                TourCheck("A background character within reach offers no interaction", nearby && _storyInteractions.All(i => i.Id != orderly.Id), $"orderly {Vector3.Distance(orderly.Position, _storyPlayer.Position):0.00} m away");
            });
            BuildEscapeTourActions(tour, Act, Do, Walk, Face, Press, Capture, MeetReyes);
            BuildBarterTourActions(tour, Act, Do, Walk, Face, Press, Capture);
            BuildBrawlTourActions(tour, Act, Do, Walk, Face, Press, Capture);
            BuildCampaignTourActions(tour, Do, Capture);
            Do("walkthrough end", () => tour.ShowPrompt = false);
        }

        /// <summary>
        /// STORY3 walkthrough, continuing from the completed STORY2 opening:
        /// defer, reload, return, explore, watch a real patrol round, report,
        /// reload again. Uses the production prompt, targeting and controller.
        /// </summary>
        private void BuildEscapeTourActions(
            StoryTourState tour,
            Action<string, Func<StoryTourState, float, bool>> act,
            Action<string, Action> run,
            Action<string, float, float> walk,
            Action<float, float> face,
            Action<string, string> press,
            Action<string> capture,
            Action meetReyes)
        {
            StoryEscapePlanning P() => _storyPlanning!;
            string savePath = _storyProgressStore!.SavePath;
            Vector3 kell = _storyPopulation.Find(StoryOpeningIds.NeighbourNpcId)!.Position;

            void Reload(string reason)
            {
                ExitStoryMode();
                _storyObjective = null;
                _storyPlanning = null;
                _storyProgressStore = null;
                EnterStoryMode(new KeyboardState(), reason);
                tour.ShowPrompt = true;
                _storyCamera!.FirstPerson = true;
            }
            void LeaveCell()
            {
                walk("inside cell door", -3.3f, 13.1f);
                face(-2.5f, 13.1f);
                press(DetentionFacilityScene.AdamCellDoorId, "Adam's cell door");
                act("cell door opens", (_, _) => _storyScene!.GetDoorController(DetentionFacilityScene.AdamCellDoorId).State == StationDoorState.Open);
                walk("corridor outside A-3", -0.9f, 13.1f);
            }
            void GoToKell()
            {
                walk("corridor facing cell B-2", 1.9f, 8.6f);
                face(kell.X, kell.Z);
            }
            void Watch(bool lookAway) => act(lookAway ? "watch, but look away" : "watch Reyes's round", (t, dt) =>
            {
                t.ActionLimit = 150.0f;
                Vector3 o = _storyPopulation.Find(StoryOpeningIds.BlockGuardNpcId)!.Position - _storyPlayer!.Position;
                _storyCamera!.SetOrientation(MathHelper.ToDegrees(MathF.Atan2(o.X, o.Z)) + (lookAway ? 180.0f : 0.0f), -3.0f);
                _storyCamera.Update(_storyPlayer.Position, dt, recenterMouse: false, _storyScene!);
                UpdateStoryWatch(dt);
                return lookAway ? _storyMessage.StartsWith("You lost sight", StringComparison.Ordinal) : P().Step != StoryEscapeStep.WatchTheRound || !_storyWatch.IsWatching;
            });

            run("STORY3 unlocked", () =>
            {
                TourCheck("STORY3 the talk with Kell is available after 'Settling In'", P().Step == StoryEscapeStep.TalkToKell && P().TargetId == StoryOpeningIds.NeighbourNpcId, P().StepText);
                TourCheck("STORY3 two guards patrol, using the genuine SWAT walk clip", _storyPopulation.Patrols.Count == 2
                    && _storyPopulation.Patrols.All(x => _storyPopulation.Find(x.NpcId) is { HasGenuineModel: true } g && g.Animation!.HasClip(CharacterAnimationState.WalkForward)));
            });
            walk("common area entrance (return)", -1.2f, 24.9f);
            walk("north end of cell block (return)", 0.0f, 22.6f);

            // Defer first, then prove it survives a reload and can be reversed.
            GoToKell();
            press(StoryOpeningIds.NeighbourNpcId, "Kell (escape talk)");
            run("prompt check", () => TourCheck("STORY3 Kell opens a two-way choice", _storyPrompt?.Choices.Count == 2 && !P().IsDeferred, _storyPrompt?.Line ?? "no prompt"));
            capture("s3_01_kell_choice");
            run("prompt keys", () =>
            {
                // The production key handler: E is ignored, Esc steps away without choosing.
                UpdateStoryPromptInput(k => k == Keys.E);
                bool ignoredE = _storyPrompt != null;
                UpdateStoryPromptInput(k => k == Keys.Escape);
                TourCheck("STORY3 E does not pick a reply and Esc steps away unchanged, still in the facility", ignoredE && _storyPrompt == null && _storyMode && P().Step == StoryEscapeStep.TalkToKell && !P().IsDeferred);
                _storyEscapeHeld = false;
            });
            press(StoryOpeningIds.NeighbourNpcId, "Kell (asked again)");
            run("choose: not now (Down, Enter)", () =>
            {
                UpdateStoryPromptInput(k => k == Keys.Down);
                UpdateStoryPromptInput(k => k == Keys.Enter);
            });
            run("deferred check", () => TourCheck("STORY3 'Not now' defers without closing the story", _storyPrompt == null && P().IsDeferred && P().Step == StoryEscapeStep.TalkToKell, _storyMessage));
            capture("s3_02_deferred");
            run("reload while deferred", () =>
            {
                Reload("tour reload while deferred");
                TourCheck("STORY3 the deferral survives a fresh-session reload and is still open", O().IsComplete && P().IsDeferred && P().TargetId == StoryOpeningIds.NeighbourNpcId, savePath);
            });
            LeaveCell();
            GoToKell();
            press(StoryOpeningIds.NeighbourNpcId, "Kell (returning)");
            run("returning check", () => TourCheck("STORY3 Kell remembers and offers the choice again", _storyPrompt?.Line.StartsWith("Still here", StringComparison.Ordinal) == true, _storyPrompt?.Line ?? "no prompt"));
            run("choose: explore (key 1)", () => UpdateStoryPromptInput(k => k == Keys.D1));
            run("accepted check", () => TourCheck("STORY3 exploring starts the observation objective", P().Step == StoryEscapeStep.WatchTheRound && _storyInteractions.Count(i => i.Id == StoryEscapeIds.WatchSpotId) == 1, _storyMessage));
            capture("s3_03_accepted");

            // Watch the round for real.
            walk("bars outside cell A-3", StoryRoundWatch.SpotPosition.X, StoryRoundWatch.SpotPosition.Z);
            face(-1.9f, 20.0f);
            press(StoryEscapeIds.WatchSpotId, "the bars outside the cell");
            Watch(lookAway: true);
            run("E while watching", () =>
            {
                FindStoryInteractionTarget()?.Action?.Invoke();
                TourCheck("STORY3 pressing E again while watching does not restart the observation", _storyWatch.IsWatching && _storyMessage.StartsWith("You lost sight", StringComparison.Ordinal), _storyMessage);
            });
            run("missed check", () => TourCheck("STORY3 looking away does not complete the observation", P().Step == StoryEscapeStep.WatchTheRound && _storyWatch.IsWatching, _storyMessage));
            act("Reyes walks back", (t, dt) =>
            {
                t.ActionLimit = 60.0f;
                OnFootCharacter guard = _storyPopulation.Find(StoryOpeningIds.BlockGuardNpcId)!;
                Vector3 o = guard.Position - _storyPlayer!.Position;
                _storyCamera!.SetOrientation(MathHelper.ToDegrees(MathF.Atan2(o.X, o.Z)), -3.0f);
                _storyCamera.Update(_storyPlayer.Position, dt, recenterMouse: false, _storyScene!);
                UpdateStoryWatch(dt);
                if (guard.Position.Z > 15.0f) return false;
                TourCheck("STORY3 the patrolling guard plays the walk clip while moving", guard.Animation?.State == CharacterAnimationState.WalkForward, guard.AnimationLabel);
                return true;
            });
            capture("s3_04_reyes_walking");
            act("Reyes reaches the arch", (t, dt) =>
            {
                t.ActionLimit = 90.0f;
                OnFootCharacter guard = _storyPopulation.Find(StoryOpeningIds.BlockGuardNpcId)!;
                Vector3 o = guard.Position - _storyPlayer!.Position;
                _storyCamera!.SetOrientation(MathHelper.ToDegrees(MathF.Atan2(o.X, o.Z)), -3.0f);
                _storyCamera.Update(_storyPlayer.Position, dt, recenterMouse: false, _storyScene!);
                UpdateStoryWatch(dt);
                if (_storyPopulation.FindPatrol(guard.Id)!.CurrentPostId != StoryGuardPatrolPlan.ArchPostId) return false;
                TourCheck("STORY3 the guard idles at the arch", guard.Animation?.State == CharacterAnimationState.Idle, guard.AnimationLabel);
                return true;
            });
            Watch(lookAway: false);
            run("learned check", () => TourCheck("STORY3 watching a full stop at the arch completes the observation", P().Step == StoryEscapeStep.ReportToKell && !_storyScene!.InspectionOverride, _storyMessage));
            capture("s3_05_round_watched");

            // Report, then prove completion persists and nothing opened.
            GoToKell();
            press(StoryOpeningIds.NeighbourNpcId, "Kell (report)");
            run("payoff check", () => TourCheck("STORY3 Kell's payoff completes the objective", P().IsComplete && O().HasFlag(StoryEscapeIds.ArchPauseKnownFlag), _storyMessage));
            capture("s3_06_objective_complete");
            run("doors stay locked", () =>
            {
                string[] opened = _storyScene!.Doors.Values.Where(d => d.Restricted && _storyScene.TryOperateDoor(d.Id, out _)).Select(d => d.Id).ToArray();
                TourCheck("STORY3 every restricted door still refuses Adam", opened.Length == 0 && !_storyScene.InspectionOverride, string.Join(",", opened));
            });
            run("reload after completion", () =>
            {
                Reload("tour reload after STORY3");
                TourCheck("STORY3 completion survives a fresh-session reload", O().IsComplete && P().IsComplete && O().CopiesOf(StoryOpeningIds.PhotoItemId) == 1 && _storyInteractions.All(i => i.Id != StoryEscapeIds.WatchSpotId), P().StepText);
                TourCheck("STORY3 re-entry has two patrols and no duplicate characters", _storyPopulation.Patrols.Count == 2 && _storyPopulation.Characters.Select(c => c.Id).Distinct().Count() == _storyPopulation.Characters.Count);
            });
            LeaveCell();
            walk("corridor beside the patrol line", 0.0f, 16.0f);
            meetReyes();
            press(StoryOpeningIds.BlockGuardNpcId, "Sergeant Reyes on patrol");
            act("Reyes turns to Adam", (t, _) => t.ActionTimer > 1.0f);
            run("talk hold check", () => TourCheck("STORY3 a patrolling guard stops to talk", _storyPopulation.FindPatrol(StoryOpeningIds.BlockGuardNpcId)!.State == StoryPatrolState.Talking, _storyMessage));
            run("third person", () => { _storyCamera!.FirstPerson = false; _storyCamera.SetOrientation(_storyCamera.YawDegrees + 30.0f, -10.0f); });
            act("Adam settles into his idle", (t, dt) =>
            {
                _storyPlayer!.Update(new KeyboardState(), _storyCamera!, dt, _performanceDiagnostics); // walkthrough steps otherwise freeze his animation clock
                _storyCamera!.Update(_storyPlayer.Position, dt, recenterMouse: false, _storyScene!);
                return t.ActionTimer > 0.5f;
            });
            capture("s3_07_reyes_third_person");

            StoryOpeningObjective O() => _storyObjective!;
        }

        /// <summary>
        /// STORY4 walkthrough, continuing from the completed STORY3: ask Vasko
        /// empty-handed, collect the ration bar, hit the carry limit, use the
        /// locker, reload, trade with Vasko and Kell, reload again.
        /// </summary>
        private void BuildBarterTourActions(
            StoryTourState tour,
            Action<string, Func<StoryTourState, float, bool>> act,
            Action<string, Action> run,
            Action<string, float, float> walk,
            Action<float, float> face,
            Action<string, string> press,
            Action<string> capture)
        {
            StoryBarter B() => _storyBarter!;
            string? At(string item) => _storyObjective!.LocationOf(item);
            Vector3 kell = _storyPopulation.Find(StoryOpeningIds.NeighbourNpcId)!.Position;
            Vector3 vasko = _storyPopulation.Find(StoryOpeningIds.GossipNpcId)!.Position;

            void Reload(string reason)
            {
                ExitStoryMode();
                _storyObjective = null;
                _storyPlanning = null;
                _storyBarter = null;
                _storyProgressStore = null;
                EnterStoryMode(new KeyboardState(), reason);
                tour.ShowPrompt = true;
                _storyCamera!.FirstPerson = true;
            }
            void Key(string label, Keys key) => run($"key {key}: {label}", () =>
            {
                TourCheck($"STORY4 a prompt is open for '{label}'", _storyPrompt != null, _storyPrompt?.Line ?? "no prompt");
                if (_storyPrompt != null) UpdateStoryPromptInput(k => k == key);
            });
            void ToVasko()
            {
                walk("north end of cell block", 0.0f, 22.6f);
                walk("common area entrance", -1.2f, 24.9f);
                walk("west of the tables", -6.9f, 26.2f);
                walk("beside Vasko", -6.9f, 27.3f);
                face(vasko.X, vasko.Z);
                press(StoryOpeningIds.GossipNpcId, "Vasko (barter)");
            }
            void FromVaskoToBlock()
            {
                walk("west of the tables (return)", -6.9f, 26.2f);
                walk("common area entrance (return)", -1.2f, 24.9f);
                walk("north end of cell block (return)", 0.0f, 22.6f);
            }
            void ToLocker()
            {
                walk("past the end of the bunk", -3.9f, 12.9f);
                walk("locker A-3", -4.7f, 13.35f);
                face(-5.6f, 13.4f);
                press(StoryOpeningIds.LockerInteractionId, "locker A-3 (storage)");
            }
            void ToBunk()
            {
                walk("cell floor", -3.6f, 11.9f);
                walk("beside the bunk", -4.5f, 11.7f);
                face(-5.6f, 11.3f);
                press(StoryBarterIds.BunkInteractionId, "the bunk");
            }
            void LeaveCell()
            {
                walk("inside cell door", -3.3f, 13.1f);
                face(-2.5f, 13.1f);
                press(DetentionFacilityScene.AdamCellDoorId, "Adam's cell door");
                act("cell door opens", (_, _) => _storyScene!.GetDoorController(DetentionFacilityScene.AdamCellDoorId).State == StationDoorState.Open);
                walk("corridor outside A-3", -0.9f, 13.1f);
            }

            run("STORY4 unlocked", () =>
            {
                _storyCamera!.FirstPerson = true;
                TourCheck("STORY4 trading opens after STORY3 and points at the mess counter", B().IsUnlocked && !B().IsComplete && B().TargetIds.SequenceEqual(new[] { StoryBarterIds.CounterInteractionId }), B().StepText);
            });
            ToVasko();
            capture("s4_01_vasko_offer_missing_item");
            Key("try to trade with nothing", Keys.D1);
            run("refused check", () => TourCheck("STORY4 no ration bar, no trade", _storyPrompt == null && !_storyObjective!.HasFlag(StoryBarterIds.GateGuardKnownFlag), _storyMessage));

            walk("west of the tables (to the mess hall)", -6.9f, 26.2f);
            walk("common area entrance", -1.2f, 24.9f);
            walk("common area east", 8.6f, 26.2f);
            walk("common area by the mess arch", 8.6f, 31.0f);
            walk("mess hall", 12.0f, 31.0f);
            walk("mess hall aisle", 12.0f, 33.2f);
            walk("mess hall aisle east", 22.4f, 33.2f);
            walk("serving line", 22.4f, 31.9f);
            face(24.0f, 32.0f);
            capture("s4_02_mess_counter");
            press(StoryBarterIds.CounterInteractionId, "the serving counter");
            run("ration check", () => TourCheck("STORY4 the counter gives one ration bar", At(StoryBarterIds.RationItemId) == StoryOpeningIds.AdamLocation && B().Carried.Count == 2 && !B().CanCollectFrom(StoryBarterIds.CounterInteractionId), _storyMessage));
            walk("mess hall aisle east (return)", 22.4f, 33.2f);
            walk("mess hall aisle (return)", 12.0f, 33.2f);
            walk("mess hall (return)", 12.0f, 31.0f);
            walk("back through the mess arch", 8.6f, 31.0f);
            walk("common area east (return)", 8.6f, 26.2f);
            walk("common area entrance (return)", -0.6f, 24.9f);
            walk("north end of cell block (return)", 0.0f, 22.6f);
            walk("corridor outside A-3 (return)", -0.9f, 13.1f);
            walk("inside cell door (return)", -3.3f, 13.1f);

            ToBunk();
            run("full check", () => TourCheck("STORY4 the carry limit keeps the blanket on the bunk", At(StoryBarterIds.BlanketItemId) == null && B().CanCollectFrom(StoryBarterIds.BunkInteractionId) && _storyMessage.StartsWith("You are already carrying", StringComparison.Ordinal), _storyMessage));
            capture("s4_03_carry_limit");
            ToLocker();
            capture("s4_04_locker_panel");
            Key("store the holo-photo", Keys.D1);
            run("stored check", () => TourCheck("STORY4 the photo is stored and the locker stays open", At(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.LockerLocation && _storyPrompt?.Choices.Any(c => c.Text.StartsWith("Take:", StringComparison.Ordinal)) == true, _storyPrompt?.Line ?? "no prompt"));
            capture("s4_05_locker_stored");
            Key("close the locker", Keys.Escape);
            run("closed check", () =>
            {
                TourCheck("STORY4 Esc closes the locker, not the facility", _storyPrompt == null && _storyMode);
                _storyEscapeHeld = false;
            });
            ToBunk();
            run("blanket check", () => TourCheck("STORY4 with room to carry it, Adam takes the blanket", At(StoryBarterIds.BlanketItemId) == StoryOpeningIds.AdamLocation, _storyMessage));
            run("reload with items", () =>
            {
                Reload("tour reload with stored and carried items");
                TourCheck("STORY4 stored and carried items survive a fresh-session reload", At(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.LockerLocation && B().Carried.Count == 2 && B().Stored.Count == 1
                    && !B().CanCollectFrom(StoryBarterIds.BunkInteractionId) && !B().CanCollectFrom(StoryBarterIds.CounterInteractionId), string.Join(", ", B().Carried));
            });

            LeaveCell();
            ToVasko();
            Key("trade the ration bar", Keys.D1);
            run("info check", () => TourCheck("STORY4 Vasko takes the ration bar and talks", _storyObjective!.HasFlag(StoryBarterIds.GateGuardKnownFlag) && At(StoryBarterIds.RationItemId) == StoryBarterIds.VaskoLocation, _storyMessage));
            capture("s4_06_vasko_information");
            press(StoryOpeningIds.GossipNpcId, "Vasko (second offer)");
            capture("s4_07_vasko_diversion_offer");
            Key("not now", Keys.D2);
            FromVaskoToBlock();
            walk("corridor facing cell B-2", 1.9f, 8.6f);
            face(kell.X, kell.Z);
            press(StoryOpeningIds.NeighbourNpcId, "Kell (barter)");
            capture("s4_08_kell_offer");
            Key("trade the blanket", Keys.D1);
            run("shim check", () => TourCheck("STORY4 Kell takes the blanket for one steel shim, and the objective completes", B().IsComplete && At(StoryBarterIds.ShimItemId) == StoryOpeningIds.AdamLocation && At(StoryBarterIds.BlanketItemId) == StoryBarterIds.KellLocation, _storyMessage));
            capture("s4_09_objective_complete");
            run("repeat check", () =>
            {
                int revision = _storyObjective!.Revision;
                FindStoryInteractionTarget()?.Action?.Invoke();
                TourCheck("STORY4 Kell does not trade twice", _storyPrompt == null && _storyObjective.Revision == revision, _storyMessage);
                string[] opened = _storyScene!.Doors.Values.Where(d => d.Restricted && _storyScene.TryOperateDoor(d.Id, out _)).Select(d => d.Id).ToArray();
                TourCheck("STORY4 every restricted door still refuses Adam", opened.Length == 0 && !_storyScene.InspectionOverride, string.Join(",", opened));
            });
            run("reload after trades", () =>
            {
                Reload("tour reload after STORY4");
                TourCheck("STORY4 the trades survive a fresh-session reload and cannot be repeated", B().IsComplete && StoryBarter.Offers.All(o => B().Trade(o.DoneFlag) == default) && B().Carried.SequenceEqual(new[] { StoryBarterIds.ShimItemId })
                    && _storyObjective!.Possessions.Select(p => p.ItemId).Distinct().Count() == _storyObjective.Possessions.Count, B().StepText);
            });
            ToLocker();
            Key("take the photo back (Down, Enter)", Keys.Down);
            Key("take the photo back", Keys.Enter);
            run("final check", () => TourCheck("STORY4 the photo comes back out of the locker", At(StoryOpeningIds.PhotoItemId) == StoryOpeningIds.AdamLocation && B().Stored.Count == 0, _storyPrompt?.Line ?? "no prompt"));
            capture("s4_10_locker_after_reload");
            run("close", () => _storyPrompt = null);
        }

        private void UpdateTourObjective(StoryTourState tour, float dt)
        {
            if (tour.PendingCapturePath != null) return; // waiting for Draw
            if (tour.Index >= tour.ObjectiveActions.Count)
            {
                TourLog("Objective walkthrough complete.");
                tour.Phase = 3;
                tour.Index = 0;
                tour.Frames = 0;
                return;
            }
            var action = tour.ObjectiveActions[tour.Index];
            tour.Caption = $"Story objective walkthrough {tour.Index + 1}/{tour.ObjectiveActions.Count}: {action.Label}";
            tour.ActionTimer += dt;
            // Fight steps drive Adam themselves; an extra idle update would restart his walk every frame.
            if (!tour.FightDriven) _storyPlayer!.Update(new KeyboardState(), _storyCamera!, 0.0f, _performanceDiagnostics);
            tour.FightDriven = false;
            bool done;
            try { done = action.Step(tour, dt); }
            catch (Exception ex)
            {
                TourCheck($"Objective action '{action.Label}'", false, ex.Message);
                done = true;
            }
            if (!tour.FightDriven) UpdateStoryFight(dt, default); // Dray gets up and walks home while Adam does other things
            if (!done && tour.ActionTimer > tour.ActionLimit)
            {
                TourCheck($"Objective action '{action.Label}' finished in time", false, "timed out");
                done = true;
            }
            if (done)
            {
                tour.Index++;
                tour.ActionTimer = 0.0f;
                tour.ActionLimit = 20.0f;
                tour.BestDistance = float.MaxValue;
                tour.SinceProgress = 0.0f;
            }
        }

        /// <summary>One frame of walking toward a point with the real controller; true when arrived (or stuck, which fails).</summary>
        private bool TourMoveToward(StoryTourState tour, string label, float x, float z, float dt)
        {
            PlayerCharacter player = _storyPlayer!;
            CharacterCamera camera = _storyCamera!;
            Vector3 target = new(x, 0.0f, z);
            Vector3 offset = target - player.Position;
            offset.Y = 0;
            float distance = offset.Length();
            if (distance < 0.3f)
            {
                TourCheck($"Reached '{label}'", true, $"{FormatVector(player.Position)} {_storyScene!.AreaAt(player.Position)?.Id}");
                return true;
            }
            float yaw = MathHelper.ToDegrees(MathF.Atan2(offset.X, offset.Z));
            camera.SetOrientation(yaw, -8.0f);
            player.Update(distance > 2.0f ? new KeyboardState(Keys.W, Keys.LeftShift) : new KeyboardState(Keys.W), camera, dt, _performanceDiagnostics);
            camera.Update(player.Position, dt, recenterMouse: false, _storyScene!);
            if (distance < tour.BestDistance - 0.02f)
            {
                tour.BestDistance = distance;
                tour.SinceProgress = 0;
            }
            else tour.SinceProgress += dt;
            if (tour.SinceProgress > 3.0f)
            {
                TourCheck($"Reached '{label}'", false, $"stuck at {FormatVector(player.Position)} {distance:0.00} m short");
                player.Teleport(target, yaw);
                return true;
            }
            return false;
        }

        private void FinishStoryTour(StoryTourState tour)
        {
            TourLog($"RESULT: {tour.Passed} passed, {tour.Failed} failed");
            StringBuilder report = new();
            report.AppendLine("# STORY1 + STORY2 + STORY3 + STORY4 + STORY5 + STORY6 detention facility runtime tour");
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
