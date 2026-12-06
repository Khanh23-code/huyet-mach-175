using ClosedXML.Excel;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.Services;

namespace HuyetMach175.UnitTests.Donation;

public class DonorImportServiceTests
{
    [Fact]
    public async Task GenerateTemplateAsync_AlignsQ3ThroughQ6HeadersWithScreeningCatalog()
    {
        await using var db = TestDbContextFactory.Create();
        var campaign = new DonationCampaign
        {
            CampaignName = "Chiến dịch Mùa Xuân",
            LocationName = "BV 175",
            CampaignType = CampaignType.EVENT,
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 12),
            TargetDonations = 100,
            Status = CampaignStatus.APPROVED,
            CreatedBy = Guid.NewGuid(),
            Slots =
            [
                new DonationCampaignSlot
                {
                    StartTime = new TimeOnly(7, 30),
                    EndTime = new TimeOnly(9, 0),
                    Capacity = 20
                }
            ]
        };
        db.DonationCampaigns.Add(campaign);
        await db.SaveChangesAsync();

        var service = new DonorImportService(db);
        var (content, _) = await service.GenerateTemplateAsync(campaign.CampaignId);

        using var ms = new MemoryStream(content);
        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet("Danh sách đăng ký");

        Assert.Equal(SurveyQuestionCatalog.Questions[2].ExcelHeader, ws.Cell(4, 14).GetString()); // q3
        Assert.Equal(SurveyQuestionCatalog.Questions[3].ExcelHeader, ws.Cell(4, 15).GetString()); // q4
        Assert.Equal(SurveyQuestionCatalog.Questions[4].ExcelHeader, ws.Cell(4, 16).GetString()); // q5
        Assert.Equal(SurveyQuestionCatalog.Questions[5].ExcelHeader, ws.Cell(4, 17).GetString()); // q6

        Assert.Contains("12 tháng", ws.Cell(4, 14).GetString());
        Assert.Contains("sốt rét", ws.Cell(4, 14).GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("06 tháng", ws.Cell(4, 15).GetString());
        Assert.Contains("xăm mình", ws.Cell(4, 15).GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("14 ngày", ws.Cell(4, 16).GetString());
        Assert.Contains("cảm cúm", ws.Cell(4, 16).GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("07 ngày", ws.Cell(4, 17).GetString());
        Assert.Contains("kháng sinh", ws.Cell(4, 17).GetString(), StringComparison.OrdinalIgnoreCase);
    }
}
