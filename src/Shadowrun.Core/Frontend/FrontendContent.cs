using Shadowrun.Core.Audio;

namespace Shadowrun.Core.Frontend;

/// <summary>Decoded text, colours, fires, and songs the front end runs on.</summary>
public sealed record FrontendContent(
    FrontendCopy Copy,
    IReadOnlyList<ushort> MenuPalette,
    TitleFireTable Fires,
    Song Theme,
    Song MenuSong);
