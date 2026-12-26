#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Roguelancer {
    /// <summary>
    /// STORY6 integration: the Story Mode menu (F11 in space flight, or
    /// <c>--story-menu</c>), starting and continuing the campaign, and the
    /// boundary at which an escape attempt is thrown away.
    /// </summary>
    public partial class RoguelancerGame {
        private StoryMenu? _storyMenu;
        /// <summary>The facility was entered through the menu: Esc returns there and development shortcuts are off.</summary>
        private bool _storyFromMenu;
        private string _storyCheckpointId = string.Empty;
        private bool _storySaveFailed;
        /// <summary>In memory only. Nothing in STORY6 starts one during play; STORY7 will.</summary>
        private readonly StoryEscapeAttempt _storyAttempt = new();

        private bool OpenStoryMenu(string reason)
        {
            if (_storyMenu != null || !CanEnterStoryNow()) return false;
            StoryCampaignSlot slot = StoryCampaignSlot.Read(new StoryProgressStore(ResolveStorySavePath()));
            _storyMenu = new StoryMenu(slot);
            IsMouseVisible = false;
            Window.Title = "Roguelancer - Story Mode";
            Console.WriteLine($"[STORY6] Story Mode menu opened ({reason}): save {slot.Status}, checkpoint {slot.Checkpoint?.Id ?? "none"}{(slot.Detail.Length == 0 ? string.Empty : $" ({slot.Detail})")}");
            return true;
        }

        private void CloseStoryMenu()
        {
            _storyMenu = null;
            IsMouseVisible = !_playerShip.IsFreeFlightMode;
            Window.Title = "Roguelancer";
        }

        private void UpdateStoryMenu(KeyboardState keyboard)
        {
            if (_storyTour != null)
            {
                UpdateStoryTour(1.0f / 60.0f);
                return;
            }
            HandleStoryMenuInput(key => keyboard.IsKeyDown(key) && _prevKeys.IsKeyUp(key), keyboard);
        }

        private void HandleStoryMenuInput(Func<Keys, bool> pressed, KeyboardState keyboard)
        {
            StoryMenu menu = _storyMenu!;
            StoryProgressStore store = new(ResolveStorySavePath());
            // The file is only re-read when something is about to be decided on it.
            if (pressed(Keys.Enter) || pressed(Keys.D1) || pressed(Keys.D2) || pressed(Keys.NumPad1) || pressed(Keys.NumPad2)) menu.Refresh(StoryCampaignSlot.Read(store));
            switch (menu.HandleInput(pressed))
            {
                case StoryMenuCommand.StartNew: StartNewCampaign(store, keyboard); break;
                case StoryMenuCommand.Continue: ContinueCampaign(store, menu.Slot, keyboard); break;
                case StoryMenuCommand.Close: CloseStoryMenu(); break;
            }
        }

        private void StartNewCampaign(StoryProgressStore store, KeyboardState keyboard)
        {
            // Load the facility first: a campaign that cannot be played must not replace one that can.
            if (!EnsureStorySceneLoaded())
            {
                _storyMenu!.Message = "The detention facility could not be loaded. Nothing was changed.";
                return;
            }
            StoryOpeningObjective progress = StoryOpeningObjective.CreateNew();
            if (!store.TryReplace(progress.ToData(), out string? backup, out string failure))
            {
                _storyMenu!.Message = $"A new campaign could not be saved: {failure}. Nothing was changed.";
                Console.WriteLine($"[STORY6] New campaign refused: {failure}");
                return;
            }
            Console.WriteLine($"[STORY6] New campaign -> {store.SavePath}{(backup == null ? string.Empty : $"; previous save kept as {backup}")}");
            UseStoryProgress(store, progress);
            EnterCampaign(keyboard, "new campaign");
        }

        private void ContinueCampaign(StoryProgressStore store, StoryCampaignSlot slot, KeyboardState keyboard)
        {
            List<string> warnings = new();
            UseStoryProgress(store, StoryOpeningObjective.FromData(slot.Data, warnings));
            foreach (string warning in warnings) Console.WriteLine($"[STORY6]   repaired: {warning}");
            if (!EnterCampaign(keyboard, "continue")) return;
            if (warnings.Count > 0) SaveStoryProgress("repaired on load");
            // Adam's first morning is told once; a continued campaign says where it stands instead.
            _storyMessage = $"Continuing from \"{StoryCheckpoints.Reached(_storyObjective!).Title}\". {CurrentStoryStepText()}.";
        }

        private bool EnterCampaign(KeyboardState keyboard, string reason)
        {
            if (!EnterStoryMode(keyboard, reason, fromMenu: true))
            {
                _storyMenu!.Message = "The detention facility could not be loaded. Your save has not been changed.";
                return false;
            }
            _storyMenu = null;
            return true;
        }

        private string CurrentStoryStepText() =>
            _storyBrawl!.IsUnlocked ? _storyBrawl.StepText
            : _storyBarter!.IsUnlocked ? _storyBarter.StepText
            : _storyPlanning!.IsUnlocked ? _storyPlanning.StepText
            : _storyObjective!.StepText;

        /// <summary>
        /// The recovery boundary for a failed or abandoned escape attempt
        /// (STORY7): the attempt is discarded and the facility is rebuilt from
        /// the campaign as it stands, with Adam in his cell. It does not go back
        /// to an older save, so nothing durable is lost and nothing is granted
        /// again. Safe as the relocation step of <see cref="DefeatRecovery"/>.
        /// Why the attempt ended, and any price for it, is the caller's business.
        /// </summary>
        private void RecoverStoryAttempt()
        {
            _storyAttempt.End();
            ResetStoryVisit();
            _storyMessage = string.Empty;
            _storyMessageRemaining = 0.0f;
        }

        private void DrawStoryMenu()
        {
            GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(6, 8, 12), 1.0f, 0);
            if (_font == null || _pixel == null || _storyMenu is not { } menu) return;
            int width = GraphicsDevice.Viewport.Width, height = GraphicsDevice.Viewport.Height;
            const int panelWidth = 760;
            Rectangle panel = new((width - panelWidth) / 2, Math.Max(20, height / 2 - 260), panelWidth, 520);
            Color blue = new(170, 200, 255), gold = new(255, 205, 90), grey = new(160, 170, 190);
            _spriteBatch.Begin();
            void Text(string text, float x, float y, Color color, float scale) => _spriteBatch.DrawString(_font, text, new Vector2(x, y), color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            _spriteBatch.Draw(_pixel, panel, new Color(14, 20, 34));
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, panel.Width, 3), new Color(90, 140, 230));
            float x = panel.X + 36, y = panel.Y + 28;
            Text(menu.ConfirmingNew ? "START A NEW CAMPAIGN?" : "STORY MODE", x, y, blue, 1.5f);
            y += 58;
            if (menu.Slot.CanContinue && !menu.ConfirmingNew)
                Text($"Saved campaign: {menu.Slot.Checkpoint!.Title}, {menu.Slot.Data!.SavedUtc.ToLocalTime().ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture)}", x, y, grey, 0.85f);
            foreach (string line in WrapStoryText(menu.Message, 0.85f, panelWidth - 72))
            {
                Text(line, x, y, gold, 0.85f);
                y += _font.LineSpacing * 0.85f;
            }
            y = panel.Y + 178;
            for (int i = 0; i < menu.Options.Count; i++)
            {
                StoryMenuOption option = menu.Options[i];
                bool selected = i == menu.Index;
                if (selected) _spriteBatch.Draw(_pixel, new Rectangle(panel.X + 20, (int)y - 8, panelWidth - 40, 70), gold * 0.14f);
                Text($"{i + 1}.  {option.Label}", x, y, !option.Enabled ? new Color(95, 100, 112) : selected ? gold : Color.White, 1.2f);
                Text(option.Detail, x + 34, y + 32, option.Enabled ? grey : new Color(95, 100, 112), 0.85f);
                y += 84;
            }
            Text($"Up/Down + Enter or 1-{menu.Options.Count} to choose    Esc to go back", x, panel.Bottom - 44, grey, 0.75f);
            _spriteBatch.End();
            if (_storyTour?.PendingCapturePath != null) CaptureStoryScreenshot(_storyTour.PendingCapturePath);
        }

        // ------------------------------------------------------------ walkthrough (--story-detention-tour)

        /// <summary>STORY6 walkthrough on the campaign that STORY2 to STORY5 just played: the real menu, files and facility, with a script pressing the keys.</summary>
        private void BuildCampaignTourActions(StoryTourState tour, Action<string, Action> run, Action<string> capture)
        {
            string save = _storyProgressStore!.SavePath;
            string played = string.Empty;
            string Facts()
            {
                StoryProgressData d = _storyObjective!.ToData();
                return string.Join(" ", d.CompletedObjectives.Concat(d.Flags).Concat(d.GrantedRewards).Concat(d.Possessions.Select(p => $"{p.ItemId}@{p.Location}")));
            }
            void Key(Keys key) => HandleStoryMenuInput(k => k == key, new KeyboardState());
            void Reopen()
            {
                ExitStoryMode();
                _storyMenu = null;
                OpenStoryMenu("tour");
            }
            bool InCell() => _storyMode && _storyMenu == null && Vector3.Distance(_storyPlayer!.Position, _storyScene!.SpawnPosition) < 0.05f && _storyScene.AreaAt(_storyPlayer.Position)?.Id == DetentionFacilityScene.AdamCellAreaId;

            run("STORY6 menu", () =>
            {
                played = Facts();
                Reopen();
                TourCheck("STORY6 the menu offers the played campaign at its named checkpoint", !_storyMode && _storyMenu?.Slot.Checkpoint?.Id == StoryCheckpointIds.ReadyForEscape && _storyMenu.Index == StoryMenu.ContinueIndex, _storyMenu?.Slot.Status.ToString() ?? "no menu");
            });
            capture("s6_01_menu_continue");
            run("STORY6 new asks first", () =>
            {
                byte[] before = File.ReadAllBytes(save);
                Key(Keys.D1);
                TourCheck("STORY6 New asks before replacing a save, with 'keep' selected", _storyMenu is { ConfirmingNew: true, Index: StoryMenu.KeepIndex } && File.ReadAllBytes(save).SequenceEqual(before), _storyMenu?.Message ?? "no menu");
            });
            capture("s6_02_confirm_new");
            run("STORY6 continue", () =>
            {
                byte[] before = File.ReadAllBytes(save);
                Key(Keys.Enter);
                TourCheck("STORY6 keeping the campaign returns to the menu", _storyMenu is { ConfirmingNew: false });
                Key(Keys.Enter);
                TourCheck("STORY6 Continue puts Adam in cell A-3 with every campaign fact and no new save", InCell() && Facts() == played && File.ReadAllBytes(save).SequenceEqual(before) && !_storyMessage.StartsWith("You wake", StringComparison.Ordinal), _storyMessage);
                TourCheck("STORY6 a finished objective is not offered again", _storyBrawl!.IsComplete && !_storyBarter!.CanCollectFrom(StoryBarterIds.BunkInteractionId) && !_storyBarter.CanCollectFrom(StoryBarterIds.CounterInteractionId));
            });
            capture("s6_03_continued");
            run("STORY6 attempt boundary", () =>
            {
                byte[] before = File.ReadAllBytes(save);
                const string mark = StoryEscapeAttempt.IdPrefix + "tour_mark";
                bool begun = _storyAttempt.Begin(_storyObjective!) && _storyAttempt.Mark(mark);
                _storyScene!.InspectionOverride = true;
                _storyScene.OpenAllDoorsImmediately();
                _storyPlayer!.Teleport(new Vector3(0.0f, 0.0f, 31.2f), 0.0f);
                BeginStoryFight();
                bool disturbed = IsStoryFighting && !InCell();
                RecoverStoryAttempt();
                TourCheck("STORY6 recovering discards the attempt and rebuilds the facility", begun && disturbed && !_storyAttempt.IsActive && !_storyAttempt.Has(mark) && InCell() && !IsStoryFighting && !_storyScene.InspectionOverride
                    && _storyScene.Doors.Values.Where(d => d.Restricted).All(d => _storyScene.GetDoorController(d.Id).State == StationDoorState.Closed)
                    && _storyPopulation.Characters.Select(c => c.Id).Distinct().Count() == _storyPopulation.Characters.Count);
                TourCheck("STORY6 the campaign and its file are untouched by the attempt", Facts() == played && File.ReadAllBytes(save).SequenceEqual(before));
            });
            run("STORY6 damaged save", () =>
            {
                File.Copy(save, save + ".tour", overwrite: true);
                File.WriteAllText(save, "{ \"schema_version\": 1, \"flags\": [");
                Reopen();
                Key(Keys.D2);
                TourCheck("STORY6 a damaged save is explained, not loaded and not changed", !_storyMode && _storyMenu?.Slot.Status == StoryCampaignSlotStatus.Damaged && File.ReadAllText(save).EndsWith('['), _storyMenu?.Message ?? "no menu");
            });
            capture("s6_04_damaged_save");
            run("STORY6 no save", () =>
            {
                File.Delete(save);
                Reopen();
                Key(Keys.D2);
                TourCheck("STORY6 without a save only New is available", !_storyMode && _storyMenu?.Slot.Status == StoryCampaignSlotStatus.Empty && _storyMenu.Index == StoryMenu.NewIndex, _storyMenu?.Message ?? "no menu");
            });
            capture("s6_05_no_save");
            run("STORY6 new campaign", () =>
            {
                File.Copy(save + ".tour", save);
                string old = File.ReadAllText(save);
                string[] Backups() => Directory.GetFiles(Path.GetDirectoryName(save)!, "*.previous-*");
                string[] earlier = Backups(); // from an earlier walkthrough into the same folder
                Reopen();
                Key(Keys.D1);
                Key(Keys.D2);
                string? backup = Backups().Except(earlier).SingleOrDefault();
                TourCheck("STORY6 a confirmed New starts at the first step and keeps the old save", InCell() && _storyObjective!.Step == StoryOpeningStep.TalkToNeighbour && _storyObjective.ToData().Flags.Count == 0 && backup != null && File.ReadAllText(backup) == old, _storyMessage);
            });
            capture("s6_06_new_campaign");
            run("STORY6 back to the played campaign", () =>
            {
                File.Move(save + ".tour", save, overwrite: true);
                Reopen();
                Key(Keys.Enter);
                TourCheck("STORY6 the played campaign continues again afterwards", InCell() && Facts() == played, _storyMessage);
            });
        }

        private (int Passed, int Failed) RunStory6CampaignSmokeTest()
        {
            try
            {
                return new Story6CampaignSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[STORY6 SMOKE] FAIL exception: {ex}");
                return (0, 1);
            }
        }
    }
}
