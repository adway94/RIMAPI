using System;
using System.Linq;
using RIMAPI.Core;
using RIMAPI.Helpers;
using RIMAPI.Models;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace RIMAPI.Services
{
    public class PawnJobService : IPawnJobService
    {
        public PawnJobService() { }

        public ApiResult AssignJob(PawnJobRequestDto request)
        {
            try
            {
                Pawn pawn = PawnHelper.FindPawnById(request.PawnId);
                if (pawn == null)
                {
                    return ApiResult.NotFound($"Pawn not found: {request.PawnId}");
                }

                JobDef jobDef = DefDatabase<JobDef>.GetNamedSilentFail(request.JobDef);
                if (jobDef == null)
                {
                    return ApiResult.NotFound($"JobDef not found: {request.JobDef}");
                }

                if (request.Count.HasValue && request.Count.Value <= 0)
                {
                    return ApiResult.ValidationFail("count must be greater than zero");
                }

                if (!TryResolveTarget(request.TargetThingId, request.TargetPosition, out LocalTargetInfo target, out int missing))
                {
                    return ApiResult.NotFound($"Target thing not found: {missing}");
                }
                if (!TryResolveTarget(request.TargetBThingId, request.TargetBPosition, out LocalTargetInfo targetB, out missing))
                {
                    return ApiResult.NotFound($"Target B thing not found: {missing}");
                }

                bool success = PawnHelper.AssignJob(pawn, jobDef, target, targetB, request.Count, request.Queue);
                if (!success)
                {
                    return ApiResult.Fail($"Pawn {request.PawnId} could not accept job {request.JobDef}");
                }
                return ApiResult.Ok();
            }
            catch (Exception ex)
            {
                return ApiResult.Fail(ex.Message);
            }
        }

        /// <summary>A thing (pawns included) by id on any map, else a cell, else Invalid. False when the id is not found.</summary>
        private static bool TryResolveTarget(int? thingId, PositionDto position, out LocalTargetInfo target, out int missing)
        {
            target = LocalTargetInfo.Invalid;
            missing = 0;
            if (thingId.HasValue)
            {
                Thing thing = null;
                foreach (Map map in Find.Maps)
                {
                    thing = map.listerThings.AllThings.FirstOrDefault(t => t.thingIDNumber == thingId.Value)
                        ?? map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.thingIDNumber == thingId.Value);
                    if (thing != null) break;
                }
                if (thing == null)
                {
                    missing = thingId.Value;
                    return false;
                }
                target = thing;
            }
            else if (position != null)
            {
                target = new IntVec3(position.X, 0, position.Z);
            }
            return true;
        }

        public ApiResult<GiveItemsResultDto> GiveItems(GiveItemsRequestDto request)
        {
            try
            {
                if (request == null)
                {
                    return ApiResult<GiveItemsResultDto>.ValidationFail("pawn_id, receiver_pawn_id and thing_id are required");
                }
                Pawn giver = PawnHelper.FindPawnById(request.PawnId);
                Pawn receiver = PawnHelper.FindPawnById(request.ReceiverPawnId);
                if (giver == null || receiver == null)
                {
                    return ApiResult<GiveItemsResultDto>.NotFound($"Pawn not found: {(giver == null ? request.PawnId : request.ReceiverPawnId)}");
                }
                if (!GiveItemsToPawnUtility.IsWaitingForItems(receiver))
                {
                    return ApiResult<GiveItemsResultDto>.ValidationFail($"{receiver.LabelShort} is not waiting for items");
                }
                // The game's two waiting toils say who asks and for what (waiting in place, or still walking in);
                // other toils that wait for items (mods) may not.
                Pawn asking = null;
                ThingDef wanted = null;
                LordToil toil = receiver.GetLord().CurLordToil;
                if (toil is LordToil_WaitForItems waitHere)
                {
                    asking = waitHere.target;
                    wanted = waitHere.requestedThingDef;
                }
                else if (toil is LordToil_TravelAndWaitForItems waitOnTheWay)
                {
                    asking = waitOnTheWay.target;
                    wanted = waitOnTheWay.requestedThingDef;
                }
                if (asking != null && asking != receiver)
                {
                    return ApiResult<GiveItemsResultDto>.ValidationFail(
                        $"{receiver.LabelShort} is not the one asking: give to {asking.LabelShort} ({asking.thingIDNumber})");
                }
                Thing item;
                if (request.ThingId.HasValue)
                {
                    if (!TryResolveTarget(request.ThingId, null, out LocalTargetInfo found, out _) || !found.HasThing)
                    {
                        return ApiResult<GiveItemsResultDto>.NotFound($"Thing not found: {request.ThingId}");
                    }
                    item = found.Thing;
                    if (wanted != null && item.def != wanted)
                    {
                        return ApiResult<GiveItemsResultDto>.ValidationFail(
                            $"{receiver.LabelShort} asks for {wanted.defName}, not {item.def.defName}");
                    }
                }
                else
                {
                    if (wanted == null)
                    {
                        return ApiResult<GiveItemsResultDto>.ValidationFail("thing_id is required: the game does not say what is asked");
                    }
                    item = GiveItemsToPawnUtility.FindItemToGive(giver, wanted);
                    if (item == null)
                    {
                        return ApiResult<GiveItemsResultDto>.NotFound($"No {wanted.defName} that {giver.LabelShort} can reach");
                    }
                }
                int waiting = GiveItemsToPawnUtility.ItemCountLeftToCollect(receiver);
                if (waiting <= 0)
                {
                    return ApiResult<GiveItemsResultDto>.ValidationFail($"{receiver.LabelShort} already has or is being brought what they asked for");
                }
                // The same job as the player's right click on the receiver (GiveItemsToPawnUtility.GetFloatMenuOptionsForPawn).
                // The driver itself takes the closest stack of that kind and works out how many are still missing.
                Job job = JobMaker.MakeJob(JobDefOf.GiveToPawn, item, receiver);
                job.haulMode = HaulMode.ToContainer;
                job.lord = receiver.GetLord();
                if (!giver.jobs.TryTakeOrderedJob(job, JobTag.Misc))
                {
                    return ApiResult<GiveItemsResultDto>.Fail($"{giver.LabelShort} could not take the job",
                        System.Net.HttpStatusCode.Conflict, "job_refused");
                }
                return ApiResult<GiveItemsResultDto>.Ok(new GiveItemsResultDto { CountWaiting = waiting, ThingDef = item.def.defName });
            }
            catch (Exception ex)
            {
                return ApiResult<GiveItemsResultDto>.Fail(ex.Message);
            }
        }

        public ApiResult<CapturePawnResultDto> CapturePawn(CapturePawnRequestDto request)
        {
            try
            {
                if (request == null)
                {
                    return ApiResult<CapturePawnResultDto>.ValidationFail("pawn_id and target_pawn_id are required");
                }
                Pawn captor = PawnHelper.FindPawnById(request.PawnId);
                Pawn target = PawnHelper.FindPawnById(request.TargetPawnId);
                if (captor == null || target == null)
                {
                    return ApiResult<CapturePawnResultDto>.NotFound($"Pawn not found: {(captor == null ? request.PawnId : request.TargetPawnId)}");
                }
                // The same checks and the same bed search as FloatMenuOptionProvider_CapturePawn.
                if (!target.CanBeCaptured())
                {
                    return ApiResult<CapturePawnResultDto>.ValidationFail($"{target.LabelShort} cannot be captured");
                }
                if (!HealthAIUtility.CanRescueNow(captor, target, forced: true))
                {
                    return ApiResult<CapturePawnResultDto>.ValidationFail(
                        $"{captor.LabelShort} cannot take {target.LabelShort} now (not downed, unreachable or reserved)");
                }
                Building_Bed bed = RestUtility.FindBedFor(target, captor, checkSocialProperness: false, ignoreOtherReservations: false, GuestStatus.Prisoner)
                    ?? RestUtility.FindBedFor(target, captor, checkSocialProperness: false, ignoreOtherReservations: true, GuestStatus.Prisoner);
                if (bed == null)
                {
                    return ApiResult<CapturePawnResultDto>.Fail(
                        $"{"CannotCapture".Translate()}: {"NoPrisonerBed".Translate()}. A prisoner bed must be inside a prison cell: a closed room whose beds are all for prisoners",
                        System.Net.HttpStatusCode.Conflict, "no_prisoner_bed");
                }
                bool angers = target.Faction != null && target.Faction != Faction.OfPlayer && !target.Faction.Hidden
                    && !target.Faction.HostileTo(Faction.OfPlayer) && !target.IsPrisonerOfColony;
                Job job = JobMaker.MakeJob(JobDefOf.Capture, target, bed);
                job.count = 1;
                if (!captor.jobs.TryTakeOrderedJob(job, JobTag.Misc))
                {
                    return ApiResult<CapturePawnResultDto>.Fail($"{captor.LabelShort} could not take the job",
                        System.Net.HttpStatusCode.Conflict, "job_refused");
                }
                return ApiResult<CapturePawnResultDto>.Ok(new CapturePawnResultDto { BedId = bed.thingIDNumber, AngersFaction = angers });
            }
            catch (Exception ex)
            {
                return ApiResult<CapturePawnResultDto>.Fail(ex.Message);
            }
        }

        public ApiResult<RescuePawnResultDto> RescuePawn(RescuePawnRequestDto request)
        {
            try
            {
                if (request == null)
                {
                    return ApiResult<RescuePawnResultDto>.ValidationFail("pawn_id and target_pawn_id are required");
                }
                Pawn rescuer = PawnHelper.FindPawnById(request.PawnId);
                Pawn target = PawnHelper.FindPawnById(request.TargetPawnId);
                if (rescuer == null || target == null)
                {
                    return ApiResult<RescuePawnResultDto>.NotFound($"Pawn not found: {(rescuer == null ? request.PawnId : request.TargetPawnId)}");
                }
                // The same checks and the same bed search as FloatMenuOptionProvider_RescuePawn.
                if (!HealthAIUtility.CanRescueNow(rescuer, target, forced: true))
                {
                    return ApiResult<RescuePawnResultDto>.ValidationFail(
                        $"{rescuer.LabelShort} cannot carry {target.LabelShort} now (not down, unreachable or reserved)");
                }
                if (target.IsPrisonerOfColony || target.IsSlaveOfColony || target.IsColonyMech
                    || (target.Faction != null && target.Faction.HostileTo(Faction.OfPlayer)))
                {
                    return ApiResult<RescuePawnResultDto>.ValidationFail(
                        $"{target.LabelShort} is not someone to rescue: capture an enemy, a prisoner stays in their cell");
                }
                if (target.playerSettings != null && target.playerSettings.medCare == MedicalCareCategory.NoCare)
                {
                    return ApiResult<RescuePawnResultDto>.Fail(
                        $"{"CannotRescuePawn".Translate(target.Named("PAWN"))}: {"MedicalCareDisabled".Translate()}",
                        System.Net.HttpStatusCode.Conflict, "no_medical_care");
                }
                Building_Bed bed = RestUtility.FindBedFor(target, rescuer, checkSocialProperness: false)
                    ?? RestUtility.FindBedFor(target, rescuer, checkSocialProperness: false, ignoreOtherReservations: true);
                if (bed == null)
                {
                    string why = target.RaceProps.Animal ? "NoAnimalBed" : "NoNonPrisonerBed";
                    return ApiResult<RescuePawnResultDto>.Fail($"{"CannotRescue".Translate()}: {why.Translate().CapitalizeFirst()}",
                        System.Net.HttpStatusCode.Conflict, "no_bed");
                }
                Job job = JobMaker.MakeJob(JobDefOf.Rescue, target, bed);
                job.count = 1;
                if (!rescuer.jobs.TryTakeOrderedJob(job, JobTag.Misc))
                {
                    return ApiResult<RescuePawnResultDto>.Fail($"{rescuer.LabelShort} could not take the job",
                        System.Net.HttpStatusCode.Conflict, "job_refused");
                }
                return ApiResult<RescuePawnResultDto>.Ok(new RescuePawnResultDto { BedId = bed.thingIDNumber });
            }
            catch (Exception ex)
            {
                return ApiResult<RescuePawnResultDto>.Fail(ex.Message);
            }
        }

        public ApiResult SetPrisonerInteraction(PrisonerInteractionRequestDto request)
        {
            try
            {
                if (request == null || string.IsNullOrEmpty(request.Mode))
                {
                    return ApiResult.ValidationFail("pawn_id and mode are required");
                }
                Pawn pawn = PawnHelper.FindPawnById(request.PawnId);
                if (pawn == null)
                {
                    return ApiResult.NotFound($"Pawn not found: {request.PawnId}");
                }
                if (!pawn.IsPrisonerOfColony || pawn.guest == null)
                {
                    return ApiResult.ValidationFail($"{pawn.LabelShort} is not a prisoner of the colony");
                }
                PrisonerInteractionModeDef mode = DefDatabase<PrisonerInteractionModeDef>.AllDefsListForReading
                    .FirstOrDefault(d => string.Equals(d.defName, request.Mode, StringComparison.Ordinal));
                if (mode == null)
                {
                    return ApiResult.ValidationFail("mode must be one of: " + string.Join(", ",
                        DefDatabase<PrisonerInteractionModeDef>.AllDefsListForReading.Select(d => d.defName)));
                }
                if (mode.isNonExclusiveInteraction)
                {
                    if (pawn.guest.IsInteractionEnabled(mode) != request.Enabled)
                    {
                        pawn.guest.ToggleNonExclusiveInteraction(mode, request.Enabled);
                    }
                }
                else
                {
                    pawn.guest.SetExclusiveInteraction(mode);
                }
                return ApiResult.Ok();
            }
            catch (Exception ex)
            {
                return ApiResult.Fail(ex.Message);
            }
        }

        public ApiResult AssignTendJob(MedicalTendRequestDto request)
        {
            try
            {
                Pawn patient = PawnHelper.FindPawnById(request.PatientPawnId);
                if (patient == null)
                {
                    return ApiResult.NotFound($"Patient pawn not found: {request.PatientPawnId}");
                }

                Pawn doctor;
                if (request.DoctorPawnId.HasValue)
                {
                    doctor = PawnHelper.FindPawnById(request.DoctorPawnId.Value);
                    if (doctor == null)
                    {
                        return ApiResult.NotFound($"Doctor pawn not found: {request.DoctorPawnId}");
                    }
                }
                else
                {
                    // Find the best available doctor on the same map
                    doctor = patient.Map?.mapPawns.FreeColonists
                        .Where(p => p != patient && !p.Downed && !p.Dead)
                        .OrderByDescending(p => p.skills?.GetSkill(SkillDefOf.Medicine)?.Level ?? 0)
                        .FirstOrDefault();

                    if (doctor == null)
                    {
                        return ApiResult.Fail("No available doctor found on the map");
                    }
                }

                bool success = PawnHelper.AssignTendJob(doctor, patient);
                if (!success)
                {
                    return ApiResult.Fail("Doctor could not accept tend job");
                }
                return ApiResult.Ok();
            }
            catch (Exception ex)
            {
                return ApiResult.Fail(ex.Message);
            }
        }

        public ApiResult AssignBedRest(MedicalBedRestRequestDto request)
        {
            try
            {
                Pawn patient = PawnHelper.FindPawnById(request.PatientPawnId);
                if (patient == null)
                {
                    return ApiResult.NotFound($"Patient pawn not found: {request.PatientPawnId}");
                }

                Building_Bed bed = null;
                if (request.BedBuildingId.HasValue)
                {
                    Building building = BuildingHelper.FindBuildingByID(request.BedBuildingId.Value);
                    bed = building as Building_Bed;
                    if (bed == null)
                    {
                        return ApiResult.NotFound($"Bed not found: {request.BedBuildingId}");
                    }
                }

                bool success = PawnHelper.AssignBedRest(patient, bed);
                if (!success)
                {
                    return ApiResult.Fail("Patient could not be assigned to bed rest");
                }
                return ApiResult.Ok();
            }
            catch (Exception ex)
            {
                return ApiResult.Fail(ex.Message);
            }
        }
    }
}
