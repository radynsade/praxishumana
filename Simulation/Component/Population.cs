using PraxisHumana.Simulation.VO;

namespace PraxisHumana.Simulation.Component;

public struct Population {
	public ReligionId ReligionId {
		get;
	}

	public OwnershipId OwnershipId {
		get;
	}

	public LanguageId LanguageId {
		get;
	}

	public CultureId CultureId {
		get;
	}

	public AgeDistribution Male {
		get;
	}

	public AgeDistribution Female {
		get;
	}

	public Population() : this(default) {
	}

	public Population(ReligionId religionId) : this(religionId, default) {
	}

	public Population(ReligionId religionId, OwnershipId ownershipId)
		: this(religionId, ownershipId, default, default) {
	}

	public Population(ReligionId religionId, OwnershipId ownershipId, LanguageId languageId, CultureId cultureId) {
		ReligionId = religionId;
		OwnershipId = ownershipId;
		LanguageId = languageId;
		CultureId = cultureId;
		Male = new AgeDistribution();
		Female = new AgeDistribution();
	}

	public void AdvanceMonth() {
		Male.AdvanceMonth();
		Female.AdvanceMonth();
	}
}
