using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.DTOs.Campaigns;
using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;

namespace HuyetMach175.Modules.Donation.Services;

public class CampaignValidator : ICampaignValidator
{
    public void ValidateDates(DateOnly startDate, DateOnly endDate, bool isNew = false)
    {
        if (endDate < startDate)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.");
        }

        if (isNew)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (startDate < today)
            {
                throw new HttpException(StatusCodes.Status400BadRequest, "Ngày bắt đầu đợt hiến máu không thể trong quá khứ.");
            }
        }
    }

    public string? ValidateAndNormalizeOperatingDays(CampaignType campaignType, string? operatingDays)
        => OperatingDaysHelper.ValidateAndNormalize(campaignType, operatingDays);

    public void ValidateTargetDonations(int targetDonations)
    {
        if (targetDonations <= 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Chỉ tiêu thu gom phải lớn hơn 0 túi máu.");
        }
    }

    public void ValidateMaxCapacity(int targetDonations, int? maxCapacity)
    {
        if (!maxCapacity.HasValue)
        {
            return;
        }

        if (maxCapacity.Value <= 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Sức chứa tối đa phải lớn hơn 0.");
        }

        if (maxCapacity.Value < targetDonations)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Sức chứa tối đa phải lớn hơn hoặc bằng chỉ tiêu thu gom.");
        }
    }

    public void ValidateSlots(IReadOnlyCollection<CreateCampaignSlotDto>? slots)
    {
        if (slots == null || slots.Count == 0)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Cần thiết lập ít nhất 1 khung giờ hiến máu.");
        }

        if (slots.Count > 12)
        {
            throw new HttpException(StatusCodes.Status400BadRequest, "Tối đa 12 khung giờ trong một đợt hiến máu.");
        }

        foreach (var slot in slots)
        {
            if (slot.Capacity < 1 || slot.Capacity > 1000)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    "Sức chứa của mỗi khung giờ phải nằm trong khoảng từ 1 đến 1.000 người.");
            }

            if (slot.EndTime <= slot.StartTime)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Giờ kết thúc ({slot.EndTime:HH\\:mm}) phải sau giờ bắt đầu ({slot.StartTime:HH\\:mm}).");
            }
        }

        var ordered = slots.OrderBy(s => s.StartTime).ToList();
        for (int i = 1; i < ordered.Count; i++)
        {
            if (ordered[i].StartTime < ordered[i - 1].EndTime)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Khung giờ {ordered[i].StartTime:HH\\:mm}-{ordered[i].EndTime:HH\\:mm} bị chồng lấn với khung giờ {ordered[i - 1].StartTime:HH\\:mm}-{ordered[i - 1].EndTime:HH\\:mm}.");
            }
        }
    }

    public void ValidateEditable(DonationCampaign campaign)
    {
        if (campaign.Status != CampaignStatus.DRAFT && campaign.Status != CampaignStatus.REJECTED)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Không thể chỉnh sửa đợt hiến máu ở trạng thái '{campaign.Status}'. Chỉ cho phép chỉnh sửa khi ở trạng thái Bản nháp (DRAFT) hoặc Bị từ chối (REJECTED).");
        }
    }

    public void ValidateSubmittable(DonationCampaign campaign)
    {
        if (campaign.Status != CampaignStatus.DRAFT && campaign.Status != CampaignStatus.REJECTED)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Không thể gửi duyệt đợt hiến máu ở trạng thái '{campaign.Status}'. Chỉ áp dụng cho trạng thái Bản nháp (DRAFT) hoặc Bị từ chối (REJECTED).");
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (campaign.EndDate < today)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Không thể gửi duyệt đợt hiến máu đã quá hạn (ngày kết thúc nằm trong quá khứ).");
        }
    }

    public void ValidateApprovable(DonationCampaign campaign, bool isApproved, string? rejectionReason)
    {
        if (campaign.Status != CampaignStatus.PENDING_APPROVAL)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Đợt hiến máu không ở trạng thái Chờ duyệt (PENDING_APPROVAL). Trạng thái hiện tại: '{campaign.Status}'.");
        }

        if (!isApproved)
        {
            var trimmed = rejectionReason?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length < 5)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    "Vui lòng cung cấp lý do từ chối đợt hiến máu (tối thiểu 5 ký tự).");
            }

            if (trimmed.Length > 255)
            {
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    "Lý do từ chối đợt hiến máu không được vượt quá 255 ký tự.");
            }
        }
    }

    public void ValidateCancellable(DonationCampaign campaign, string reason)
    {
        if (campaign.Status != CampaignStatus.APPROVED && campaign.Status != CampaignStatus.IN_PROGRESS)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Chỉ có thể hủy bỏ đợt hiến máu khi đang ở trạng thái Đã duyệt (APPROVED) hoặc Đang diễn ra (IN_PROGRESS). Trạng thái hiện tại: '{campaign.Status}'.");
        }

        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Lý do hủy đợt hiến máu là bắt buộc và phải có ít nhất 5 ký tự.");
        }

        if (reason.Trim().Length > 255)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Lý do hủy đợt hiến máu không được vượt quá 255 ký tự.");
        }
    }

    public void ValidateStatusTransition(DonationCampaign campaign, CampaignStatus targetStatus)
    {
        switch (targetStatus)
        {
            case CampaignStatus.IN_PROGRESS:
                if (campaign.Status != CampaignStatus.APPROVED)
                {
                    throw new HttpException(
                        StatusCodes.Status400BadRequest,
                        $"Chỉ có thể chuyển sang trạng thái Đang diễn ra (IN_PROGRESS) từ trạng thái Đã duyệt (APPROVED). Trạng thái hiện tại: '{campaign.Status}'.");
                }
                break;

            case CampaignStatus.COMPLETED:
                if (campaign.Status != CampaignStatus.IN_PROGRESS)
                {
                    throw new HttpException(
                        StatusCodes.Status400BadRequest,
                        $"Chỉ có thể kết thúc đợt hiến máu (COMPLETED) khi đợt hiến đang diễn ra (IN_PROGRESS). Trạng thái hiện tại: '{campaign.Status}'.");
                }
                break;

            case CampaignStatus.CANCELLED:
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    "Không thể hủy đợt hiến máu qua thao tác vận hành này. Thao tác hủy yêu cầu sự phê duyệt của Lãnh đạo qua chức năng Hủy chuyên biệt.");

            default:
                throw new HttpException(
                    StatusCodes.Status400BadRequest,
                    $"Không thể chuyển sang trạng thái '{targetStatus}' bằng thao tác này. Các trạng thái hợp lệ là: IN_PROGRESS, COMPLETED.");
        }
    }

    public void ValidateDeletable(DonationCampaign campaign)
    {
        if (campaign.Status != CampaignStatus.DRAFT)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Chỉ có thể xóa đợt hiến máu ở trạng thái Bản nháp (DRAFT). Trạng thái hiện tại: '{campaign.Status}'. Vui lòng sử dụng tính năng Hủy (CANCELLED) nếu muốn dừng đợt hiến.");
        }

        if (campaign.Slots.Any(s => s.Appointments.Any()))
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                "Không thể xóa đợt hiến máu đã có người hiến đăng ký lịch hẹn.");
        }
    }

    public void ValidateSummarizable(DonationCampaign campaign)
    {
        if (campaign.Status != CampaignStatus.IN_PROGRESS &&
            campaign.Status != CampaignStatus.COMPLETED &&
            campaign.Status != CampaignStatus.CANCELLED)
        {
            throw new HttpException(
                StatusCodes.Status400BadRequest,
                $"Báo cáo tổng kết chỉ khả dụng khi đợt hiến máu đang diễn ra hoặc đã kết thúc (IN_PROGRESS, COMPLETED, CANCELLED). Trạng thái hiện tại: '{campaign.Status}'.");
        }
    }
}