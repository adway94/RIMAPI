using System;
using System.Collections.Generic;
using System.Linq;
using RIMAPI.Models;
using RimWorld;
using Verse;
using Verse.AI;

namespace RIMAPI.Helpers
{
    public static class PawnHelper
    {
        public static Pawn FindPawnById(string id)
        {
            int.TryParse(id, out int pawnId);
            return FindPawnById(pawnId);
        }

        public static Pawn FindPawnById(int id)
        {
            // Search all maps
            foreach (var map in Find.Maps)
            {
                var pawn = map.mapPawns.AllPawns
                        .FirstOrDefault(p => p.ThingID.Equals(id.ToString()) || p.thingIDNumber == id);
                if (pawn != null) return pawn;
            }

            // Search world pawns (caravans, traveling, etc)
            return Find.WorldPawns.AllPawnsAliveOrDead
                    .FirstOrDefault(p => p.ThingID.Equals(id.ToString()) || p.thingIDNumber == id);
        }

        public static PawnDto PawnToDto(Pawn pawn)
        {
            return new PawnDto
            {
                Id = pawn.thingIDNumber,
                Name = pawn.Name?.ToStringShort ?? "Unknown",
                Gender = pawn.gender.ToString(),
                Age = pawn.ageTracker.AgeBiologicalYears,
                Health = pawn.health?.summaryHealth?.SummaryHealthPercent ?? 1f,
                Mood = pawn.needs?.mood?.CurLevelPercentage ?? 0.5f,
                Hunger = pawn.needs.food?.CurLevel ?? 0,
                Position = new PositionDto
                {
                    X = pawn.Position.x,
                    Y = pawn.Position.y,
                    Z = pawn.Position.z,
                },
                Faction = pawn.Faction?.def?.defName,
                IsColonist = pawn.IsColonist,
                IsAnimal = pawn.RaceProps?.Animal ?? false,
                IsHostile = Faction.OfPlayer != null && pawn.HostileTo(Faction.OfPlayer),
                IsDowned = pawn.Downed,
                IsDrafted = pawn.Drafted,
                Prisoner = pawn.IsPrisonerOfColony && pawn.guest != null
                    ? new PawnPrisonerDto
                    {
                        Resistance = pawn.guest.Resistance,
                        Will = pawn.guest.will,
                        Recruitable = pawn.guest.Recruitable,
                        InteractionMode = pawn.guest.ExclusiveInteractionMode?.defName,
                    }
                    : null,
                Fallen = pawn.Downed && !pawn.IsColonist && !pawn.IsPrisonerOfColony && (pawn.RaceProps?.Humanlike ?? false)
                    ? FallenToDto(pawn)
                    : null,
            };
        }

        private static PawnFallenDto FallenToDto(Pawn pawn)
        {
            var dto = new PawnFallenDto();
            int ticks = HealthUtility.TicksUntilDeathDueToBloodLoss(pawn);
            if (ticks < int.MaxValue && pawn.health.hediffSet.BleedRateTotal > 0f)
            {
                dto.BleedOutHours = ticks / (float)GenDate.TicksPerHour;
            }
            var range = pawn.kindDef?.initialResistanceRange;
            if (range.HasValue)
            {
                dto.ResistanceMin = range.Value.min + (pawn.royalty?.MostSeniorTitle?.def.recruitmentResistanceOffset ?? 0f);
                dto.ResistanceMax = range.Value.max + (pawn.royalty?.MostSeniorTitle?.def.recruitmentResistanceOffset ?? 0f);
            }
            return dto;
        }

        public static bool AssignJob(Pawn pawn, JobDef jobDef, LocalTargetInfo target, bool requestQueueing = false)
        {
            return AssignJob(pawn, jobDef, target, LocalTargetInfo.Invalid, null, requestQueueing);
        }

        public static bool AssignJob(Pawn pawn, JobDef jobDef, LocalTargetInfo target, LocalTargetInfo targetB, int? count,
            bool requestQueueing = false)
        {
            Job job = JobMaker.MakeJob(jobDef, target, targetB);
            if (count.HasValue)
            {
                job.count = count.Value;
            }
            return pawn.jobs.TryTakeOrderedJob(job, requestQueueing: requestQueueing);
        }

