using Shadowrun.Assets;
using Shadowrun.Assets.Extract;

string romPath = args.Length > 0 ? args[0] : UsaRom.FindPath();
string assetsDirectory = args.Length > 1 ? args[1] : AssetPaths.RepositoryAssetsDirectory();
AssetExtractor.WriteAssets(romPath, assetsDirectory);
Console.WriteLine($"Wrote decoded assets to {assetsDirectory}");
