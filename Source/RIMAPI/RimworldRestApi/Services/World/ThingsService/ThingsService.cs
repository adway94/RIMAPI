
using System;
using System.Collections.Generic;
using System.Linq;
using RIMAPI.Core;
using RIMAPI.Models;
using RimWorld;
using Verse;

namespace RIMAPI.Services
{
    class ThingsService : IThingsService
    {
        public ApiResult<ItemRecipesDto> GetItemRecipes(string defName)
        {
            try
            {
                // 1. Find the Item Definition
                ThingDef itemDef = DefDatabase<ThingDef>.GetNamed(defName, false);
                if (itemDef == null)
                {
                    return ApiResult<ItemRecipesDto>.NotFound($"Item with DefName '{defName}' not found.");
                }

                var result = new ItemRecipesDto
                {
                    ItemDefName = itemDef.defName,
                    ItemLabel = itemDef.label,
                    Recipes = new List<ThingRecipeDto>()
                };

                // 2. Find relevant recipes
                var relevantRecipes = DefDatabase<RecipeDef>.AllDefsListForReading
                    .Where(r => r.products != null && r.products.Any(p => p.thingDef == itemDef));

                // 3. Pre-calculate the reverse lookup for "Produced At"
                // Many recipes (like Meals) are assigned TO benches, not the other way around.
                // We scan all buildings once to find which ones can produce which recipes.
                var recipeProducers = new Dictionary<RecipeDef, List<ThingDef>>();

                foreach (var building in DefDatabase<ThingDef>.AllDefsListForReading)
                {
                    if (building.AllRecipes != null)
                    {
                        foreach (var recipe in building.AllRecipes)
                        {
                            if (!recipeProducers.ContainsKey(recipe))
                                recipeProducers[recipe] = new List<ThingDef>();

                            if (!recipeProducers[recipe].Contains(building))
                                recipeProducers[recipe].Add(building);
                        }
                    }
                }

                foreach (var recipe in relevantRecipes)
                {
                    // FIX 1: Use WorkAmountTotal(null) to handle the "-1" case correctly
                    float realWorkAmount = recipe.WorkAmountTotal(null);

                    var recipeDto = new ThingRecipeDto
                    {
                        RecipeDefName = recipe.defName,
                        Label = recipe.label,
                        JobString = recipe.jobString,
                        WorkAmount = realWorkAmount,
                        WorkTimeSeconds = realWorkAmount / 60f,
                        ResearchPrerequisite = recipe.researchPrerequisite?.defName,
                        Ingredients = new List<RecipeIngredientDto>(),
                        ProducedAt = new List<RecipeProducerDto>(),
                        SkillRequirements = new List<RecipeSkillDto>()
                    };

                    // Ingredients Processing
                    foreach (var ing in recipe.ingredients)
                    {
                        var ingDto = new RecipeIngredientDto
                        {
                            Count = ing.GetBaseCount(),
                            Summary = ing.filter.Summary,
                            IsFixedItem = ing.filter.AllowedDefCount == 1,
                            // Limit to 20 to prevent massive JSON for "Any Meat" categories
                            AllowedDefNames = ing.filter.AllowedThingDefs.Select(t => t.defName).Take(20).ToList()
                        };
                        recipeDto.Ingredients.Add(ingDto);
                    }

                    // FIX 2: Populate Producers using the reverse lookup dictionary
                    // We also check the recipe's direct 'recipeUsers' list just in case
                    var producers = new HashSet<ThingDef>(); // Use HashSet to avoid duplicates

                    // A. Check direct link (Recipe -> User)
                    if (recipe.recipeUsers != null)
                    {
                        foreach (var user in recipe.recipeUsers) producers.Add(user);
                    }

                    // B. Check reverse link (Workbench -> Recipe)
                    if (recipeProducers.TryGetValue(recipe, out var benchDefs))
                    {
                        foreach (var bench in benchDefs) producers.Add(bench);
                    }

                    foreach (var producer in producers)
                    {
                        recipeDto.ProducedAt.Add(new RecipeProducerDto
                        {
                            DefName = producer.defName,
                            Label = producer.label
                        });
                    }

                    // Skills Processing
                    if (recipe.skillRequirements != null)
                    {
                        foreach (var skill in recipe.skillRequirements)
                        {
                            recipeDto.SkillRequirements.Add(new RecipeSkillDto
                            {
                                Skill = skill.skill.defName,
                                MinLevel = skill.minLevel
                            });
                        }
                    }

                    result.Recipes.Add(recipeDto);
                }

                return ApiResult<ItemRecipesDto>.Ok(result);
            }
            catch (Exception ex)
            {
                return ApiResult<ItemRecipesDto>.Fail(ex.Message);
            }
        }

