namespace RIMAPI.Models
{
    public class ThreatDto
    {
        /// <summary>The points a raid would have now, as the storyteller counts them.</summary>
        public float ThreatPoints { get; set; }
        /// <summary>The map's wealth, which the points grow with, and its parts.</summary>
        public float WealthTotal { get; set; }
        public float WealthItems { get; set; }
        public float WealthBuildings { get; set; }
        public float WealthPawns { get; set; }
        public float WealthFloors { get; set; }
    }
}
