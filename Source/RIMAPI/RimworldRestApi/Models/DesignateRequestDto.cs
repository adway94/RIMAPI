namespace RIMAPI.Models
{
    public class DesignateRequestDto
    {
        public int MapId { get; set; }
        public string Type { get; set; } // "Mine", "Deconstruct", "Harvest", "Hunt", "Tame", "Slaughter", "remove-all"
        public PositionDto PointA { get; set; }
        public PositionDto PointB { get; set; }
    }
}