        public ApiResult<ThingSourcesDto> GetItemSources(string defName)
        {
            try
            {
                // 1. Find the Item
                ThingDef itemDef = DefDatabase<ThingDef>.GetNamed(defName, false);
                if (itemDef == null)
                {
                    return ApiResult<ThingSourcesDto>.NotFound($"Item '{defName}' not found.");
                }

                var result = new ThingSourcesDto
                {
                    DefName = itemDef.defName,
                    Label = itemDef.label,

                    CraftingRecipes = new List<string>(),
                    HarvestedFrom = new List<string>(),
                    MinedFrom = new List<string>(),
                    TradeTags = new List<string>()
                };

                result.ThingCategories = itemDef.thingCategories?
                    .Select(c => c.defName)
                    .ToList() ?? new List<string>();

                // 2. CHECK CRAFTING
                // Check if any recipe produces this item
                var recipes = DefDatabase<RecipeDef>.AllDefsListForReading
                    .Where(r => r.products != null && r.products.Any(p => p.thingDef == itemDef));

                foreach (var r in recipes)
                {
                    result.CraftingRecipes.Add(r.label);
                }
                result.CanCraft = result.CraftingRecipes.Count > 0;

                // 3. CHECK MINING
                // Scan all buildings (rocks/ores) to see if their 'mineableThing' is this item
                var mineables = DefDatabase<ThingDef>.AllDefsListForReading
                    .Where(t => t.building != null && t.building.mineableThing == itemDef);

                foreach (var m in mineables)
                {
                    result.MinedFrom.Add(m.label);
                }
                result.CanMine = result.MinedFrom.Count > 0;

                // 4. CHECK HARVESTING (Plants)
                // Scan all plants to see if their 'harvestedThingDef' is this item
                var plants = DefDatabase<ThingDef>.AllDefsListForReading
                    .Where(t => t.plant != null && t.plant.harvestedThingDef == itemDef);

                foreach (var p in plants)
                {
                    result.HarvestedFrom.Add(p.label);
                }
                result.CanHarvest = result.HarvestedFrom.Count > 0;

                // 5. CHECK BUTCHERING (Animals)
                // Check if item is defined as meat or leather
                // (We don't list every animal because that list is huge)
                if (itemDef.IsMeat || itemDef.IsLeather)
                {
                    result.CanButcher = true;
                    // Optionally add a generic note
                    result.HarvestedFrom.Add("Various animals (Butchery)");
                }

                // 6. CHECK TRADE
                // Tradeability.All or Tradeability.Sellable means it appears in trade.
                // We also grab the tags to hint at WHICH trader type (e.g. "Exotic", "Food")
                if (itemDef.tradeability != Tradeability.None)
                {
                    result.CanTrade = true;
                    if (itemDef.tradeTags != null)
                    {
                        result.TradeTags.AddRange(itemDef.tradeTags);
                    }
                }

                return ApiResult<ThingSourcesDto>.Ok(result);
            }
            catch (Exception ex)
            {
                return ApiResult<ThingSourcesDto>.Fail(ex.Message);
            }
        }

