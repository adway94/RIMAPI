using System.Collections.Generic;

namespace RIMAPI.Models
{
    public class ClimateDto
    {
        /// <summary>Today: quadrum, day of quadrum, year, hour, season and the temperature outdoors.</summary>
        public string Quadrum { get; set; }
        public int Day { get; set; }
        public int Year { get; set; }
        public int Hour { get; set; }
        public string Season { get; set; }
        public float OutdoorTemperature { get; set; }
        /// <summary>The twelfth of the year today, as in <see cref="Twelfths"/>.</summary>
        public string Twelfth { get; set; }
        /// <summary>The year in twelfths of five days: average temperature, and whether crops grow.</summary>
        public List<TwelfthClimateDto> Twelfths { get; set; }
    }

    public class TwelfthClimateDto
    {
        public string Twelfth { get; set; }
        public string Quadrum { get; set; }
        /// <summary>The days of the quadrum it covers, e.g. "1-5".</summary>
        public string Days { get; set; }
        public float AverageTemperature { get; set; }
        /// <summary>As the game's growing period: average between the optimal growth temperatures (6 to 42 C).</summary>
        public bool Growing { get; set; }
    }
}
