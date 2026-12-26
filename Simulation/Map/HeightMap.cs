using System;

namespace PraxisHumana.Simulation.Map;

/// <summary>
/// A height map contains one terrain height for the center of each hexagon in a <see cref="Grid"/>.
/// Each height is a number from 0 to 1.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Generate"/> uses value noise to calculate the terrain heights.
/// Value noise gives a random value to each point of a rectangular lattice.
/// Interpolation between four lattice points gives the value at a sample position.
/// </para>
/// <para>
/// The generator can apply an offset to each sample position. This operation is domain warping.
/// The generator uses the same offsets for the base terrain, hills, ridges, and regional roughness.
/// The hexagons stay in their original positions.
/// </para>
/// <para>
/// Regional roughness controls how much height the hills and ridges add to the base terrain.
/// <see cref="ToGrid"/> converts the final heights to integer levels relative to sea level.
/// You can change sea level without a change to the height map.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var map = HeightMap.Generate(512, 512, seed: 17);
/// double height = map[20, 15];
/// Grid grid = map.ToGrid(seaLevel: 0.60, step: 0.06);
/// int level = grid[20, 15].Elevation;
/// </code>
/// </example>
public sealed class HeightMap {
	private readonly double[,] _heights;

	public int Width => _heights.GetLength(1);

	public int Height => _heights.GetLength(0);

	/// <summary>The final height of one hexagon before conversion to an integer level.</summary>
	public double this[int x, int y] => _heights[y, x];

	// Each pair specifies one noise layer. Each layer has its own lattice.
	// Scale is the distance between adjacent lattice points.
	// One distance unit is the distance between the centers of two adjacent hexagons.
	// Amplitude is the weight of the layer before normalization.
	// Large scales give the base terrain its general shape. Small scales add local detail.
	private static readonly (double Scale, double Amplitude)[] s_baseLayers = [
		(256, 1.00),
		(128, 0.60),
		(64, 0.35),
		(32, 0.25),
		(16, 0.18),
		(8, 0.12),
		(4, 0.08),
		(2, 0.04),
	];

	// Short distances between lattice points give small groups of hills.
	private static readonly (double Scale, double Amplitude)[] s_hillLayers = [
		(16, 1.00),
		(8, 0.60),
		(4, 0.35),
		(2, 0.25),
	];

	// The ridge field determines the position of each ridge crest.
	private static readonly (double Scale, double Amplitude)[] s_ridgeLayers = [
		(48, 1.00),
		(24, 0.45),
		(12, 0.20),
		(6, 0.08),
	];

	// The hexadecimal mask contains the ASCII codes for REGN.
	private const int RoughnessSeedMask = 0x5245474E;

	// Large scales give adjacent hexagons similar roughness values.
	private static readonly (double Scale, double Amplitude)[] s_roughnessLayers = [
		(128, 1.00),
		(64, 0.50),
		(32, 0.25),
	];

	// These layers control how quickly the offsets change with distance.
	private static readonly (double Scale, double Amplitude)[] s_warpLayers = [
		(64, 1.00),
		(32, 0.45),
		(16, 0.18),
	];

	// X and Y contain the signed offsets for each hexagon.
	// Strength is the maximum absolute offset on each axis. AddNoise uses this limit for the lattice size.
	private sealed record Warp(double[,] X, double[,] Y, double Strength);

	// The centers of three adjacent hexagons form an equilateral triangle. Each side has a length of one unit.
	// The distance between rows is the altitude of this triangle. Its value is sqrt(1 - 0.5²) because the horizontal offset is 0.5 units.
	private static readonly double s_rowSpacing = Math.Sqrt(3) / 2;

	private HeightMap(double[,] heights) {
		_heights = heights;
	}

