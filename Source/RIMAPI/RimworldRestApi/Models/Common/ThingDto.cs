using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RIMAPI.Models
{
    public class ThingDto
    {
        public int ThingId { get; set; }
        public string DefName { get; set; }
        public string Label { get; set; }
        public List<string> Categories { get; set; }
        public PositionDto Position { get; set; }
        public int Rotation { get; set; }
        public PositionDto Size { get; set; }
        public int StackCount { get; set; }
        public double MarketValue { get; set; }
        public bool IsForbidden { get; set; }
        public int Quality { get; set; }
        public string StuffDefName { get; set; }
        public int HitPoints { get; set; }
        public int MaxHitPoints { get; set; }
        public string Description { get; set; }
        /// <summary>Whether a roof is over it. Null when it is not on a map.</summary>
        public bool? Roofed { get; set; }
        /// <summary>Hit points it loses a day where it lies, as the game counts it (rain, no roof, outdoors).</summary>
        public float DeteriorationPerDay { get; set; }
        /// <summary>Days until it starts to rot at the temperature where it lies; 0 when rotting. Null when it does not rot.</summary>
        public float? RotDaysLeft { get; set; }

        public static ThingDto ToDto(Thing thing)
        {
            var dto = new ThingDto
            {
                ThingId = thing.thingIDNumber,
                DefName = thing.def.defName,
                Label = thing.Label,
                Categories = thing.def.thingCategories?.Select(c => c.defName).ToList() ?? new List<string>(),
                Position = new PositionDto
                {
                    X = thing.Position.x,
                    Y = thing.Position.y,
                    Z = thing.Position.z,
                },
                StackCount = thing.stackCount,
                MarketValue = thing.MarketValue,
                IsForbidden = thing.IsForbidden(Faction.OfPlayer),
                HitPoints = thing.HitPoints,
                MaxHitPoints = thing.MaxHitPoints,
                Rotation = thing.Rotation.AsInt,

                // Map the new fields
                StuffDefName = thing.Stuff?.defName,
                Description = thing.DescriptionDetailed
            };

            AddCondition(dto, thing);

            // Safely get Quality
            var qualityComp = thing.TryGetComp<CompQuality>();
            if (qualityComp != null)
            {
                dto.Quality = (int)qualityComp.Quality;
            }

            return dto;
        }

        /// <summary>The roof over it, its wear and its rot where it lies, as the game counts them.</summary>
        public static void AddCondition(ThingDto dto, Thing thing)
        {
            if (thing.Spawned)
            {
                dto.Roofed = thing.Position.Roofed(thing.Map);
            }
            dto.DeteriorationPerDay = SteadyEnvironmentEffects.FinalDeteriorationRate(thing);
            var rot = thing.TryGetComp<CompRottable>();
            if (rot != null && rot.Active)
            {
                dto.RotDaysLeft = rot.Stage == RotStage.Fresh ? rot.TicksUntilRotAtCurrentTemp / (float)GenDate.TicksPerDay : 0f;
            }
        }
    }

    public class BedSettingsRequestDto
    {
        public int BuildingId { get; set; }
        /// <summary>Colonist, Prisoner or Slave, as the bed's "for" buttons in the game. Optional.</summary>
        public string OwnerType { get; set; }
        /// <summary>Medical bed or not. Optional.</summary>
        public bool? Medical { get; set; }
    }

    public class SetForbiddenRequestDto
    {
        public List<int> ThingIds { get; set; }
        public int MapId { get; set; }
        public bool Forbidden { get; set; }
    }

    public class ThingSourcesDto
    {
        public string DefName { get; set; }
        public string Label { get; set; }
        public List<string> ThingCategories { get; set; }

        // -- Acquisition Flags --
        public bool CanCraft { get; set; }
        public bool CanTrade { get; set; }
        public bool CanHarvest { get; set; } // Plants
        public bool CanMine { get; set; }    // Ores
        public bool CanButcher { get; set; } // Meat/Leather

        // -- Detailed Sources --
        public List<string> CraftingRecipes { get; set; } // e.g. "Smelt metal from slag"
        public List<string> HarvestedFrom { get; set; }   // e.g. "Oak tree", "Corn plant"
        public List<string> MinedFrom { get; set; }       // e.g. "Compacted machinery"
        public List<string> TradeTags { get; set; }       // e.g. "ExoticMisc", "ResourcesRaw"
    }
}