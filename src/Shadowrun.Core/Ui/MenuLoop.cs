namespace Shadowrun.Core.Ui;

public enum MenuStep
{
    None,
    Confirm,
    Cancel
}

/// <summary>The cursor every in-game menu shares. It stops at both ends and repeats while Up or Down is held.</summary>
public sealed class MenuLoop
{
    public const int RepeatFrames = 20;
    public const int ActionPageRows = 8;
    private const ushort HeldUp = 0x0800;
    private const ushort HeldDown = 0x0400;

    private int _heldFrames;

    public int Selection { get; private set; }

    /// <summary>A menu that opens starts counting held frames afresh.</summary>
    public void Restart() => _heldFrames = 0;

    /// <param name="shortcuts">
    /// The button that chooses each row at once: -1 for L, 1 for R, 0 for none. Without a list, L and R turn pages.
    /// </param>
    public MenuStep Step(
        SessionInput input,
        int selection,
        int rows,
        int pageRows,
        IReadOnlyList<int>? shortcuts = null)
    {
        Selection = selection;
        int move = input.MenuDelta;
        if ((input.HeldPad & (HeldUp | HeldDown)) == 0)
        {
            _heldFrames = 0;
        }
        else if (++_heldFrames == RepeatFrames)
        {
            _heldFrames--;
            move = (input.HeldPad & HeldDown) != 0 ? 1 : -1;
        }

        if (input.Cancel)
        {
            _heldFrames = 0;
            return MenuStep.Cancel;
        }

        if (input.Confirm)
        {
            _heldFrames = 0;
            return MenuStep.Confirm;
        }

        if (move != 0)
        {
            Selection = Math.Clamp(selection + move, 0, Math.Max(0, rows - 1));
        }
        else if (shortcuts is null && input.PageDelta != 0)
        {
            int page = WindowLayout.PageStart(selection, pageRows) + input.PageDelta * pageRows;
            if (page >= 0 && page < rows)
            {
                Selection = page;
            }
        }

        if (shortcuts is null || input.PageDelta == 0)
        {
            return MenuStep.None;
        }

        for (int row = 0; row < shortcuts.Count; row++)
        {
            if (shortcuts[row] == input.PageDelta)
            {
                Selection = row;
                _heldFrames = 0;
                return MenuStep.Confirm;
            }
        }

        return MenuStep.None;
    }
}