        public static bool AssignTendJob(Pawn doctor, Pawn patient)
        {
            // As WorkGiver_Tend does: the best medicine the patient's care setting allows, or none if there is none.
            Thing medicine = HealthAIUtility.FindBestMedicine(doctor, patient);
            Job job = medicine == null ? JobMaker.MakeJob(JobDefOf.TendPatient, patient)
                : medicine.SpawnedParentOrMe != medicine ? JobMaker.MakeJob(JobDefOf.TendPatient, patient, medicine, medicine.SpawnedParentOrMe)
                : JobMaker.MakeJob(JobDefOf.TendPatient, patient, medicine);
            return doctor.jobs.TryTakeOrderedJob(job);
        }

        public static bool AssignBedRest(Pawn patient, Building_Bed bed)
        {
            if (bed != null)
            {
                patient.ownership.ClaimBedIfNonMedical(bed);
            }
            Job job = JobMaker.MakeJob(JobDefOf.LayDown, patient.ownership.OwnedBed ?? bed);
            return patient.jobs.TryTakeOrderedJob(job);
        }

        public static PawnInventoryDto GetPawnInventory(Pawn pawn)
        {
            if (pawn == null) return null;

            var inventory = new PawnInventoryDto
            {
                Items = new List<ThingDto>(),
                Apparels = new List<ThingDto>(),
                Equipment = new List<ThingDto>()
            };

            // Inventory (Backpack)
            if (pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                foreach (var item in pawn.inventory.innerContainer)
                {
                    inventory.Items.Add(ResourcesHelper.ThingToDto(item));
                }
            }

            // Apparel (Clothes)
            if (pawn.apparel != null && pawn.apparel.WornApparel != null)
            {
                foreach (var apparel in pawn.apparel.WornApparel)
                {
                    inventory.Apparels.Add(ResourcesHelper.ThingToDto(apparel));
                }
            }

            // Equipment (Weapons)
            if (pawn.equipment != null && pawn.equipment.AllEquipmentListForReading != null)
            {
                foreach (var equip in pawn.equipment.AllEquipmentListForReading)
                {
                    inventory.Equipment.Add(ResourcesHelper.ThingToDto(equip));
                }
            }

            return inventory;
        }

        public static PawnDetailedDto PawnToDetailedDto(Pawn pawn)
        {
            try
            {
                return new PawnDetailedDto
                {
                    Sleep = pawn.needs.rest?.CurLevel ?? 0,
                    Comfort = pawn.needs.comfort?.CurLevel ?? 0,
                    Beauty = pawn.needs.beauty?.CurLevel ?? 0,
                    Joy = pawn.needs.joy?.CurLevel ?? 0,
                    Energy = pawn.needs.energy?.CurLevel ?? 0,
                    DrugsDesire = pawn.needs.drugsDesire?.CurLevel ?? 0,
                    SurroundingBeauty = pawn.needs.beauty?.CurLevel ?? 0,
                    FreshAir = pawn.needs.outdoors?.CurLevel ?? 0,
                    WorkInfo = new WorkInfoDto
                    {
                        Skills =
                            pawn.skills?.skills?.Where(skill => skill != null && skill.def != null)
                                .Select(skill => new SkillDto
                                {
                                    Name = skill.def.defName,
                                    Level = skill.Level,
                                    Description = skill.def.description,
                                    MinLevel = SkillRecord.MinLevel,
                                    MaxLevel = SkillRecord.MaxLevel,
                                    LevelDescriptor = skill.LevelDescriptor,
                                    PermanentlyDisabled = skill.PermanentlyDisabled,
                                    TotallyDisabled = skill.TotallyDisabled,
                                    XpTotalEarned = skill.XpTotalEarned,
                                    XpProgressPercent = skill.XpProgressPercent,
                                    XpRequiredForLevelUp = skill.XpRequiredForLevelUp,
                                    XpSinceLastLevel = skill.xpSinceLastLevel,
                                    Aptitude = skill.Aptitude,
                                    Passion = (int)skill.passion,
                                    DisabledWorkTags = (int)skill.def.disablingWorkTags,
                                })
                                .ToList() ?? new List<SkillDto>(),
                        CurrentJob = pawn.CurJob?.def?.defName ?? "",
                        Traits = GetTraits(pawn),
                        WorkPriorities = GetWorkPriorities(pawn),
                    },
                    PoliciesInfo = new PoliciesInfoDto
                    {
                        FoodPolicyId = pawn.foodRestriction?.CurrentFoodPolicy?.id ?? 0,
                        HostilityResponse = pawn.playerSettings != null ? (int)pawn.playerSettings.hostilityResponse : 0,
                    },
                    MedicalInfo = new MedicalInfoDto
                    {
                        Health = pawn.health?.summaryHealth?.SummaryHealthPercent ?? 1f,
                        Hediffs = GetHediffs(pawn),
                        MedicalPolicyId = (int)(
                            pawn.playerSettings?.medCare ?? MedicalCareCategory.NoCare
                        ),
                        IsSelfTendAllowed = pawn.playerSettings?.selfTend ?? false,
                    },
                     SocialInfo = CreatePawnSocialInfoDto(pawn),
                     MoodDetails = GetMoodDetails(pawn),
                 };
            }
            catch (Exception ex)
            {
                Core.LogApi.Error($"Error converting pawn to DTO - {ex.Message}");
                return null;
            }
        }

