using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.World;

namespace Shadowrun.Assets.Catalog;

public sealed record ActionsAsset(int KindCount, IReadOnlyList<KindActionsAsset> Kinds);

public sealed record KindActionsAsset(int Kind, IReadOnlyList<ActionAsset> Actions);

public sealed record ActionAsset(
    byte Speed,
    byte FrameCount,
    bool Loop,
    byte Palette,
    sbyte BoxX0,
    sbyte BoxX1,
    sbyte BoxY0,
    sbyte BoxY1,
    byte Height,
    IReadOnlyList<IReadOnlyList<ushort>?> Directions);

public sealed record ActorPicturesAsset(int Count, IReadOnlyList<ActorPictureAsset> Pictures);

public sealed record ActorPictureAsset(
    ushort Id,
    byte Width,
    byte Height,
    int Rows,
    int Columns,
    sbyte? Shadow,
    IReadOnlyList<byte> Cells,
    IReadOnlyList<int> Parts);

public static class ActorGraphicsAssetMaps
{
    public static ActionsAsset ToAsset(IReadOnlyList<KindActions> kinds) =>
        new(
            kinds.Count,
            kinds.Select(kind => new KindActionsAsset(
                kind.Kind,
                kind.Actions.Select(action => new ActionAsset(
                    action.Speed,
                    action.FrameCount,
                    action.Loop,
                    action.Palette,
                    action.BoxX0,
                    action.BoxX1,
                    action.BoxY0,
                    action.BoxY1,
                    action.Height,
                    action.Directions.Select(direction => direction?.Frames).ToArray())).ToArray())).ToArray());

    public static KindActions[] FromAsset(ActionsAsset asset)
    {
        if (asset.KindCount != asset.Kinds.Count)
        {
            throw new InvalidDataException("Action kind count does not match the stored records.");
        }

        return asset.Kinds.Select(kind => new KindActions(
            kind.Kind,
            kind.Actions.Select(action => new ActionRecord(
                action.Speed,
                action.FrameCount,
                action.Loop,
                action.Palette,
                action.BoxX0,
                action.BoxX1,
                action.BoxY0,
                action.BoxY1,
                action.Height,
                action.Directions.Select(frames => frames is null ? null : new ActionDirection(frames)).ToArray())).ToArray())).ToArray();
    }

    public static ActorPicturesAsset ToAsset(IReadOnlyList<ActorPictureRecord> pictures) =>
        new(
            pictures.Count,
            pictures.Select(picture => new ActorPictureAsset(
                picture.Id,
                picture.Width,
                picture.Height,
                picture.Rows,
                picture.Columns,
                picture.Shadow,
                picture.Cells,
                picture.Parts)).ToArray());

    public static ActorPictureRecord[] FromAsset(ActorPicturesAsset asset)
    {
        if (asset.Count != asset.Pictures.Count)
        {
            throw new InvalidDataException("Actor picture count does not match the stored records.");
        }

        return asset.Pictures.Select(picture => new ActorPictureRecord(
            picture.Id,
            picture.Width,
            picture.Height,
            picture.Rows,
            picture.Columns,
            picture.Shadow,
            picture.Cells,
            picture.Parts)).ToArray();
    }
}
