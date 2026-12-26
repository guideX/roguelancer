#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Roguelancer {
    /// <summary>
    /// STORY5 integration: connects the reusable on-foot melee system
    /// (<see cref="MeleeEncounter"/>, <see cref="DefeatRecovery"/>) to Adam, the
    /// facility camera, the story progress (<see cref="StoryBrawl"/>) and the HUD.
    /// Combat controls exist only while a fight is running.
    /// </summary>
    public partial class RoguelancerGame {
        private const float FightFollowDistance = 3.7f;
        private const float FightShoulderOffset = 1.2f;
        /// <summary>Two prisoners share the Adam stand-in, so the hostile one gets his own colouring.</summary>
        private static readonly Color DrayTint = new(165, 185, 110);

        private StoryBrawl? _storyBrawl;
        private MeleeEncounter? _storyFight;
        private MeleeClipLibrary? _storyMeleeClips;
        private MeleeAnimator? _storyAdamMelee;
        private readonly DefeatRecovery _storyRecovery = new();
        private bool? _storyViewBeforeFight;
        private string _storyFightCall = string.Empty;
        private Color _storyFightCallColor;
        private float _storyFightCallRemaining;
        /// <summary>Everything that happened in the current or last fight (HUD and walkthrough evidence).</summary>
        private readonly List<MeleeEvent> _storyFightLog = new();

        private bool IsStoryFighting => _storyFight?.IsFighting == true;

        /// <summary>A fresh visit: a new opponent body, nobody hurt, no fight.</summary>
        private void PrepareStoryFight()
        {
            ClearStoryFight();
            if (_storyScene == null || _storyPlayer == null || _storyPopulation.Find(StoryBrawlIds.DrayNpcId) is not { } dray) return;
            if (_storyMeleeClips == null)
            {
                _storyMeleeClips = new MeleeClipLibrary(StoryCharacterCatalog.DefaultRoots());
                int adamClips = _storyMeleeClips.For(_storyPlayer.HasCharacterModel ? _storyPlayer.Assets : null).Count;
                Console.WriteLine($"[STORY5] Combat animations for Adam: {adamClips}/{Enum.GetValues<MeleeAnimation>().Length}{(adamClips == 0 ? " (fights work, without combat animation)" : string.Empty)}");
                foreach (string problem in _storyMeleeClips.Problems) Console.WriteLine($"[STORY5]   {problem}");
            }
            dray.Tint = DrayTint;
            DetentionFacilityScene scene = _storyScene;
            _storyAdamMelee = new MeleeAnimator(_storyPlayer.HasCharacterModel ? _storyPlayer.Animation : null, _storyMeleeClips.For(_storyPlayer.HasCharacterModel ? _storyPlayer.Assets : null));
            _storyFight = new MeleeEncounter(StoryBrawlIds.AdamFighterId, dray, scene, StoryBrawl.Settings(dray.Placement),
                new MeleeBrain(_storyTour != null ? new Random(5) : new Random(), StoryBrawl.DrayTemper),
                scene.Geometry.IsSegmentClear, scene.MoveCharacterObstacle, _storyMeleeClips.For(dray.Asset), opponentProfile: StoryBrawl.DrayProfile);
        }

        /// <summary>A running <see cref="DefeatRecovery"/> is left alone: it may be what is resetting the visit.</summary>
        private void ClearStoryFight()
        {
            _storyAdamMelee?.Stop();
            _storyAdamMelee = null;
            _storyFight = null;
            _storyFightLog.Clear();
            _storyFightCallRemaining = 0.0f;
            if (_storyPlayer != null) _storyPlayer.SpeedScale = 1.0f;
            RestoreStoryView();
        }

        private void BeginStoryFight()
        {
            if (_storyFight?.Begin() != true || _storyPlayer == null || _storyCamera == null) return;
            _storyWatch.Stop();
            _storyFightLog.Clear();
            _storyViewBeforeFight ??= _storyCamera.FirstPerson;
            _storyCamera.FollowDistance = FightFollowDistance;
            _storyCamera.ShoulderOffset = FightShoulderOffset;
            _storyCamera.FirstPerson = false;
            _storyCamera.SetOrientation(MeleeFighter.YawTo(_storyPlayer.Position, _storyFight.Opponent.Position, _storyCamera.YawDegrees), -12.0f);
            Console.WriteLine($"[STORY5] Fight with Dray begins at {FormatVector(_storyPlayer.Position)}");
        }

        private void RestoreStoryView()
        {
            if (_storyViewBeforeFight is not { } firstPerson || _storyCamera == null) return;
            _storyViewBeforeFight = null;
            _storyCamera.FollowDistance = CharacterCamera.PreferredDistance;
            _storyCamera.ShoulderOffset = 0.0f;
            _storyCamera.FirstPerson = firstPerson;
            _storyCamera.SetOrientation(_storyCamera.YawDegrees, firstPerson ? 0.0f : -12.0f);
        }

        private MeleeInput ReadStoryFightInput(KeyboardState keyboard, MouseState mouse) =>
            IsStoryFighting && IsActive ? MeleePlayerControl.ReadInput(keyboard, _prevKeys, mouse, _prevMouseState) : default;

        /// <summary>Moves Adam for one frame. During a fight only steps are possible, and none while striking, reeling or down.</summary>
        private void MoveStoryPlayer(float dt, KeyboardState keyboard)
        {
            PlayerCharacter player = _storyPlayer!;
            player.SpeedScale = 1.0f;
            if (_storyRecovery.IsActive) keyboard = new KeyboardState();
            else if (IsStoryFighting)
            {
                player.SpeedScale = MeleePlayerControl.PaceScale * _storyFight!.Player.MovementScale;
                keyboard = MeleePlayerControl.FilterMovement(keyboard, _storyFight.Player);
            }
            player.Update(keyboard, _storyCamera!, dt, _performanceDiagnostics);
            if (IsStoryFighting && !_storyRecovery.IsActive && _storyFight!.Player.CanTurn)
                player.FaceToward(MeleePlayerControl.FacingYaw(player.Position, _storyCamera!.YawDegrees, _storyFight.Opponent), MeleePlayerControl.TurnDegreesPerSecond * dt);
        }

        /// <summary>The fight, its outcome and the recovery, after Adam has moved.</summary>
        private void UpdateStoryFight(float dt, MeleeInput input)
        {
            _storyFightCallRemaining = MathF.Max(0.0f, _storyFightCallRemaining - dt);
            if (_storyFight is not { } fight || _storyPlayer is not { } player) return;
            MeleeEncounterPhase before = fight.Phase;
            bool wasFighting = fight.IsFighting;
            IReadOnlyList<MeleeEvent> events = fight.Update(dt, player.Position, player.YawDegrees, input);
            if (before != MeleeEncounterPhase.Idle)
            {
                _storyFightLog.AddRange(events);
                foreach (MeleeEvent e in events) ShowStoryFightEvent(e);
                player.Displace(fight.Player.TakePush(dt));
            }

            if (wasFighting && !fight.IsFighting)
            {
                if (fight.Phase == MeleeEncounterPhase.Won) FinishStoryFight(won: true);
                else if (fight.Phase == MeleeEncounterPhase.Lost) FinishStoryFight(won: false);
                else if (fight.WasCalledOff)
                {
                    SayStory("You back off, and Dray lets you go. For now.");
                    RestoreStoryView();
                }
            }
            else if (before == MeleeEncounterPhase.Won && fight.Phase == MeleeEncounterPhase.Idle)
            {
                RestoreStoryView();
                if (_storyPrompt == null && Vector3.Distance(player.Position, fight.Opponent.Position) < 10.0f) SayStory(_storyBrawl!.DrayGetsUpLine);
            }

            if (fight.IsFighting || fight.Phase == MeleeEncounterPhase.Lost) _storyAdamMelee?.Update(fight.Player, player.RequestedMovement.LengthSquared() > 0.01f);
            else _storyAdamMelee?.Stop();

            if (_storyRecovery.Update(dt)) SayStory(_storyBrawl!.WakeLine);
        }

        private void FinishStoryFight(bool won)
        {
            Console.WriteLine($"[STORY5] Fight over: Adam {(won ? "wins" : "loses")} (Adam {_storyFight!.Player.Health:0}, Dray {_storyFight.Opponent.Health:0})");
            // Recorded and saved at the knockout: closing the game during the fade loses nothing.
            HandleStoryInteractionResult(_storyBrawl!.RecordOutcome(won));
            if (!won) _storyRecovery.Begin(RecoverStoryPlayer, _storyBrawl.DarkText);
        }

        /// <summary>Runs once while the view is black: Adam is back in his cell, healthy, and Dray is back at the screen.</summary>
        private void RecoverStoryPlayer()
        {
            _storyAdamMelee?.Stop();
            _storyFight!.Reset();
            _storyPlayer!.SpeedScale = 1.0f;
            _storyPlayer.ResetToSpawn();
            RestoreStoryView();
            _storyCamera!.SetOrientation(_storyScene!.SpawnYawDegrees, _storyScene.SpawnPitchDegrees);
            _storyMessage = string.Empty;
            _storyMessageRemaining = 0.0f;
            Console.WriteLine($"[STORY5] Adam recovers at {FormatVector(_storyPlayer.Position)}");
        }

        private void ShowStoryFightEvent(MeleeEvent e)
        {
            bool adam = e.FighterId == StoryBrawlIds.AdamFighterId;
            (string Text, Color Color)? call = e.Kind switch
            {
                MeleeEventKind.Blocked => (adam ? "BLOCKED" : "HE BLOCKS", new Color(140, 220, 255)),
                MeleeEventKind.GuardBroken => (adam ? "YOUR GUARD IS BROKEN" : "GUARD BROKEN", new Color(255, 170, 60)),
                MeleeEventKind.Staggered => (adam ? "YOU STAGGER" : "HE STAGGERS - KICK!", new Color(255, 205, 90)),
                MeleeEventKind.KnockedDown => (adam ? "KNOCKED DOWN" : "HE GOES DOWN", new Color(255, 205, 90)),
                _ => null,
            };
            if (call is not { } shown) return;
            _storyFightCall = shown.Text;
            _storyFightCallColor = shown.Color;
            _storyFightCallRemaining = 1.1f;
        }

        // ------------------------------------------------------------ HUD

        private void DrawStoryFightHud(int width, int height)
        {
            if (_font == null || _pixel == null || _storyFight is not { } fight || _storyCamera == null) return;
            if (!fight.IsFighting && fight.Phase is not (MeleeEncounterPhase.Won or MeleeEncounterPhase.Lost)) return;
            const int barWidth = 300, barHeight = 16;
            int top = 150;
            void Text(string text, float x, float y, Color color, float scale) => _spriteBatch.DrawString(_font, text, new Vector2(x, y), color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            void Centered(string text, float y, Color color, float scale)
            {
                Vector2 size = _font.MeasureString(text) * scale;
                _spriteBatch.Draw(_pixel, new Rectangle((int)((width - size.X) * 0.5f) - 10, (int)y - 4, (int)size.X + 20, (int)size.Y + 8), Color.Black * 0.55f);
                Text(text, (width - size.X) * 0.5f, y, color, scale);
            }
            void Bar(string name, MeleeFighter fighter, int x, bool fromRight, Color fill)
            {
                float share = fighter.Health / fighter.Profile.MaxHealth;
                int filled = (int)(barWidth * share);
                _spriteBatch.Draw(_pixel, new Rectangle(x - 3, top - 27, barWidth + 6, barHeight + 32), Color.Black * 0.62f);
                _spriteBatch.Draw(_pixel, new Rectangle(x, top, barWidth, barHeight), new Color(50, 30, 30));
                _spriteBatch.Draw(_pixel, new Rectangle(fromRight ? x + barWidth - filled : x, top, filled, barHeight), fill);
                float labelWidth = _font.MeasureString(name).X * 0.75f;
                Text(name, fromRight ? x + barWidth - labelWidth - 4 : x + 4, top - 24, Color.White, 0.75f);
            }
            Bar("Adam", fight.Player, width / 2 - barWidth - 20, true, new Color(90, 200, 120));
            Bar("Dray", fight.Opponent, width / 2 + 20, false, new Color(220, 90, 70));

            if (fight.Phase == MeleeEncounterPhase.SquaringUp) Centered("GET READY", top + 34, new Color(255, 205, 90), 1.0f);
            else if (fight.Phase == MeleeEncounterPhase.Fighting && fight.Opponent is { State: MeleeState.Windup, Attack: { } attack })
                Centered(attack.BreaksGuard ? "KICK COMING - STEP BACK" : $"{attack.Name.ToUpperInvariant()} COMING - BLOCK OR STEP BACK", top + 34, new Color(255, 120, 90), 0.85f);
            else if (_storyFightCallRemaining > 0.0f) Centered(_storyFightCall, top + 34, _storyFightCallColor, 0.95f);
            if (fight.IsFighting) Centered("LMB / J  punch     F / K  kick     hold RMB / L  block     WASD  move     walk away or R to break off", height - 92, new Color(210, 215, 225), 0.7f);
        }

        /// <summary>Drawn over everything else in the story HUD.</summary>
        private void DrawStoryRecoveryFade(int width, int height)
        {
            if (_font == null || _pixel == null || _storyRecovery.Darkness <= 0.0f) return;
            _spriteBatch.Draw(_pixel, new Rectangle(0, 0, width, height), Color.Black * MathHelper.Clamp(_storyRecovery.Darkness, 0.0f, 1.0f));
            if (_storyRecovery.Phase != DefeatRecoveryPhase.Dark) return;
            float visible = MathHelper.Clamp(MathF.Min(_storyRecovery.PhaseTime, DefeatRecovery.DarkSeconds - _storyRecovery.PhaseTime) * 3.0f, 0.0f, 1.0f);
            Vector2 size = _font.MeasureString(_storyRecovery.DarkText) * 0.95f;
            _spriteBatch.DrawString(_font, _storyRecovery.DarkText, new Vector2((width - size.X) * 0.5f, height * 0.48f), new Color(200, 200, 205) * visible, 0f, Vector2.Zero, 0.95f, SpriteEffects.None, 0f);
        }

        // ------------------------------------------------------------ walkthrough (--story-detention-tour)

        /// <summary>
        /// STORY5 walkthrough, continuing from the completed STORY4: walk away
        /// from Dray, accept, block, lose, recover, reload, talk about it, win
        /// the rematch, reload again. A script presses the buttons; everything
        /// behind them is the production path. It is not a human playtest.
        /// </summary>
        private void BuildBrawlTourActions(
            StoryTourState tour,
            Action<string, Func<StoryTourState, float, bool>> act,
            Action<string, Action> run,
            Action<string, float, float> walk,
            Action<float, float> face,
            Action<string, string> press,
            Action<string> capture)
        {
            StoryBrawl B() => _storyBrawl!;
            MeleeEncounter F() => _storyFight!;
            Vector3 dray = _storyPopulation.Find(StoryBrawlIds.DrayNpcId)!.Position;
            Vector3 kell = _storyPopulation.Find(StoryOpeningIds.NeighbourNpcId)!.Position;
            Vector3 vasko = _storyPopulation.Find(StoryOpeningIds.GossipNpcId)!.Position;
            string savePath = _storyProgressStore!.SavePath;
            string before = string.Empty;
            string Belongings() => string.Join(", ", _storyObjective!.Possessions.Select(p => $"{p.ItemId}@{p.Location}").OrderBy(s => s, StringComparer.Ordinal))
                + " | " + string.Join(", ", _storyObjective.ToData().Flags.Where(f => !f.StartsWith("story5.", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal));
            StoryOpeningObjective OnDisk()
            {
                new StoryProgressStore(savePath).TryLoad(out StoryProgressData? data, out _);
                return StoryOpeningObjective.FromData(data, new List<string>());
            }

            void Reload(string reason)
            {
                ExitStoryMode();
                _storyObjective = null;
                _storyPlanning = null;
                _storyBarter = null;
                _storyBrawl = null;
                _storyProgressStore = null;
                EnterStoryMode(new KeyboardState(), reason);
                tour.ShowPrompt = true;
                _storyCamera!.FirstPerson = true;
            }
            void Key(string label, Keys key) => run($"key {key}: {label}", () =>
            {
                TourCheck($"STORY5 a prompt is open for '{label}'", _storyPrompt != null, _storyPrompt?.Line ?? "no prompt");
                if (_storyPrompt != null) UpdateStoryPromptInput(k => k == key);
            });
            void LeaveCell()
            {
                walk("inside cell door", -3.3f, 13.1f);
                face(-2.5f, 13.1f);
                press(DetentionFacilityScene.AdamCellDoorId, "Adam's cell door");
                act("cell door opens", (_, _) => _storyScene!.GetDoorController(DetentionFacilityScene.AdamCellDoorId).State == StationDoorState.Open);
                walk("corridor outside A-3", -0.9f, 13.1f);
            }
            void ToDray()
            {
                walk("north end of cell block", 0.0f, 22.6f);
                walk("common area centre aisle", 0.0f, 31.2f);
                walk("in front of Dray", -0.8f, 36.7f);
                face(dray.X, dray.Z);
                press(StoryBrawlIds.DrayNpcId, "Dray");
            }
            // One frame of a fight, driven like UpdateStoryMode does it.
            void Drive(StoryTourState t, float dt, StoryFightDriver.Command command)
            {
                t.FightDriven = true;
                t.CaptureDone = false;
                if (IsStoryFighting) _storyCamera!.SetOrientation(MeleeFighter.YawTo(_storyPlayer!.Position, F().Opponent.Position, _storyCamera.YawDegrees), -10.0f);
                MoveStoryPlayer(dt, command.Ahead > 0 ? new KeyboardState(Keys.W) : command.Ahead < 0 ? new KeyboardState(Keys.S) : new KeyboardState());
                UpdateStoryFight(dt, command.Input);
                _storyCamera!.Update(_storyPlayer!.Position, dt, recenterMouse: false, _storyScene!);
            }
            HashSet<string> taken = new(StringComparer.Ordinal);
            void Snap(StoryTourState t, string id, bool now)
            {
                if (!now || t.PendingCapturePath != null || !taken.Add(id)) return;
                t.PendingCapturePath = System.IO.Path.Combine(t.Directory, $"{id}.png");
            }
            bool Happened(MeleeEventKind kind, bool toAdam) => _storyFightLog.Any(e => e.Kind == kind && (e.FighterId == StoryBrawlIds.AdamFighterId) == toAdam);

            run("STORY5 unlocked", () =>
            {
                before = Belongings();
                TourCheck("STORY5 the confrontation opens after STORY4 and points at Dray", B().IsUnlocked && !B().IsComplete && B().TargetId == StoryBrawlIds.DrayNpcId && _storyInteractions.Count(i => i.Id == StoryBrawlIds.DrayNpcId) == 1, B().StepText);
                TourCheck("STORY5 all combat clips are loaded for Adam and Dray (GPU skinned)", _storyMeleeClips!.For(_storyPlayer!.Assets).Count == Enum.GetValues<MeleeAnimation>().Length
                    && _storyMeleeClips.For(_storyPopulation.Find(StoryBrawlIds.DrayNpcId)!.Asset).Count == Enum.GetValues<MeleeAnimation>().Length && _storyPlayer.Renderer.IsGpuSkinningEnabled, string.Join("; ", _storyMeleeClips.Problems));
            });
            LeaveCell();
            ToDray();
            act("Dray turns to Adam", (t, _) => t.ActionTimer > 1.0f);
            run("turn check", () => TourCheck("STORY5 Dray turns to face Adam when spoken to", F().Opponent.AngleTo(_storyPlayer!.Position) < 5.0f));
            capture("s5_01_dray_confrontation");
            Key("walk away", Keys.D2);
            run("walked away", () => TourCheck("STORY5 walking away starts no fight and changes nothing", !IsStoryFighting && !B().IsComplete && Belongings() == before, _storyMessage));
            press(StoryBrawlIds.DrayNpcId, "Dray (again)");
            Key("refuse to pay", Keys.D1);
            run("fight begins", () => TourCheck("STORY5 refusing starts the fight in third person; E does nothing during it", IsStoryFighting && !_storyCamera!.FirstPerson && FindStoryInteractionTarget() == null, _storyMessage));

            // First fight: block, then stop defending and lose.
            act("fight: block, then lose", (t, dt) =>
            {
                t.ActionLimit = 120.0f;
                MeleeEncounter fight = F();
                bool defending = !Happened(MeleeEventKind.Blocked, true);
                StoryFightDriver.Command careful = StoryFightDriver.Careful(fight);
                Drive(t, dt, fight.Phase == MeleeEncounterPhase.Fighting && defending ? careful with { Input = new MeleeInput(false, false, careful.Input.Guard) } : default);
                MeleeFighter him = fight.Opponent, me = fight.Player;
                Snap(t, "s5_02_squaring_up", fight.Phase == MeleeEncounterPhase.SquaringUp && fight.PhaseTime > 0.8f);
                Snap(t, "s5_03_telegraphed_strike", him.State == MeleeState.Windup && him.StateTime > him.Attack!.Windup * 0.75f);
                Snap(t, "s5_04_adam_blocks", Happened(MeleeEventKind.Blocked, true) && me.State == MeleeState.Blocking);
                Snap(t, "s5_05_adam_is_hit", me.State is MeleeState.Hit or MeleeState.Staggered && me.StateTime > 0.10f);
                Snap(t, "s5_06_adam_knocked_out", fight.Phase == MeleeEncounterPhase.Lost && fight.PhaseTime > 1.5f);
                return fight.Phase == MeleeEncounterPhase.Won || taken.Contains("s5_06_adam_knocked_out");
            });
            run("lost check", () =>
            {
                TourCheck("STORY5 a blocked strike cost almost nothing, an open one hurt", _storyFightLog.Where(e => e.Kind == MeleeEventKind.Blocked && e.FighterId == StoryBrawlIds.AdamFighterId).All(e => e.Damage < 3.0f) && _storyFightLog.Any(e => e.Kind == MeleeEventKind.Hit && e.FighterId == StoryBrawlIds.AdamFighterId && e.Damage >= 8.0f));
                TourCheck("STORY5 Adam loses, is only incapacitated, and the result is already saved", F().Phase == MeleeEncounterPhase.Lost && F().Player.State == MeleeState.Incapacitated && B().HasLost && B().IsComplete && OnDisk().HasFlag(StoryBrawlIds.LostFlag), _storyMessage);
            });
            act("recovery", (t, dt) =>
            {
                Drive(t, dt, new StoryFightDriver.Command(1, new MeleeInput(true, true, true))); // buttons do nothing now
                Snap(t, "s5_07_carried_back", _storyRecovery.Phase == DefeatRecoveryPhase.Dark && _storyRecovery.PhaseTime > 0.9f);
                return !_storyRecovery.IsActive;
            });
            run("recovered check", () =>
            {
                TourCheck("STORY5 Adam comes to in cell A-3, in the view he had before, free to move", _storyScene!.AreaAt(_storyPlayer!.Position)?.Id == DetentionFacilityScene.AdamCellAreaId && Vector3.Distance(_storyPlayer.Position, _storyScene.SpawnPosition) < 0.05f
                    && _storyCamera!.FirstPerson && !IsStoryFighting && _storyPlayer.SpeedScale == 1.0f && _storyPlayer.Animation.Action == null, _storyMessage);
                TourCheck("STORY5 possessions, locker and the barter choice are unchanged after the defeat", Belongings() == before, before);
                TourCheck("STORY5 Dray is back at the screen, ready for a rematch", F().OpponentIsAvailable && Vector3.Distance(F().Opponent.Position, dray) < 0.01f);
            });
            capture("s5_08_recovered_in_cell");
            run("reload after the defeat", () =>
            {
                Reload("tour reload after losing");
                TourCheck("STORY5 the loss survives a fresh-session reload with everything else", B().HasLost && !B().HasWon && B().IsComplete && Belongings() == before, B().StepText);
            });

            LeaveCell();
            walk("corridor facing cell B-2", 1.9f, 8.6f);
            face(kell.X, kell.Z);
            press(StoryOpeningIds.NeighbourNpcId, "Kell (about the fight)");
            run("kell check", () => TourCheck("STORY5 Kell acknowledges the defeat", _storyMessage.StartsWith("Kell: Heard Dray put you down", StringComparison.Ordinal), _storyMessage));
            capture("s5_09_kell_after_loss");

            // Rematch, won.
            ToDray();
            act("Dray turns to Adam", (t, _) => t.ActionTimer > 1.0f);
            capture("s5_10_rematch");
            Key("fight again", Keys.D1);
            act("fight: win", (t, dt) =>
            {
                t.ActionLimit = 120.0f;
                MeleeEncounter fight = F();
                Drive(t, dt, fight.Phase == MeleeEncounterPhase.Fighting ? StoryFightDriver.Careful(fight) : default);
                MeleeFighter him = fight.Opponent, me = fight.Player;
                Snap(t, "s5_11_adam_punch_lands", me.State is MeleeState.Active or MeleeState.Recovery && !me.Attack!.BreaksGuard && me.StateTime < 0.08f && him.State == MeleeState.Hit);
                Snap(t, "s5_12_dray_staggers", him.State == MeleeState.Staggered && him.StateTime > 0.25f);
                Snap(t, "s5_13_adam_kick", me.State == MeleeState.Active && me.Attack!.BreaksGuard);
                Snap(t, "s5_14_dray_knocked_down", him.State == MeleeState.KnockedDown && him.StateTime > 0.45f);
                Snap(t, "s5_15_dray_beaten", fight.Phase == MeleeEncounterPhase.Won && fight.PhaseTime > 1.5f);
                return fight.Phase == MeleeEncounterPhase.Lost || taken.Contains("s5_15_dray_beaten");
            });
            run("won check", () =>
            {
                TourCheck("STORY5 Adam wins the rematch; both results are saved", F().Phase == MeleeEncounterPhase.Won && B().HasWon && B().HasLost && OnDisk().HasFlag(StoryBrawlIds.WonFlag), $"Adam {F().Player.Health:0} health; {_storyMessage}");
                TourCheck("STORY5 no single strike did damage twice", _storyFightLog.Count(e => e.Kind is MeleeEventKind.Hit or MeleeEventKind.Blocked) <= _storyFightLog.Count(e => e.Kind == MeleeEventKind.AttackStarted));
            });
            act("Dray gets up", (t, dt) =>
            {
                Drive(t, dt, default);
                Snap(t, "s5_16_dray_gets_up", F().Opponent.State == MeleeState.GettingUp && F().Opponent.StateTime > 0.75f);
                return F().Phase == MeleeEncounterPhase.Idle;
            });
            run("after the win", () => TourCheck("STORY5 Dray gives in, and the ordinary view and movement are back", _storyMessage.StartsWith("Dray:", StringComparison.Ordinal) && _storyCamera!.FirstPerson && _storyPlayer!.Animation.Action == null && FindStoryInteractionTarget()?.Id != StoryBrawlIds.DrayNpcId, _storyMessage));
            walk("common area centre aisle", 0.0f, 31.2f);
            walk("common area entrance", -1.2f, 24.9f);
            walk("west of the tables", -6.9f, 26.2f);
            walk("beside Vasko", -6.9f, 27.3f);
            face(vasko.X, vasko.Z);
            press(StoryOpeningIds.GossipNpcId, "Vasko (about the fight)");
            run("vasko check", () => TourCheck("STORY5 Vasko acknowledges the win", _storyMessage.StartsWith("Vasko: Over before", StringComparison.Ordinal), _storyMessage));
            capture("s5_17_vasko_after_win");
            press(StoryOpeningIds.GossipNpcId, "Vasko (ordinary talk)");
            run("vasko again", () => TourCheck("STORY5 after that Vasko talks as before", !_storyMessage.StartsWith("Vasko: Over before", StringComparison.Ordinal) && _storyMessage.StartsWith("Vasko:", StringComparison.Ordinal), _storyMessage));
            run("end of STORY5", () =>
            {
                TourCheck("STORY5 Dray walked back to his place", F().OpponentIsAvailable && Vector3.Distance(F().Opponent.Position, dray) < 0.6f, FormatVector(F().Opponent.Position));
                string[] opened = _storyScene!.Doors.Values.Where(d => d.Restricted && _storyScene.TryOperateDoor(d.Id, out _)).Select(d => d.Id).ToArray();
                TourCheck("STORY5 every restricted door still refuses Adam", opened.Length == 0 && !_storyScene.InspectionOverride, string.Join(",", opened));
                Reload("tour reload after STORY5");
                TourCheck("STORY5 both results survive a fresh-session reload, possessions unchanged", B().HasWon && B().HasLost && B().IsComplete && Belongings() == before && F().OpponentIsAvailable, B().StepText);
            });
        }

        private (int Passed, int Failed) RunStory5BrawlSmokeTest()
        {
            try
            {
                return new Story5BrawlSmokeTest().Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[STORY5 SMOKE] FAIL exception: {ex}");
                return (0, 1);
            }
        }
    }
}