        public static MoodDetailsDto GetMoodDetails(Pawn pawn)
        {
            var dto = new MoodDetailsDto { Available = false };

            try
            {
                if (pawn == null)
                    return dto;

                var needs = pawn.needs;
                if (needs == null)
                    return dto;

                var mood = needs.mood;
                if (mood == null)
                    return dto;

                var thoughtHandler = mood.thoughts;
                if (thoughtHandler == null)
                    return dto;

                dto.Available = true;
                dto.CurrentLevel = mood.CurLevelPercentage;
                dto.TargetLevel = mood.CurInstantLevel;
                dto.TotalThoughtOffset = thoughtHandler.TotalMoodOffset();

                var groups = new List<Thought>();
                thoughtHandler.GetDistinctMoodThoughtGroups(groups);

                foreach (Thought group in groups)
                {
                    if (group == null || group.def == null)
                        continue;

                    float moodOffset = thoughtHandler.MoodOffsetOfGroup(group);

                    int stackCount = 1;
                    string kind = "situational";

                    if (group is Thought_Memory memoryGroup)
                    {
                        kind = "memory";
                        stackCount = thoughtHandler.memories.NumMemoriesInGroup(memoryGroup);
                    }

                    float stackedEffectMultiplier = group.def.stackedEffectMultiplier;

                    string label = group.LabelCap;
                    string description = group.Description;

                    int stageIndex = group.CurStageIndex;

                    dto.Factors.Add(new MoodFactorDto
                    {
                        DefName = group.def.defName,
                        Label = label,
                        Description = description,
                        MoodOffset = moodOffset,
                        StackCount = stackCount,
                        StageIndex = stageIndex,
                        Kind = kind,
                        StackedEffectMultiplier = stackedEffectMultiplier,
                    });
                }

                dto.Factors = dto.Factors
                    .OrderBy(f => f.MoodOffset)
                    .ThenBy(f => f.DefName)
                    .ToList();
            }
            catch (Exception ex)
            {
                Core.LogApi.Error($"Error getting mood details for pawn {pawn?.thingIDNumber} - {ex.Message}");
                dto.Available = false;
                dto.Factors = new List<MoodFactorDto>();
            }

            return dto;
        }

        public static SocialInfoDto CreatePawnSocialInfoDto(Pawn pawn)
        {
            var dto = new SocialInfoDto
            {
                Id = pawn.ThingID,
                Name = pawn.Name?.ToString(),
                DirectRelations = new List<RelationDto>(),
                ChildrenCount = pawn.relations.ChildrenCount,
            };

            foreach (var relation in pawn.relations.DirectRelations)
            {
                dto.DirectRelations.Add(
                    new RelationDto
                    {
                        relationDefName = relation.def.defName,
                        otherPawnId = relation.otherPawn.ThingID,
                        otherPawnName = relation.otherPawn.Name?.ToString(),
                    }
                );
            }
            return dto;
        }

        public static List<HediffDto> GetHediffs(Pawn pawn)
        {
            try
            {
                return pawn.health?.hediffSet?.hediffs?.Where(h => h != null)
                        .Select(h => HediffToDto(h))
                        .ToList() ?? new List<HediffDto>();
            }
            catch
            {
                return new List<HediffDto>();
            }
        }