        public ApiResult SetBed(BedSettingsRequestDto request)
        {
            if (request == null)
                return ApiResult.ValidationFail("building_id is required");
            Building_Bed bed = null;
            foreach (Map map in Find.Maps)
            {
                bed = map.listerBuildings.allBuildingsColonist
                    .FirstOrDefault(b => b.thingIDNumber == request.BuildingId) as Building_Bed;
                if (bed != null) break;
            }
            if (bed == null)
                return ApiResult.NotFound($"Bed {request.BuildingId} not found among the colony's buildings");

            if (!string.IsNullOrEmpty(request.OwnerType))
            {
                if (!Enum.TryParse(request.OwnerType, true, out BedOwnerType type) || !Enum.IsDefined(typeof(BedOwnerType), type))
                    return ApiResult.ValidationFail($"owner_type must be one of: {string.Join(", ", Enum.GetNames(typeof(BedOwnerType)))}");
                if (type == BedOwnerType.Slave && !ModsConfig.IdeologyActive)
                    return ApiResult.ValidationFail("owner_type Slave needs the Ideology expansion");
                if (!bed.def.building.bed_humanlike && type != BedOwnerType.Colonist)
                    return ApiResult.ValidationFail($"{bed.def.defName} is not a bed for people");
                if (bed.ForOwnerType != type)
                    SetOwnerTypeAsTheButtonDoes(bed, type);
            }

            if (request.Medical.HasValue)
            {
                if (request.Medical.Value && !bed.def.building.bed_canBeMedical)
                    return ApiResult.ValidationFail($"{bed.def.defName} cannot be a medical bed");
                bed.Medical = request.Medical.Value;
            }
            return ApiResult.Ok();
        }

        /// <summary>What Building_Bed.SetBedOwnerTypeByInterface does without the selection, sound and dialog. A room is a
        /// prison cell only as a whole: making one bed of a room for prisoners makes all of them so, making one bed of a prison
        /// cell for anybody else takes the room's other prisoner beds back too, and the room is told to work out again whether
        /// it is a prison cell. The plain setter does none of that, and the game then refuses to take prisoners there.</summary>
        private static void SetOwnerTypeAsTheButtonDoes(Building_Bed bed, BedOwnerType type)
        {
            var beds = new List<Building_Bed>();
            Room room = bed.GetRoom();
            if (room == null)
            {
                if (type != BedOwnerType.Prisoner) beds.Add(bed);
            }
            else
            {
                foreach (Building_Bed other in room.ContainedBeds)
                {
                    if (other.ForOwnerType == type) continue;
                    if (other.ForOwnerType == BedOwnerType.Prisoner
                        || (type == BedOwnerType.Prisoner && Building_Bed.RoomCanBePrisonCell(room))
                        || other == bed)
                        beds.Add(other);
                }
            }
            var districts = new List<District>();
            var rooms = new List<Room>();
            foreach (Building_Bed b in beds)
            {
                District district = b.GetDistrict();
                Room r = district.Room;
                b.ForOwnerType = type == BedOwnerType.Prisoner && r.TouchesMapEdge ? BedOwnerType.Colonist : type;
                if (!r.TouchesMapEdge)
                {
                    if (!rooms.Contains(r)) rooms.Add(r);
                    if (!districts.Contains(district)) districts.Add(district);
                }
            }
            foreach (District d in districts) d.Notify_RoomShapeOrContainedBedsChanged();
            foreach (Room r in rooms) r.Notify_RoomShapeChanged();
        }

        public ApiResult SetForbidden(SetForbiddenRequestDto request)
        {
            try
            {
                if (request.ThingIds == null || request.ThingIds.Count == 0)
                    return ApiResult.Fail("thing_ids list is required and must not be empty");

                var map = Find.Maps.FirstOrDefault(m => m.uniqueID == request.MapId);
                if (map == null)
                    return ApiResult.NotFound($"Map {request.MapId} not found");

                var warnings = new List<string>();
                int updated = 0;

                foreach (var thingId in request.ThingIds)
                {
                    var thing = map.listerThings.AllThings
                        .FirstOrDefault(t => t.thingIDNumber == thingId);

                    if (thing == null)
                    {
                        warnings.Add($"Thing {thingId} not found");
                        continue;
                    }

                    thing.SetForbidden(request.Forbidden, false);
                    updated++;
                }

                if (warnings.Count > 0 && updated == 0)
                    return ApiResult.Fail($"No things were updated: {string.Join(", ", warnings)}");

                if (warnings.Count > 0)
                    return ApiResult.Partial(warnings);

                return ApiResult.Ok();
            }
            catch (Exception ex)
            {
                return ApiResult.Fail($"Failed to set forbidden: {ex.Message}");
            }
        }
    }
}