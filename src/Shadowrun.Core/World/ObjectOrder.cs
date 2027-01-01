namespace Shadowrun.Core.World;

/// <summary>
/// The order objects are drawn in. It is sorted by at most two passes a frame, so objects that
/// change places quickly can take a few frames to settle.
/// </summary>
public sealed class ObjectOrder
{
    private readonly List<PlacedObject> _objects = [];

    public IReadOnlyList<PlacedObject> BackToFront => _objects;

    /// <summary>Drops removed objects and puts new ones at the front, in the order given.</summary>
    public void Join(IReadOnlyList<PlacedObject> objects)
    {
        var present = new HashSet<PlacedObject>(objects.Where(obj => !obj.Removed));
        _objects.RemoveAll(obj => !present.Contains(obj));
        present.ExceptWith(_objects);
        _objects.AddRange(objects.Where(present.Contains));
    }

    public void Update(IReadOnlyList<PlacedObject> objects, ObjectPictureSource pictures)
    {
        Join(objects);
        for (int i = _objects.Count - 2; i >= 0; i--)
        {
            SortPair(i, pictures);
        }

        if (_objects.Count == 2)
        {
            return;
        }

        for (int i = 1; i < _objects.Count - 1; i++)
        {
            SortPair(i, pictures);
        }
    }

    private void SortPair(int index, ObjectPictureSource pictures)
    {
        PlacedObject back = _objects[index];
        PlacedObject front = _objects[index + 1];
        int backDepth = back.Diagonal;
        int frontDepth = front.Diagonal;
        if (pictures(front) is { OrderSide: not 0 } frontPicture)
        {
            frontDepth += FrontOffset(frontPicture, front, back);
        }
        else if (pictures(back) is { OrderSide: not 0 } backPicture)
        {
            backDepth += BackOffset(backPicture, back, front);
        }

        if (backDepth < frontDepth)
        {
            (_objects[index], _objects[index + 1]) = (front, back);
        }
    }

    private static int BackOffset(ObjectPicture picture, PlacedObject back, PlacedObject front)
    {
        bool applies = picture.OrderSide switch
        {
            1 => front.FineY <= back.FineY,
            2 => front.FineX <= back.FineX,
            3 => front.FineX > back.FineX,
            4 => front.FineY > back.FineY,
            _ => false
        };
        return applies ? picture.OrderOffset * 4 : 0;
    }

    private static int FrontOffset(ObjectPicture picture, PlacedObject front, PlacedObject back)
    {
        bool applies = picture.OrderSide switch
        {
            1 => back.FineY < front.FineY,
            2 => back.FineX < front.FineX,
            3 => back.FineX >= front.FineX,
            4 => back.FineY >= front.FineY,
            _ => false
        };
        return applies ? picture.OrderOffset * 4 : 0;
    }
}
