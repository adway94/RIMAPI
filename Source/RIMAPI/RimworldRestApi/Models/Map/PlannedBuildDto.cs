using System.Collections.Generic;

namespace RIMAPI.Models
{
    public class PlannedBuildDto
    {
        /// <summary>The blueprint's or frame's thing id.</summary>
        public int Id { get; set; }
        /// <summary>What will stand there once built, e.g. Wall or TableStonecutter.</summary>
        public string Builds { get; set; }
        /// <summary>The material it is made of, or null.</summary>
        public string Stuff { get; set; }
        public PositionDto Position { get; set; }
        public int Rotation { get; set; }
        /// <summary>blueprint: nothing delivered yet; frame: building has begun; install: a minified thing to place.</summary>
        public string Stage { get; set; }
        /// <summary>Work left, for a frame.</summary>
        public float WorkLeft { get; set; }
        /// <summary>Materials still to be brought.</summary>
        public List<MaterialNeededDto> MaterialsNeeded { get; set; }
    }

    public class CancelBlueprintsRequestDto
    {
        public int MapId { get; set; }
        /// <summary>The ids of blueprints or frames to cancel, as map/blueprints lists them.</summary>
        public List<int> Ids { get; set; }
    }

    public class CancelBlueprintsResultDto
    {
        public List<int> Cancelled { get; set; }
    }

    public class MaterialNeededDto
    {
        public string DefName { get; set; }
        public int Count { get; set; }
    }
}
