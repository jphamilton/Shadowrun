using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.World;

namespace Shadowrun.Assets.Catalog;

public sealed record LocationsAsset(
    int EntryCount,
    int HeaderCount,
    IReadOnlyList<LocationEntryAsset> Entries,
    IReadOnlyList<LocationHeaderAsset> Headers);

public sealed record LocationEntryAsset(int Index, int? HeaderIndex, byte Facing, int X, int Y, int Z);

public sealed record LocationHeaderAsset(
    int Index,
    byte Drawing,
    byte Music,
    IReadOnlyList<LocationActorAsset> Actors,
    IReadOnlyList<LocationBoxAsset> Collision,
    IReadOnlyList<LocationScriptAsset> Scripts,
    IReadOnlyList<LocationExitAsset> Exits,
    IReadOnlyList<LocationPointAsset> Points,
    IReadOnlyList<LocationSightAsset> Sight,
    LocationCameraAsset? Camera);

public sealed record LocationActorAsset(int X, int Y, int Flags, int Actor);

public sealed record LocationBoxAsset(int LowX, int LowY, int LowZ, int HighX, int HighY, int HighZ);

public sealed record LocationScriptAsset(LocationBoxAsset Box, int Script);

public sealed record LocationExitAsset(LocationBoxAsset Box, int Destination);

public sealed record LocationPointAsset(int X, int Y, int Z);

public sealed record LocationSightAsset(int X0, int Y0, int Unused, int X1, int Y1, int Height);

public sealed record LocationCameraAsset(int Min0, int Max0, int Min1, int Max1);

public sealed record ObjectTypesAsset(int Count, IReadOnlyList<ObjectTypeAsset> Types);

public sealed record ObjectTypeAsset(
    int Index,
    short Hotspot,
    short HotspotFlipped,
    short DepthBias,
    IReadOnlyList<ObjectPartAsset> Parts,
    IReadOnlyList<ObjectBoxAsset> Boxes);

public sealed record ObjectPartAsset(int Graphic, bool FlipHorizontal, byte Column, byte Row, byte Depth);

public sealed record ObjectBoxAsset(int X, int XSize, int Y, int YSize, int Z, int ZSize);

public sealed record ObjectGraphicsAsset(int Count, IReadOnlyList<ObjectGraphicAsset> Graphics);

public sealed record ObjectGraphicAsset(
    int Index,
    byte Palette,
    bool DepthPerRow,
    int Columns,
    int Rows,
    IReadOnlyList<ObjectGraphicCellAsset> Cells);

public sealed record ObjectGraphicCellAsset(byte Depth, ushort Tile);

public sealed record ActorsAsset(int Count, IReadOnlyList<ActorAsset> Actors);

public sealed record ActorAsset(int Index, byte Flags, int? Record, int Kind, int Script);

public sealed record KindsAsset(int Count, IReadOnlyList<KindAsset> Kinds);

public sealed record KindAsset(
    int Index,
    string? Name,
    ushort Value,
    ushort Flags,
    sbyte BoxX0,
    sbyte BoxX1,
    sbyte BoxY0,
    sbyte BoxY1,
    byte BoxHeight);

public static class WorldAssetMaps
{
    public static LocationsAsset ToAsset(LocationCatalog catalog) =>
        new(
            catalog.Entries.Count,
            catalog.Headers.Count,
            catalog.Entries.Select(entry => new LocationEntryAsset(
                entry.Index,
                entry.HeaderIndex,
                entry.Facing,
                entry.X,
                entry.Y,
                entry.Z)).ToArray(),
            catalog.Headers.Select(ToAsset).ToArray());

    public static LocationCatalog FromAsset(LocationsAsset asset)
    {
        if (asset.EntryCount != asset.Entries.Count || asset.HeaderCount != asset.Headers.Count)
        {
            throw new InvalidDataException("Location counts do not match the stored records.");
        }

        return new LocationCatalog(
            asset.Entries.Select(entry => new LocationEntry(
                entry.Index,
                entry.HeaderIndex,
                entry.Facing,
                entry.X,
                entry.Y,
                entry.Z)).ToArray(),
            asset.Headers.Select(FromAsset).ToArray());
    }

    public static ObjectTypesAsset ToAsset(ObjectTypeRecord[] types) =>
        new(
            types.Length,
            types.Select(type => new ObjectTypeAsset(
                type.Index,
                type.Hotspot,
                type.HotspotFlipped,
                type.DepthBias,
                type.Parts.Select(part => new ObjectPartAsset(
                    part.Graphic,
                    part.FlipHorizontal,
                    part.Column,
                    part.Row,
                    part.Depth)).ToArray(),
                type.Boxes.Select(box => new ObjectBoxAsset(
                    box.X,
                    box.XSize,
                    box.Y,
                    box.YSize,
                    box.Z,
                    box.ZSize)).ToArray())).ToArray());

    public static ObjectTypeRecord[] FromAsset(ObjectTypesAsset asset)
    {
        if (asset.Count != asset.Types.Count)
        {
            throw new InvalidDataException("Object type count does not match the stored types.");
        }

        return asset.Types.Select(type => new ObjectTypeRecord(
            type.Index,
            type.Hotspot,
            type.HotspotFlipped,
            type.DepthBias,
            type.Parts.Select(part => new ObjectPart(
                part.Graphic,
                part.FlipHorizontal,
                part.Column,
                part.Row,
                part.Depth)).ToArray(),
            type.Boxes.Select(box => new ObjectBox(
                box.X,
                box.XSize,
                box.Y,
                box.YSize,
                box.Z,
                box.ZSize)).ToArray())).ToArray();
    }

