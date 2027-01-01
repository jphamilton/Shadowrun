using Shadowrun.Core.Runners;

namespace Shadowrun.Core.World;

/// <summary>Jake's last steps. Each hired runner walks a fixed number of steps behind him.</summary>
public sealed class PartyFollow
{
    public const int TrailSpacing = 16;

    private const int Kept = ((HiredParty.SlotCount - 1) * TrailSpacing) + 1;

    private readonly List<(int X, int Y, int Z, int Facing)> _trail = [];

    /// <summary>True while the leader has not moved; followers on the trail stand idle.</summary>
    public bool Still { get; private set; }

    /// <summary>Forgets the trail. Runners stay where they are until it is long enough again.</summary>
    public void Reset() => _trail.Clear();

    /// <summary>Counts a frame without a step, whether or not the leader moved.</summary>
    public void Stand() => Still = true;

    public void Record(int fineX, int fineY, int fineZ, int facing)
    {
        if (_trail.Count > 0)
        {
            (int x, int y, int z, _) = _trail[^1];
            if (x == fineX && y == fineY && z == fineZ)
            {
                Still = true;
                return;
            }
        }

        Still = false;
        _trail.Add((fineX, fineY, fineZ, facing));
        if (_trail.Count > Kept)
        {
            _trail.RemoveAt(0);
        }
    }

    public bool TrySample(int partyIndex, out int x, out int y, out int z, out int facing)
    {
        int index = _trail.Count - 1 - (partyIndex * TrailSpacing);
        if (partyIndex <= 0 || index < 0)
        {
            x = 0;
            y = 0;
            z = 0;
            facing = 0;
            return false;
        }

        (x, y, z, facing) = _trail[index];
        return true;
    }
}
