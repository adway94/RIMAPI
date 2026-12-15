using RIMAPI.Core;
using RIMAPI.Models;

namespace RIMAPI.Services
{
    public interface IPawnJobService
    {
        ApiResult AssignJob(PawnJobRequestDto request);
        ApiResult AssignTendJob(MedicalTendRequestDto request);
        ApiResult AssignBedRest(MedicalBedRestRequestDto request);
        ApiResult SetPrisonerInteraction(PrisonerInteractionRequestDto request);
        ApiResult<GiveItemsResultDto> GiveItems(GiveItemsRequestDto request);
        ApiResult<CapturePawnResultDto> CapturePawn(CapturePawnRequestDto request);
        ApiResult<RescuePawnResultDto> RescuePawn(RescuePawnRequestDto request);
    }
}
