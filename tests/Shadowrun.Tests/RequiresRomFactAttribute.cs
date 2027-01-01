using Shadowrun.Assets;

namespace Shadowrun.Tests;

public sealed class RequiresRomFactAttribute : FactAttribute
{
    public RequiresRomFactAttribute()
    {
        if (!UsaRom.TryFindPath(out _))
        {
            Skip = "Local USA ROM is not present.";
        }
    }
}
