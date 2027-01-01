namespace Shadowrun.Core.Combat;

public static class CombatFacing
{
    public static int Toward(int fromX, int fromY, int toX, int toY)
    {
        int dx = toX - fromX;
        int dy = toY - fromY;
        int absX = Math.Abs(dx);
        int absY = Math.Abs(dy);
        if ((absY >> 1) >= absX)
        {
            return dy < 0 ? 4 : 0;
        }

        if ((absX >> 1) >= absY)
        {
            return dx < 0 ? 6 : 2;
        }

        if (dx < 0)
        {
            return dy < 0 ? 5 : 7;
        }

        return dy < 0 ? 3 : 1;
    }
}