	/// <summary>Calculates the terrain height at each hexagon before the selection of sea level.</summary>
	/// <param name="width">The number of columns. The minimum is 1.</param>
	/// <param name="height">The number of rows. The minimum is 1.</param>
	/// <param name="seed">The initial value for the base field. The generator also uses this value to calculate the other seeds.</param>
	/// <param name="hillStrength">The maximum height that hills can add. The range is 0 to 1.</param>
	/// <param name="ridgeStrength">The maximum height that ridges can add. The range is 0 to 1.</param>
	/// <param name="warpStrength">
	/// The maximum absolute offset on each axis in distance units.
	/// One unit is the distance between the centers of adjacent hexagons.
	/// Use a finite value of 0 or more. Use 0 to disable domain warping.
	/// </param>
	/// <param name="regionalVariation">
	/// The effect of regional roughness on hills and ridges. The range is 0 to 1.
	/// At 0, all regions use the same strengths. At 1, the local roughness factor has full effect.
	/// </param>
	/// <returns>A new map that contains only the final heights.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A parameter is outside its specified range.</exception>
	/// <remarks>
	/// To reproduce a map, use the same dimensions, seed, parameters, and generator versions.
	/// A change to the dimensions can change the sequence of random values for subsequent layers.
	/// </remarks>
	public static HeightMap Generate(
		int width,
		int height,
		int seed,
		double hillStrength = 0.04,
		double ridgeStrength = 0.10,
		double warpStrength = 24,
		double regionalVariation = 1
	) {
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

		if (!(hillStrength >= 0 && hillStrength <= 1)) {
			throw new ArgumentOutOfRangeException(nameof(hillStrength));
		}

		if (!(ridgeStrength >= 0 && ridgeStrength <= 1)) {
			throw new ArgumentOutOfRangeException(nameof(ridgeStrength));
		}

		if (!double.IsFinite(warpStrength) || warpStrength < 0) {
			throw new ArgumentOutOfRangeException(nameof(warpStrength));
		}

		if (!(regionalVariation >= 0 && regionalVariation <= 1)) {
			throw new ArgumentOutOfRangeException(nameof(regionalVariation));
		}

		var warp = warpStrength > 0 ? GenerateWarp(width, height, seed, warpStrength) : null;

		// The XOR operation applies a different fixed mask to the seed for each additional field.
		// A change to the layers of one field does not change the random sequence of another field.
		var heights = GenerateNoise(width, height, seed, s_baseLayers, warp);
		var hills = GenerateNoise(width, height, seed ^ 0x31B795ED, s_hillLayers, warp);
		var ridges = GenerateNoise(width, height, seed ^ 0x654AB219, s_ridgeLayers, warp);
		var roughness = regionalVariation > 0
			? GenerateNoise(width, height, seed ^ RoughnessSeedMask, s_roughnessLayers, warp)
			: null;

		for (int y = 0; y < height; y++) {
			for (int x = 0; x < width; x++) {
				// The hill profile increases from 0 at a noise value of 0.35 to 1 at 0.85.
				// The divisor 0.50 is the difference between these two limits.
				double hill = Smooth(Math.Clamp((hills[y, x] - 0.35) / 0.50, 0, 1));
				// A ridge follows the contour where the noise value is 0.5.
				// The absolute value gives the same ridge profile on each side of the contour.
				double ridge = 1 - Math.Abs(2 * ridges[y, x] - 1);
				double factor = 1;
				if (roughness != null) {
					// The local factor increases from 0 at 0.3 to 1 at 0.7.
					// Regional variation sets the weight of this factor in the linear interpolation.
					// For example, a weight of 0.5 gives a final factor from 0.5 to 1.
					double local = Smooth(Math.Clamp((roughness[y, x] - 0.3) / 0.4, 0, 1));
					factor = double.Lerp(1, local, regionalVariation);
				}

				double hillHeight = hillStrength * hill;
				// The tenth power reduces the height on both sides of the crest.
				// The profile value at the crest stays at 1.
				double ridgeHeight = ridgeStrength * Math.Pow(ridge, 10);
				// The factor affects only the two additions. The final height cannot exceed 1.
				heights[y, x] = Math.Min(1, heights[y, x] + factor * hillHeight + factor * ridgeHeight);
			}
		}

		return new HeightMap(heights);
	}

	/// <summary>Converts each height to an integer level relative to sea level.</summary>
	/// <param name="seaLevel">
	/// The height of the sea surface. The range is 0 to 1.
	/// A hexagon at or below this height is sea.
	/// </param>
	/// <param name="step">
	/// The height interval for one level in the same units as sea level.
	/// The minimum is 1 divided by <see cref="int.MaxValue"/>. The maximum is 1.
	/// </param>
	/// <returns>A new grid with the same dimensions as the height map.</returns>
	/// <exception cref="ArgumentOutOfRangeException">Sea level or step is outside its specified range.</exception>
	/// <remarks>
	/// The sign of the height difference gives the sign of the level.
	/// Only a height equal to sea level gives level 0.
	/// For example, a height of 0.67 and a sea level of 0.60 give a difference of 0.07.
	/// A step of 0.06 gives level 2 for this difference.
	/// </remarks>
	public Grid ToGrid(double seaLevel, double step = 0.06) {
		if (!(seaLevel >= 0 && seaLevel <= 1)) {
			throw new ArgumentOutOfRangeException(nameof(seaLevel));
		}

		if (!(step > 0 && step <= 1 && 1 / step <= int.MaxValue)) {
			throw new ArgumentOutOfRangeException(nameof(step));
		}

		var grid = new Grid(Width, Height);

		for (int y = 0; y < Height; y++) {
			for (int x = 0; x < Width; x++) {
				double delta = this[x, y] - seaLevel;
				// Each partial interval counts as one full level on either side of sea level.
				int level = Math.Sign(delta) * (int) Math.Ceiling(Math.Abs(delta) / step);
				grid[x, y] = new Tile(level);
			}
		}

		return grid;
	}

