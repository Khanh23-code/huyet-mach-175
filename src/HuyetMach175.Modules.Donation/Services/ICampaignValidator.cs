using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.Campaigns;

namespace HuyetMach175.Modules.Donation.Services;

public interface ICampaignValidator
{
    void ValidateDates(DateOnly startDate, DateOnly endDate, bool isNew = false);
    string? ValidateAndNormalizeOperatingDays(CampaignType campaignType, string? operatingDays);
    void ValidateTargetDonations(int targetDonations);
    void ValidateMaxCapacity(int targetDonations, int? maxCapacity);
    void ValidateSlots(IReadOnlyCollection<CreateCampaignSlotDto>? slots);
    void ValidateEditable(DonationCampaign campaign);
    void ValidateSubmittable(DonationCampaign campaign);
    void ValidateApprovable(DonationCampaign campaign, bool isApproved, string? rejectionReason);
    void ValidateCancellable(DonationCampaign campaign, string reason);
    void ValidateStatusTransition(DonationCampaign campaign, CampaignStatus targetStatus);
    void ValidateDeletable(DonationCampaign campaign);
    void ValidateSummarizable(DonationCampaign campaign);
}