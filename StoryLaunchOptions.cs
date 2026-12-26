#nullable enable
using System;
using System.Linq;

namespace Roguelancer;

/// <summary>
/// Development command-line options for Story Mode work. None of these are
/// active by default, so normal startup is unchanged.
///
///   --story-detention            start inside Adam's cell (STORY1 facility); F9 re-enters after leaving
///   --story-detention-tour       as above, then run the scripted traversal + screenshot tour and exit
///   --story-third-person         start the facility in the over-shoulder view instead of first person
///   --story-screenshot-dir=PATH  where the tour writes screenshots and its report
///   --story1-smoke               headless STORY1 layout/traversal smoke suite (also part of --all-smoke)
///   --story2-smoke               headless STORY2 character/population smoke suite (also part of --all-smoke)
///   --story-no-adam-standins     show NPCs whose own model is missing as labelled mannequins instead of the Adam stand-in
///   --story-character-preview=DIR  development-only: show a rigged GLB character folder in the common area (F5 cycles clips)
///   --story2-objective-smoke     headless STORY2 opening objective / story save smoke suite (also part of --all-smoke)
///   --story3-smoke               headless STORY3 escape planning / patrol smoke suite (also part of --all-smoke)
///   --story4-smoke               headless STORY4 storage / barter smoke suite (also part of --all-smoke)
///   --story5-smoke               headless STORY5 melee / prison fight smoke suite (also part of --all-smoke)
///   --story6-smoke               headless STORY6 campaign menu / checkpoint smoke suite (also part of --all-smoke)
///   --story-menu                 open the Story Mode menu at startup (F11 opens it from space flight)
///   --story-save-path=PATH       development: use this story save file instead of %LOCALAPPDATA%\Roguelancer\Saves\story_save.json
///   --story-reset-progress       development: set the existing story save aside (renamed, not deleted) and start the opening fresh
/// </summary>
public sealed record StoryLaunchOptions(
    bool EnterDetentionAtStartup,
    bool RunTour,
    bool StartThirdPerson,
    string? ScreenshotDirectory,
    bool RunStory1Smoke,
    bool RunStory2Smoke = false,
    string? CharacterPreviewDirectory = null,
    bool DisableAdamStandIns = false,
    bool RunStory2ObjectiveSmoke = false,
    string? StorySavePath = null,
    bool ResetStoryProgress = false,
    bool RunStory3Smoke = false,
    bool RunStory4Smoke = false,
    bool RunStory5Smoke = false,
    bool RunStory6Smoke = false,
    bool OpenMenuAtStartup = false)
{
    public static readonly StoryLaunchOptions None = new(false, false, false, null, false, false, null);

    /// <summary>F9 re-entry is offered only when the developer entry was requested.</summary>
    public bool DevEntryEnabled => EnterDetentionAtStartup;

    public static StoryLaunchOptions Parse(string[]? args)
    {
        if (args == null || args.Length == 0) return None;
        bool Has(string flag) => args.Any(arg => string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase));
        string? directory = args
            .FirstOrDefault(arg => arg.StartsWith("--story-screenshot-dir=", StringComparison.OrdinalIgnoreCase))
            ?.Substring("--story-screenshot-dir=".Length)
            .Trim('"');
        bool tour = Has("--story-detention-tour");
        string? savePath = args
            .FirstOrDefault(arg => arg.StartsWith("--story-save-path=", StringComparison.OrdinalIgnoreCase))
            ?.Substring("--story-save-path=".Length)
            .Trim('"');
        string? preview = args
            .FirstOrDefault(arg => arg.StartsWith("--story-character-preview=", StringComparison.OrdinalIgnoreCase))
            ?.Substring("--story-character-preview=".Length)
            .Trim('"');
        return new StoryLaunchOptions(
            EnterDetentionAtStartup: tour || Has("--story-detention"),
            RunTour: tour,
            StartThirdPerson: Has("--story-third-person"),
            ScreenshotDirectory: string.IsNullOrWhiteSpace(directory) ? null : directory,
            RunStory1Smoke: Has("--story1-smoke"),
            RunStory2Smoke: Has("--story2-smoke"),
            CharacterPreviewDirectory: string.IsNullOrWhiteSpace(preview) ? null : preview,
            DisableAdamStandIns: Has("--story-no-adam-standins"),
            RunStory2ObjectiveSmoke: Has("--story2-objective-smoke"),
            StorySavePath: string.IsNullOrWhiteSpace(savePath) ? null : savePath,
            ResetStoryProgress: Has("--story-reset-progress"),
            RunStory3Smoke: Has("--story3-smoke"),
            RunStory4Smoke: Has("--story4-smoke"),
            RunStory5Smoke: Has("--story5-smoke"),
            RunStory6Smoke: Has("--story6-smoke"),
            OpenMenuAtStartup: Has("--story-menu"));
    }
}
