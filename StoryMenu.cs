#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework.Input;

namespace Roguelancer;

public enum StoryMenuCommand { None, StartNew, Continue, Close }

public sealed record StoryMenuOption(string Label, string Detail, bool Enabled = true);

/// <summary>
/// The Story Mode menu: New, Continue, Back, and the confirmation that protects
/// an existing save. It decides nothing about files; the caller carries out the
/// returned command and reports a problem through <see cref="Message"/>.
/// </summary>
public sealed class StoryMenu
{
    public const int NewIndex = 0, ContinueIndex = 1, BackIndex = 2;
    public const int KeepIndex = 0, ReplaceIndex = 1;

    public StoryMenu(StoryCampaignSlot slot)
    {
        Slot = slot;
        ShowMain();
    }

    public StoryCampaignSlot Slot { get; private set; }
    public bool ConfirmingNew { get; private set; }
    public int Index { get; private set; }
    public string Message { get; set; } = string.Empty;

    public IReadOnlyList<StoryMenuOption> Options => ConfirmingNew
        ? new StoryMenuOption[]
        {
            new("No, keep my campaign", "Go back. Nothing changes."),
            new("Yes, start a new campaign", "The old save is kept as a backup file, but the game will no longer offer it."),
        }
        : new StoryMenuOption[]
        {
            new("New", Slot.HasFile ? "Start again from cell A-3. You will be asked to confirm." : "Adam's story, from his first morning in cell A-3."),
            new("Continue", Slot.CanContinue ? $"{Slot.Checkpoint!.Title}: {Slot.Checkpoint.Summary}" : "Not available.", Slot.CanContinue),
            new("Back", "Return to space flight."),
        };

    /// <summary>Takes a fresh look at the save slot; the file may have changed since the menu opened.</summary>
    public void Refresh(StoryCampaignSlot slot)
    {
        Slot = slot;
        if (!Options[Index].Enabled) ShowMain();
        else if (!ConfirmingNew) Message = slot.Message;
    }

    private void ShowMain()
    {
        ConfirmingNew = false;
        Index = Slot.CanContinue ? ContinueIndex : NewIndex;
        Message = Slot.Message;
    }

    public void Move(int direction)
    {
        int count = Options.Count;
        do Index = (Index + direction + count) % count;
        while (!Options[Index].Enabled);
    }

    public StoryMenuCommand Choose(int index)
    {
        if (index < 0 || index >= Options.Count) return StoryMenuCommand.None;
        if (!Options[index].Enabled) return StoryMenuCommand.None; // Message already says why
        Index = index;
        if (ConfirmingNew)
        {
            if (index == ReplaceIndex) return StoryMenuCommand.StartNew;
            ShowMain();
            return StoryMenuCommand.None;
        }
        switch (index)
        {
            case NewIndex when Slot.HasFile:
                ConfirmingNew = true;
                Index = KeepIndex;
                Message = Slot.CanContinue
                    ? $"You already have a campaign at \"{Slot.Checkpoint!.Title}\". Start over?"
                    : "There is already a campaign file that this game cannot continue. Start over?";
                return StoryMenuCommand.None;
            case NewIndex: return StoryMenuCommand.StartNew;
            case ContinueIndex: return StoryMenuCommand.Continue;
            default: return StoryMenuCommand.Close;
        }
    }

    /// <summary>Same keys as the story replies: digits pick, arrows or W/S and Enter pick the highlighted entry, Esc goes back one step.</summary>
    public StoryMenuCommand HandleInput(Func<Keys, bool> pressed)
    {
        for (int i = 0; i < Options.Count; i++)
            if (pressed(Keys.D1 + i) || pressed(Keys.NumPad1 + i)) return Choose(i);
        if (pressed(Keys.Down) || pressed(Keys.S)) Move(1);
        if (pressed(Keys.Up) || pressed(Keys.W)) Move(-1);
        if (pressed(Keys.Enter)) return Choose(Index);
        if (!pressed(Keys.Escape)) return StoryMenuCommand.None;
        if (!ConfirmingNew) return StoryMenuCommand.Close;
        ShowMain();
        return StoryMenuCommand.None;
    }
}
