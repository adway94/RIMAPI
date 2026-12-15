using System.Collections.Generic;
using System.Linq;
using RIMAPI.Core;
using RIMAPI.Helpers;
using RIMAPI.Models;
using RIMAPI.Services;
using RimWorld;
using Verse;

public class OrderService : IOrderService
{
    public ApiResult DesignateArea(DesignateRequestDto request)
    {
        if (request?.PointA == null || request.PointB == null || string.IsNullOrEmpty(request.Type))
        {
            return ApiResult.ValidationFail("map_id, type, point_a and point_b are required");
        }

        var map = MapHelper.GetMapByID(request.MapId);
        if (map == null) return ApiResult.NotFound($"Map with id: {request.MapId} not found");

        IntVec3 start = new IntVec3(request.PointA.X, 0, request.PointA.Z);
        IntVec3 end = new IntVec3(request.PointB.X, 0, request.PointB.Z);
        CellRect rect = CellRect.FromLimits(start, end);

        int count = 0;
        var refused = new List<string>();
        string type = request.Type.ToLower(); // Cache lowercase type
        string[] known = { "mine", "deconstruct", "harvest", "hunt", "tame", "slaughter", "remove-all" };
        if (!known.Contains(type))
        {
            // An unknown type used to mark nothing and answer success.
            return ApiResult.ValidationFail($"Unknown type '{request.Type}'. Valid types: {string.Join(", ", known)}");
        }

        foreach (IntVec3 c in rect)
        {
            if (!c.InBounds(map)) continue;

            if (type == "mine")
            {
                // Add Mining Designation
                var edifice = c.GetEdifice(map);
                if (edifice != null && edifice.def.mineable && map.designationManager.DesignationAt(c, DesignationDefOf.Mine) == null)
                {
                    map.designationManager.AddDesignation(new Designation(c, DesignationDefOf.Mine));
                    count++;
                }
            }
            else if (type == "deconstruct")
            {
                // Find buildings to deconstruct
                var things = c.GetThingList(map).ToList();
                foreach (var t in things)
                {
                    if (t.def.category == ThingCategory.Building)
                    {
                        map.designationManager.AddDesignation(new Designation(t, DesignationDefOf.Deconstruct));
                        count++;
                    }
                }
            }
            else if (type == "harvest")
            {
                var plants = c.GetThingList(map).Where(t => t.def.category == ThingCategory.Plant).Cast<Plant>();
                foreach (var p in plants)
                {
                    if (p.HarvestableNow && map.designationManager.DesignationOn(p, DesignationDefOf.HarvestPlant) == null)
                    {
                        map.designationManager.AddDesignation(new Designation(p, DesignationDefOf.HarvestPlant));
                        count++;
                    }
                }
            }
            else if (type == "hunt")
            {
                // Find animals to hunt
                var pawns = c.GetThingList(map).OfType<Pawn>();
                foreach (var p in pawns)
                {
                    // Check if it's an animal, not our colony pet, and not already marked
                    if (p.RaceProps.Animal && p.Faction != Faction.OfPlayer && map.designationManager.DesignationOn(p, DesignationDefOf.Hunt) == null)
                    {
                        map.designationManager.AddDesignation(new Designation(p, DesignationDefOf.Hunt));
                        count++;
                    }
                }
            }
            else if (type == "tame" || type == "slaughter")
            {
                // The game's own designators: the same checks as the player's tools (wild, tameable, ours to slaughter...)
                Designator designator = type == "tame" ? (Designator)new Designator_Tame() : new Designator_Slaughter();
                foreach (var p in c.GetThingList(map).OfType<Pawn>().ToList())
                {
                    AcceptanceReport report = designator.CanDesignateThing(p);
                    if (report.Accepted)
                    {
                        designator.DesignateThing(p);
                        count++;
                    }
                    else
                    {
                        refused.Add($"{p.LabelShort} ({p.thingIDNumber})" + (string.IsNullOrEmpty(report.Reason) ? "" : $": {report.Reason}"));
                    }
                }
            }
            else if (type == "remove-all")
            {
                var things = c.GetThingList(map);
                foreach (var t in things)
                {
                    map.designationManager.RemoveAllDesignationsOn(t);
                }
                count++;
            }
        }

        if ((type == "tame" || type == "slaughter") && count == 0)
        {
            refused.Insert(0, $"No animal in the area could be marked to {type}");
            return ApiResult.Partial(refused);
        }
        return ApiResult.Ok();
    }
}