using System;

namespace PraxisHumana.Simulation.Component;

public sealed class AgeDistribution {
	public const int MonthCount = 100 * GameCalendar.MonthsPerYear;

	private readonly int[] counts = new int[MonthCount];

	private int newbornIndex;

	public int this[int ageInMonths] {
		get => counts[GetIndex(ageInMonths)];
		set {
			ArgumentOutOfRangeException.ThrowIfNegative(value);
			counts[GetIndex(ageInMonths)] = value;
		}
	}

	internal void AdvanceMonth() {
		// Reuse the oldest cohort's slot for newborns.
		newbornIndex = (newbornIndex + 1) % MonthCount;
		counts[newbornIndex] = 0;
	}

	private int GetIndex(int ageInMonths) {
		ArgumentOutOfRangeException.ThrowIfNegative(ageInMonths);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(ageInMonths, MonthCount);
		return (newbornIndex - ageInMonths + MonthCount) % MonthCount;
	}
}