	/// <summary>Calculates one horizontal offset and one vertical offset for each hexagon.</summary>
	/// <remarks>
	/// The two noise fields use different seeds. Neither field uses domain warping.
	/// All terrain layers use the same pair of offsets for a given hexagon.
	/// </remarks>
	private static Warp GenerateWarp(int width, int height, int seed, double strength) {
		var seeds = new Random(seed);
		var dx = GenerateNoise(width, height, seeds.Next(), s_warpLayers);
		var dy = GenerateNoise(width, height, seeds.Next(), s_warpLayers);

		// The transformation maps 0 to -strength, 0.5 to zero, and 1 to +strength.
		for (int y = 0; y < height; y++) {
			for (int x = 0; x < width; x++) {
				dx[y, x] = (2 * dx[y, x] - 1) * strength;
				dy[y, x] = (2 * dy[y, x] - 1) * strength;
			}
		}

		return new Warp(dx, dy, strength);
	}

	/// <summary>Calculates one noise field as the weighted mean of its layers.</summary>
	/// <remarks>
	/// Each layer has a positive scale and a positive amplitude.
	/// The amplitude sum is the theoretical maximum of the weighted sum.
	/// Normalization uses this maximum even if all the values in the field are small.
	/// Thus a small part of a continent can retain a small range of heights.
	/// </remarks>
	private static double[,] GenerateNoise(
		int width,
		int height,
		int seed,
		(double Scale, double Amplitude)[] layers,
		Warp? warp = null
	) {
		var values = new double[height, width];
		var random = new Random(seed);
		var border = new Random(seed ^ int.MinValue);
		double totalAmplitude = 0;

		foreach (var (scale, amplitude) in layers) {
			AddNoise(values, random, border, scale, amplitude, warp);
			totalAmplitude += amplitude;
		}

		// The result is in the range from 0 to 1. The minimum can be above 0. The maximum can be below 1.
		for (int y = 0; y < height; y++) {
			for (int x = 0; x < width; x++) {
				values[y, x] /= totalAmplitude;
			}
		}

		return values;
	}

	/// <summary>Adds one layer of value noise to the weighted sum at each hexagon.</summary>
	/// <remarks>
	/// The rectangular lattice contains random values. Each hexagon has one sample position on this lattice.
	/// The four corners of the lattice cell supply the values for bilinear interpolation.
	/// </remarks>
	private static void AddNoise(double[,] values, Random random, Random border, double scale, double amplitude, Warp? warp) {
		int height = values.GetLength(0);
		int width = values.GetLength(1);
		// The first cell has index 0. A cell with index i needs points i and i + 1.
		// The lattice needs at least two more points than the maximum cell index on each axis.
		int rows = (int) ((height - 1) * s_rowSpacing / scale) + 2;
		int columns = (int) (width / scale) + 2;
		// The extra cells on each side permit offsets beyond the map boundary.
		int pad = checked((int) Math.Ceiling((warp?.Strength ?? 0) / scale));
		var samples = new double[checked(rows + 2 * pad), checked(columns + 2 * pad)];

		// A separate generator supplies the extra points outside the original lattice.
		// The random sequence inside the original lattice stays the same for all offset limits.
		for (int j = 0; j < samples.GetLength(0); j++) {
			for (int i = 0; i < samples.GetLength(1); i++) {
				bool inside = j >= pad && j < pad + rows && i >= pad && i < pad + columns;
				samples[j, i] = (inside ? random : border).NextDouble();
			}
		}

		for (int y = 0; y < height; y++) {
			for (int x = 0; x < width; x++) {
				// Each odd row starts half a unit to the right of an even row.
				// Apply the offsets in distance units before conversion to lattice coordinates.
				double u = x + (y & 1) * 0.5;
				double v = y * s_rowSpacing;
				if (warp != null) {
					u += warp.X[y, x];
					v += warp.Y[y, x];
				}

				// The original lattice starts at index pad on each axis of the larger array.
				// The integer parts of the new coordinates identify the upper left corner of the cell.
				u = u / scale + pad;
				v = v / scale + pad;
				int i = (int) u;
				int j = (int) v;
				// The fractional parts give the position inside the cell.
				// Smooth converts each fraction to an interpolation weight.
				double tx = Smooth(u - i);
				double ty = Smooth(v - j);
				// First interpolate along the upper and lower edges.
				// Then interpolate between these two results and apply the amplitude.
				double top = double.Lerp(samples[j, i], samples[j, i + 1], tx);
				double bottom = double.Lerp(samples[j + 1, i], samples[j + 1, i + 1], tx);
				values[y, x] += amplitude * double.Lerp(top, bottom, ty);
			}
		}
	}

	/// <summary>Calculates the cubic smoothstep function for an input from 0 to 1.</summary>
	/// <remarks>The slope is zero at both limits. Adjacent cells thus have the same slope at their common edge.</remarks>
	private static double Smooth(double t) => t * t * (3 - 2 * t);
}
