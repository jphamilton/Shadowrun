using Shadowrun.Assets.Catalog;
using Shadowrun.Assets.Loading;
using Shadowrun.Core.Audio;
using Shadowrun.Core.Frontend;

namespace Shadowrun.Assets.Frontend;

public static class FrontendContentLoader
{
    public static FrontendContent Load(GameAssets assets, SoundCatalog sound)
    {
        FrontendAsset frontend = assets.Frontend;
        FrontendMenuTexts text = frontend.MenuTexts;
        IReadOnlyList<ushort> palette = frontend.Lists.Single(list => list.Name == "startMenu")
            .Commands.First(command => command.Palette is not null).Palette!;
        return new FrontendContent(
            new FrontendCopy(
                frontend.IntroLines,
                text.Copyright,
                text.StartNewGame,
                text.StartSavedGame,
                text.Options,
                text.ResumeGame1,
                text.ResumeGame2,
                text.Exit,
                text.Stereophonic,
                text.Monophonic,
                text.ControlTypeA,
                text.ControlTypeB,
                text.OptionsExit,
                text.MusicFull,
                text.MusicEvent,
                text.MusicOff),
            [.. palette.Take(FrontendView.MenuPaletteColours)],
            frontend.Fires,
            sound.Title.Songs.Single(song => song.Id == TitleSongs.Theme),
            sound.Title.Songs.Single(song => song.Id == TitleSongs.Menu));
    }
}
