using PraxisHumana.Simulation.VO;

namespace PraxisHumana.Simulation.Component;

public readonly struct Population(
	ReligionId religionId,
	OwnershipId ownershipId,
	LanguageId languageId,
	CultureId cultureId
) {
	public ReligionId ReligionId { get; } = religionId;

	public OwnershipId OwnershipId { get; } = ownershipId;

	public LanguageId LanguageId { get; } = languageId;

	public CultureId CultureId { get; } = cultureId;

	public AgeDistribution Male { get; } = new AgeDistribution();

	public AgeDistribution Female { get; } = new AgeDistribution();

	public Population() : this(default) {
	}

	public Population(ReligionId religionId) : this(religionId, default) {
	}

	public Population(ReligionId religionId, OwnershipId ownershipId)
		: this(religionId, ownershipId, default, default) {
	}

	public void AdvanceMonth() {
		Male.AdvanceMonth();
		Female.AdvanceMonth();
	}
}
