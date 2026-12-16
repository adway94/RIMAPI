namespace RIMAPI.Models
{
    public class PawnDto
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Gender { get; set; }
        public int Age { get; set; }
        public float Health { get; set; }
        public float Mood { get; set; }
        public float Hunger { get; set; }
        public PositionDto Position { get; set; }
        /// <summary>The pawn's faction def name, or null for none (wild animals).</summary>
        public string Faction { get; set; }
        public bool IsColonist { get; set; }
        public bool IsAnimal { get; set; }
        /// <summary>Hostile to the player's faction (raiders, manhunters, mechanoids...).</summary>
        public bool IsHostile { get; set; }
        /// <summary>On the ground: incapacitated or crawling.</summary>
        public bool IsDowned { get; set; }
        /// <summary>Drafted by the player: such a colonist does not work, eat nor sleep until let go.</summary>
        public bool IsDrafted { get; set; }
        /// <summary>Only for prisoners of the colony.</summary>
        public PawnPrisonerDto Prisoner { get; set; }
        /// <summary>Only for people down who are not ours: what capturing them would mean.</summary>
        public PawnFallenDto Fallen { get; set; }
    }

    public class PawnFallenDto
    {
        /// <summary>Hours until they die of blood loss, as the health tab says; null when not bleeding to death.</summary>
        public float? BleedOutHours { get; set; }
        /// <summary>The resistance they would get as prisoners is drawn in this range when captured (their kind's).</summary>
        public float? ResistanceMin { get; set; }
        public float? ResistanceMax { get; set; }
    }

    public class PawnPrisonerDto
    {
        public float Resistance { get; set; }
        public float Will { get; set; }
        /// <summary>False for prisoners who will never join (loyal to their faction).</summary>
        public bool Recruitable { get; set; }
        /// <summary>What the wardens do: a PrisonerInteractionModeDef name.</summary>
        public string InteractionMode { get; set; }
    }

    public class PawnDetailedDto
    {
        public float BodySize { get; set; }
        public float Sleep { get; set; }
        public float Comfort { get; set; }
        public float Beauty { get; set; }
        public float Joy { get; set; }
        public float Energy { get; set; }
        public float DrugsDesire { get; set; }
        public float SurroundingBeauty { get; set; }
        public float FreshAir { get; set; }
        public WorkInfoDto WorkInfo { get; set; }
        public PoliciesInfoDto PoliciesInfo { get; set; }
        public MedicalInfoDto MedicalInfo { get; set; }
        public SocialInfoDto SocialInfo { get; set; }
        public MoodDetailsDto MoodDetails { get; set; }
    }

    public class ApiV1PawnDetailedDto
    {
        public PawnDto Colonist { get; set; }
        public float BodySize { get; set; }
        public float Sleep { get; set; }
        public float Comfort { get; set; }
        public float Beauty { get; set; }
        public float Joy { get; set; }
        public float Energy { get; set; }
        public float DrugsDesire { get; set; }
        public float SurroundingBeauty { get; set; }
        public float FreshAir { get; set; }
        public WorkInfoDto ColonistWorkInfo { get; set; }
        public PoliciesInfoDto PoliciesInfo { get; set; }
        public MedicalInfoDto ColonistMedicalInfo { get; set; }
        public SocialInfoDto SocialInfo { get; set; }
        public MoodDetailsDto MoodDetails { get; set; }
    }


    public class PawnDetailedRequestDto
    {
        public PawnDto Pawn { get; set; }
        public PawnDetailedDto Detailes { get; set; }
    }
}
