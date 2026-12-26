using System;

namespace PraxisHumana.Simulation.Component;

public sealed class AgeDistribution {
	public const int MonthCount = 100 * GameCalendar.MonthsPerYear;

	private readonly int[] _counts = new int[MonthCount];

	private int _newbornIndex;

	public int this[int ageInMonths] {
		get => _counts[GetIndex(ageInMonths)];
		set {
			ArgumentOutOfRangeException.ThrowIfNegative(value);
			_counts[GetIndex(ageInMonths)] = value;
		}
	}

	internal void AdvanceMonth() {
		_newbornIndex = (_newbornIndex + 1) % MonthCount;
		_counts[_newbornIndex] = 0;
	}

	private int GetIndex(int ageInMonths) {
		ArgumentOutOfRangeException.ThrowIfNegative(ageInMonths);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(ageInMonths, MonthCount);
		return (_newbornIndex - ageInMonths + MonthCount) % MonthCount;
	}
}
