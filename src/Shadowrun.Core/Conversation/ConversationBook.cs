namespace Shadowrun.Core.Conversation;

public enum ConversationKey : byte
{
    Greeting = 0xFF,
    Talk = 0xFE,
    Default = 0xFD
}

public sealed record ConversationEntry(
    byte Key,
    IReadOnlyList<byte> LearnedKeywords,
    ushort? ScriptId,
    string Text);

public sealed record ConversationDialog(
    int Index,
    IReadOnlyList<ConversationEntry> Entries,
    byte Music = 0,
    bool MirrorPortrait = false);

public sealed class ConversationBook
{
    private readonly ConversationDialog[] _dialogs;

    public ConversationBook(IReadOnlyList<ConversationDialog> dialogs)
    {
        _dialogs = [.. dialogs];
    }

    public ConversationDialog this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_dialogs.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "Dialog index is outside the conversation table.");
            }

            return _dialogs[index];
        }
    }

    public ConversationEntry? Find(int dialogIndex, byte key)
    {
        ConversationDialog dialog = this[dialogIndex];
        foreach (ConversationEntry entry in dialog.Entries)
        {
            if (entry.Key == key)
            {
                return entry;
            }
        }

        return key == (byte)ConversationKey.Default ? null : Find(dialogIndex, (byte)ConversationKey.Default);
    }
}