        public static HediffDto HediffToDto(Hediff hediff)
        {
            if (hediff == null)
                return null;

            var dto = new HediffDto
            {
                LoadId = hediff.loadID,
                DefName = hediff.def?.defName,
                Label = hediff.Label,
                LabelCap = hediff.LabelCap,
                LabelInBrackets = hediff.LabelInBrackets,

                Severity = hediff.Severity,
                SeverityLabel = hediff.SeverityLabel,
                CurStageIndex = hediff.CurStageIndex,
                CurStageLabel = hediff.CurStage?.label,

                PartLabel = hediff.Part?.Label,
                PartDefName = hediff.Part?.def?.defName,

                AgeTicks = hediff.ageTicks,
                AgeString = hediff.ageTicks.ToStringTicksToPeriod(),

                Visible = hediff.Visible,
                IsPermanent = hediff.IsPermanent(),
                IsTended = hediff.IsTended(),
                TendableNow = hediff.TendableNow(),
                Bleeding = hediff.Bleeding,
                BleedRate = hediff.BleedRate,
                IsLethal = hediff.IsLethal,
                IsCurrentlyLifeThreatening = hediff.IsCurrentlyLifeThreatening,
                CanEverKill = hediff.CanEverKill(),

                SourceDefName = hediff.sourceDef?.defName,
                SourceLabel = hediff.sourceDef?.label,
                SourceBodyPartGroupDefName = hediff.sourceBodyPartGroup?.defName,
                SourceHediffDefName = hediff.sourceHediffDef?.defName,

                CombatLogText = hediff.combatLogText,
                TipStringExtra = hediff.TipStringExtra,
                PainFactor = hediff.PainFactor,
                PainOffset = hediff.PainOffset,
            };

            return dto;
        }

        public static List<TraitDto> GetTraits(Pawn pawn)
        {
            try
            {
                return pawn.story?.traits?.allTraits?.Where(t => t != null)
                        .Select(t => new TraitDto
                        {
                            Name = t.def.defName,
                            Label = t.Label,
                            Description = t.def.description,
                            DisabledWorkTags = (int)t.def.disabledWorkTags,
                            Suppressed = t.Suppressed,
                        })
                        .ToList() ?? new List<TraitDto>();
            }
            catch
            {
                return new List<TraitDto>();
            }
        }

        public static List<WorkPriorityDto> GetWorkPriorities(Pawn pawn)
        {
            var priorities = new List<WorkPriorityDto>();

            try
            {
                if (pawn.workSettings == null)
                    return priorities;

                foreach (WorkTypeDef workType in DefDatabase<WorkTypeDef>.AllDefs)
                {
                    if (workType == null)
                        continue;

                    // Every work type, off ones (0) included: a missing one used to read as something the pawn can't do.
                    priorities.Add(
                        new WorkPriorityDto
                        {
                            WorkType = workType.defName,
                            Priority = pawn.workSettings.GetPriority(workType),
                            IsTotallyDisabled = pawn.WorkTypeIsDisabled(workType),
                        }
                    );
                }

                return priorities.OrderBy(p => p.Priority == 0 ? int.MaxValue : p.Priority).ToList();
            }
            catch (Exception ex)
            {
                Core.LogApi.Error(
                    $"Error getting work priorities for pawn {pawn.thingIDNumber} - {ex.Message}"
                );
                return priorities;
            }
        }

        public static ThingFilterDto GetThingFilterDto(ThingFilter filter)
        {
            var disallowedFilters = DefDatabase<SpecialThingFilterDef>
                .AllDefs.Where(sf => !filter.Allows(sf))
                .Select(sf => sf.defName)
                .ToList();

            return new ThingFilterDto
            {
                AllowedThingDefNames = filter.AllowedThingDefs.Select(d => d.defName).ToList(),
                DisallowedSpecialFilterDefNames = disallowedFilters,
                AllowedHitPointsMin = filter.AllowedHitPointsPercents.min,
                AllowedHitPointsMax = filter.AllowedHitPointsPercents.max,
                AllowedQualityMin = filter.AllowedQualityLevels.min.ToString(),
                AllowedQualityMax = filter.AllowedQualityLevels.max.ToString(),
                AllowedHitPointsConfigurable = filter.allowedHitPointsConfigurable,
                AllowedQualitiesConfigurable = filter.allowedQualitiesConfigurable,
            };
        }

        public static List<OutfitDto> GetOutfits()
        {
            List<OutfitDto> outfits = new List<OutfitDto>();

            foreach (var policy in Current.Game.outfitDatabase.AllOutfits)
            {
                outfits.Add(
                    new OutfitDto
                    {
                        Id = policy.id,
                        Label = policy.label,
                        Filter = GetThingFilterDto(policy.filter),
                    }
                );
            }

            return outfits;
        }
    }
}