    public static ObjectGraphicsAsset ToAsset(ObjectGraphicRecord[] graphics) =>
        new(
            graphics.Length,
            graphics.Select(graphic => new ObjectGraphicAsset(
                graphic.Index,
                graphic.Palette,
                graphic.DepthPerRow,
                graphic.Columns,
                graphic.Rows,
                graphic.Cells.Select(cell => new ObjectGraphicCellAsset(cell.Depth, cell.Tile)).ToArray())).ToArray());

    public static ObjectGraphicRecord[] FromAsset(ObjectGraphicsAsset asset)
    {
        if (asset.Count != asset.Graphics.Count)
        {
            throw new InvalidDataException("Object graphic count does not match the stored graphics.");
        }

        return asset.Graphics.Select(graphic => new ObjectGraphicRecord(
            graphic.Index,
            graphic.Palette,
            graphic.DepthPerRow,
            graphic.Columns,
            graphic.Rows,
            graphic.Cells.Select(cell => new ObjectGraphicCell(cell.Depth, cell.Tile)).ToArray())).ToArray();
    }

    public static ActorsAsset ToAsset(ActorRecord[] actors) =>
        new(
            actors.Length,
            actors.Select(actor => new ActorAsset(actor.Index, actor.Flags, actor.Record, actor.Kind, actor.Script)).ToArray());

    public static ActorRecord[] FromAsset(ActorsAsset asset)
    {
        if (asset.Count != asset.Actors.Count)
        {
            throw new InvalidDataException("Actor count does not match the stored records.");
        }

        return asset.Actors.Select(actor => new ActorRecord(
            actor.Index,
            actor.Flags,
            actor.Record,
            actor.Kind,
            actor.Script)).ToArray();
    }

    public static KindsAsset ToAsset(KindRecord[] kinds) =>
        new(
            kinds.Length,
            kinds.Select(kind => new KindAsset(
                kind.Index,
                kind.Name,
                kind.Value,
                kind.Flags,
                kind.BoxX0,
                kind.BoxX1,
                kind.BoxY0,
                kind.BoxY1,
                kind.BoxHeight)).ToArray());

    public static KindRecord[] FromAsset(KindsAsset asset)
    {
        if (asset.Count != asset.Kinds.Count)
        {
            throw new InvalidDataException("Kind count does not match the stored records.");
        }

        return asset.Kinds.Select(kind => new KindRecord(
            kind.Index,
            kind.Name,
            kind.Value,
            kind.Flags,
            kind.BoxX0,
            kind.BoxX1,
            kind.BoxY0,
            kind.BoxY1,
            kind.BoxHeight)).ToArray();
    }

    private static LocationHeaderAsset ToAsset(LocationHeader header) =>
        new(
            header.Index,
            header.Drawing,
            header.Music,
            header.Actors.Select(actor => new LocationActorAsset(actor.X, actor.Y, actor.Flags, actor.Actor)).ToArray(),
            header.Collision.Select(ToAsset).ToArray(),
            header.Scripts.Select(script => new LocationScriptAsset(ToAsset(script.Box), script.Script)).ToArray(),
            header.Exits.Select(exit => new LocationExitAsset(ToAsset(exit.Box), exit.Destination)).ToArray(),
            header.Points.Select(point => new LocationPointAsset(point.X, point.Y, point.Z)).ToArray(),
            header.Sight.Select(sight => new LocationSightAsset(
                sight.X0,
                sight.Y0,
                sight.Unused,
                sight.X1,
                sight.Y1,
                sight.Height)).ToArray(),
            header.Camera is null
                ? null
                : new LocationCameraAsset(header.Camera.Min0, header.Camera.Max0, header.Camera.Min1, header.Camera.Max1));

    private static LocationHeader FromAsset(LocationHeaderAsset header) =>
        new(
            header.Index,
            header.Drawing,
            header.Music,
            header.Actors.Select(actor => new LocationActor(actor.X, actor.Y, actor.Flags, actor.Actor)).ToArray(),
            header.Collision.Select(FromAsset).ToArray(),
            header.Scripts.Select(script => new LocationScript(FromAsset(script.Box), script.Script)).ToArray(),
            header.Exits.Select(exit => new LocationExit(FromAsset(exit.Box), exit.Destination)).ToArray(),
            header.Points.Select(point => new LocationPoint(point.X, point.Y, point.Z)).ToArray(),
            header.Sight.Select(sight => new LocationSight(
                sight.X0,
                sight.Y0,
                sight.Unused,
                sight.X1,
                sight.Y1,
                sight.Height)).ToArray(),
            header.Camera is null
                ? null
                : new LocationCamera(header.Camera.Min0, header.Camera.Max0, header.Camera.Min1, header.Camera.Max1));

    private static LocationBoxAsset ToAsset(LocationBox box) =>
        new(box.LowX, box.LowY, box.LowZ, box.HighX, box.HighY, box.HighZ);

    private static LocationBox FromAsset(LocationBoxAsset box) =>
        new(box.LowX, box.LowY, box.LowZ, box.HighX, box.HighY, box.HighZ);
}
