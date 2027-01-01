using System.Text.Json;
using Shadowrun.Assets;
using Shadowrun.Assets.Frontend;
using Shadowrun.Assets.Graphics;
using Shadowrun.Assets.Loading;
using Shadowrun.Assets.Matrix;

namespace Shadowrun.Tests;

public class MissableAssetsTests
{
    [Fact]
    public void Frontend_Assets_HaveBootTitleIntroAndCredits()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(FrontendRom.Lists.Length, assets.Frontend.Lists.Count);
        Assert.Equal("bootLogo", assets.Frontend.Lists[0].Name);
        Assert.Equal("startMenu", assets.Frontend.Lists[^1].Name);
        Assert.Contains(assets.Frontend.Lists, list => list.Commands.Any(command => command.Opcode == 3));
        Assert.Equal(FrontendRom.IntroLineCount, assets.Frontend.IntroLines.Count);
        Assert.Equal("THE YEAR IS 2050", assets.Frontend.IntroLines[1]);
        Assert.Equal(FrontendRom.CreditsPageCount, assets.Frontend.CreditsPages.Count);
        Assert.Equal(["system programming", "darren bremner", "andrew bailey"], assets.Frontend.CreditsPages[0]);
        Assert.Equal(FrontendRom.IntroMapWords, assets.Frontend.IntroMap.Count);
        Assert.Equal(FrontendRom.CreditsMapWords, assets.Frontend.CreditsMap.Count);
        Assert.All(assets.FrontendStreams, stream => Assert.NotEmpty(stream));
        Assert.Equal(AssetPaths.FrontendRelativePath, assets.Manifest.Files.Frontend);
    }

    [Fact]
    public void Frontend_Menu_HasStartNewGameAndResumeRows()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal("(C) 1993 DATAEAST USA, Inc.", assets.Frontend.MenuTexts.Copyright);
        Assert.Equal("START NEW GAME", assets.Frontend.MenuTexts.StartNewGame);
        Assert.Equal("START SAVED GAME", assets.Frontend.MenuTexts.StartSavedGame);
        Assert.Equal("OPTIONS", assets.Frontend.MenuTexts.Options);
        Assert.Equal("RESUME GAME 1", assets.Frontend.MenuTexts.ResumeGame1);
        Assert.Equal("RESUME GAME 2", assets.Frontend.MenuTexts.ResumeGame2);
        Assert.Equal("STEREOPHONIC", assets.Frontend.MenuTexts.Stereophonic);
        Assert.Equal("B.G. MUSIC FULL", assets.Frontend.MenuTexts.MusicFull);
        Assert.Equal("B.G. MUSIC OFF", assets.Frontend.MenuTexts.MusicOff);
    }

    [Fact]
    public void PaletteCycles_Assets_HaveSixUsaRecords()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(PaletteCycleRom.Count, assets.PaletteCycles.Cycles.Count);
        Assert.Equal(0x20, assets.PaletteCycles.Cycles[0].Palette);
        Assert.Equal(0x3C, assets.PaletteCycles.Cycles[5].Palette);
        Assert.Equal(3, assets.PaletteCycles.Cycles[0].Steps);
        Assert.Equal(16, assets.PaletteCycles.Cycles[5].Steps);
        Assert.Equal(
            2 * (assets.PaletteCycles.Cycles[5].Steps - 1) + assets.PaletteCycles.Cycles[5].Length,
            assets.PaletteCycles.Cycles[5].Colors.Count);
        Assert.Equal(AssetPaths.PaletteCyclesRelativePath, assets.Manifest.Files.PaletteCycles);
    }

    [Fact]
    public void Matrix_Assets_HaveCharacterAndFarMaps()
    {
        GameAssets assets = GameAssets.Load();

        Assert.Equal(MatrixRom.CharacterMapWords, assets.Matrix.CharacterMap.Length);
        Assert.Equal(MatrixRom.FarMapWords, assets.Matrix.FarMap.Length);
        Assert.Contains(assets.Matrix.Scene.Commands, command => command.Opcode == 3);
        Assert.NotEmpty(assets.MatrixSceneStreams);
        Assert.Equal(AssetPaths.MatrixSceneRelativePath, assets.Manifest.Files.MatrixScene);
    }

    [RequiresRomFact]
    public void MissableAssets_UsaRom_MatchesPointerTableLeaves()
    {
        byte[] rom = UsaRom.LoadLocal();
        FrontendCatalogRecord frontend = FrontendRom.Read(rom);
        PaletteCycleRecord[] cycles = PaletteCycleRom.ReadAll(rom);
        MatrixCatalogRecord matrix = MatrixRom.Read(rom);
        GameAssets assets = GameAssets.Load();

        Assert.Equal(frontend.IntroLines, assets.Frontend.IntroLines);
        Assert.Equal(frontend.MenuTexts, assets.Frontend.MenuTexts);
        Assert.Equal(frontend.CreditsPages.Count, assets.Frontend.CreditsPages.Count);
        Assert.Equal(cycles.Length, assets.PaletteCycles.Count);
        Assert.Equal(matrix.CharacterMap.Length, assets.Matrix.CharacterMap.Length);
        Assert.Equal(matrix.FarMap[0], (ushort)assets.Matrix.FarMap[0]);
        Assert.Equal(frontend.Streams.Count, assets.FrontendStreams.Count);
        Assert.All(frontend.Streams.Zip(assets.FrontendStreams), pair => Assert.Equal(pair.First.Data, pair.Second));
        Assert.Equal(JsonSerializer.Serialize(frontend.Fires), JsonSerializer.Serialize(assets.Frontend.Fires));
        Assert.Equal(JsonSerializer.Serialize(frontend.Pictures), JsonSerializer.Serialize(assets.Frontend.Pictures));
        Assert.Equal(matrix.SceneStreams.Count, assets.MatrixSceneStreams.Count);
    }
}
