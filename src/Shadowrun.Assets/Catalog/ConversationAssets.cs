namespace Shadowrun.Assets.Catalog;

public sealed record ConversationDialogsAsset(
    int DialogCount,
    IReadOnlyList<ConversationDialogAsset> Dialogs);

public sealed record ConversationDialogAsset(
    int Index,
    int PortraitPointer,
    bool MirrorPortrait,
    byte Music,
    IReadOnlyList<ConversationDialogEntryAsset> Entries);

public sealed record ConversationDialogEntryAsset(
    byte Key,
    IReadOnlyList<byte> LearnedKeywords,
    ushort? ScriptId,
    string Text);
