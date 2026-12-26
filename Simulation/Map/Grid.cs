using System;

namespace PraxisHumana.Simulation.Map;

/// <summary>Pointy-top hex grid with odd zero-based rows shifted right by half a tile.</summary>
public class Grid {
	private readonly Tile[,] _tiles;

	public int Width => _tiles.GetLength(1);

	public int Height => _tiles.GetLength(0);

	public Grid(int width, int height) {
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
		_tiles = new Tile[height, width];
	}

	public ref Tile this[int x, int y] => ref _tiles[y, x];

	/// <summary>Counts edge crossings without obstacles or wrapping.</summary>
	public int Distance(int x1, int y1, int x2, int y2) {
		ValidateCoordinates(x1, y1);
		ValidateCoordinates(x2, y2);

		// In odd-r, axial q = x - floor(y / 2), r = y and s = -q - r.
		int dq = (x2 - y2 / 2) - (x1 - y1 / 2);
		int dr = y2 - y1;
		return Math.Max(Math.Abs(dq + dr), Math.Max(Math.Abs(dq), Math.Abs(dr)));
	}

	public int Distance((int X, int Y) from, (int X, int Y) to) =>
		Distance(from.X, from.Y, to.X, to.Y);

	private void ValidateCoordinates(int x, int y) {
		ArgumentOutOfRangeException.ThrowIfNegative(x);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
		ArgumentOutOfRangeException.ThrowIfNegative(y);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
	}
}
