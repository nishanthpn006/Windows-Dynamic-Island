namespace Island.Core.Layout;

public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    /// <summary>Right and bottom edges are exclusive, as in Win32.</summary>
    public bool Contains(int x, int y) => x >= X && x < X + Width && y >= Y && y < Y + Height;

    public PixelRect Offset(int dx, int dy) => this with { X = X + dx, Y = Y + dy };
}
