namespace Shadowrun.Core.World;

/// <param name="DarkAfter">Frames the old room is still seen.</param>
/// <param name="SongAfter">Black frames until the old song stops, when another one follows.</param>
/// <param name="ReadyAfter">Black frames until the new room runs, without the time a new song takes.</param>
public readonly record struct RoomLoadTime(int DarkAfter, int SongAfter, int ReadyAfter);

/// <summary>
/// How long the cartridge takes to load each room, in frames, by room header. Measured in the running game:
/// see "Room changes" in docs/behavior.md. Headers 75, 154, and 177 belong to no location.
/// </summary>
public static class RoomLoadTimes
{
    /// <summary>Mostly the time to unpack the tiles of the new room.</summary>
    private static ReadOnlySpan<byte> DarkAfter =>
    [
        59, 87, 68, 17, 54, 29, 17, 22, 12, 64, 38, 35, 56, 10, 10, 11, 10, 15, 12, 14, 12, 12, 9, 8,
        53, 46, 9, 13, 13, 20, 10, 9, 7, 13, 14, 9, 14, 29, 15, 35, 79, 58, 23, 18, 20, 47, 9, 11,
        9, 48, 45, 33, 19, 22, 93, 45, 81, 39, 35, 59, 48, 74, 81, 82, 38, 67, 72, 56, 9, 14, 59, 62,
        42, 41, 20, 0, 72, 33, 30, 24, 30, 33, 15, 19, 58, 25, 15, 14, 17, 16, 24, 34, 36, 20, 35, 26,
        18, 18, 15, 17, 24, 24, 56, 84, 98, 78, 29, 26, 28, 22, 33, 104, 22, 15, 29, 15, 25, 24, 21, 23,
        32, 27, 29, 33, 57, 13, 27, 30, 13, 13, 13, 30, 31, 30, 30, 17, 30, 13, 20, 70, 66, 65, 65, 65,
        76, 38, 62, 30, 12, 88, 10, 10, 50, 22, 0, 13, 13, 13, 11, 11, 7, 13, 13, 13, 9, 35, 22, 41,
        41, 41, 11, 11, 22, 6, 8, 11, 25, 0, 23, 78, 78, 17, 82, 33, 72, 41, 88, 17, 33, 22, 13, 13
    ];

    /// <summary>The song is stopped after the scenery is drawn.</summary>
    private static ReadOnlySpan<byte> SongAfter =>
    [
        50, 60, 50, 26, 28, 37, 23, 30, 16, 76, 27, 34, 70, 13, 12, 12, 13, 21, 17, 22, 18, 19, 21, 13,
        34, 44, 14, 20, 18, 25, 20, 14, 15, 16, 20, 16, 22, 26, 17, 33, 62, 33, 26, 23, 25, 29, 16, 17,
        15, 31, 32, 34, 25, 26, 60, 27, 45, 25, 23, 36, 26, 55, 40, 17, 26, 59, 35, 37, 13, 18, 44, 31,
        38, 20, 23, 0, 25, 30, 33, 26, 30, 31, 17, 24, 39, 28, 15, 14, 18, 17, 20, 30, 31, 24, 29, 29,
        17, 20, 20, 18, 21, 23, 21, 32, 54, 35, 15, 22, 18, 18, 20, 39, 23, 22, 17, 12, 20, 17, 17, 23,
        16, 16, 13, 17, 34, 14, 20, 25, 14, 14, 14, 24, 24, 23, 26, 16, 23, 20, 15, 24, 24, 23, 23, 26,
        20, 36, 38, 37, 14, 27, 16, 10, 44, 30, 0, 13, 13, 13, 19, 15, 13, 13, 13, 14, 17, 33, 25, 22,
        22, 22, 15, 14, 30, 8, 16, 17, 19, 0, 20, 35, 35, 18, 17, 20, 35, 22, 27, 26, 17, 30, 17, 17
    ];

    /// <summary>The scripts and objects come last.</summary>
    private static ReadOnlySpan<byte> ReadyAfter =>
    [
        53, 64, 53, 29, 32, 40, 25, 32, 18, 79, 30, 37, 73, 15, 14, 14, 15, 23, 19, 24, 20, 21, 23, 15,
        36, 47, 16, 22, 20, 29, 22, 16, 17, 19, 23, 18, 24, 30, 20, 35, 66, 37, 30, 26, 28, 33, 18, 19,
        17, 35, 36, 37, 27, 29, 64, 30, 48, 27, 27, 39, 29, 58, 44, 21, 29, 62, 38, 40, 15, 20, 47, 34,
        41, 22, 25, 0, 29, 33, 36, 29, 33, 34, 19, 26, 42, 31, 17, 16, 20, 19, 22, 33, 34, 26, 32, 32,
        19, 22, 22, 20, 23, 25, 24, 35, 58, 38, 18, 25, 22, 21, 24, 42, 26, 24, 19, 14, 23, 19, 19, 26,
        20, 20, 16, 20, 37, 16, 22, 28, 16, 16, 16, 26, 27, 25, 28, 18, 26, 22, 17, 27, 27, 26, 26, 29,
        23, 40, 41, 40, 16, 30, 18, 12, 47, 32, 0, 16, 16, 16, 21, 17, 15, 16, 16, 17, 19, 36, 27, 25,
        25, 25, 17, 16, 32, 10, 18, 19, 21, 0, 22, 38, 38, 20, 21, 24, 38, 25, 30, 29, 20, 32, 19, 19
    ];

    /// <summary>Extra black frames to load a song, by music mode.</summary>
    private static ReadOnlySpan<byte> SongLoad => [0, 6, 12, 9, 8, 11, 10, 8, 2, 3, 2, 2, 18, 1];

    public static RoomLoadTime Of(int header) => new(DarkAfter[header], SongAfter[header], ReadyAfter[header]);

    public static int SongFrames(int? song) =>
        song is int mode && (uint)mode < (uint)SongLoad.Length ? SongLoad[mode] : 0;
}
