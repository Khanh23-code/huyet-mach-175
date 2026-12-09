using ClosedXML.Excel;
using HuyetMach175.Api.Data.Entities;
using HuyetMach175.Api.Data.Enums;
using HuyetMach175.Modules.Donation.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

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

    [Fact]
    public async Task ImportDonorsAsync_RejectsIneligibleRowsPerRow_AndImportsValidRows()
    {
        await using var db = TestDbContextFactory.Create();
        var apptDate = new DateOnly(2026, 12, 15);
        var campaign = new DonationCampaign
        {
            CampaignName = "Import Test",
            LocationName = "BV 175",
            CampaignType = CampaignType.EVENT,
            StartDate = apptDate,
            EndDate = apptDate.AddDays(1),
            TargetDonations = 100,
            Status = CampaignStatus.APPROVED,
            CreatedBy = Guid.NewGuid(),
            Slots =
            [
                new DonationCampaignSlot
                {
                    StartTime = new TimeOnly(7, 30),
                    EndTime = new TimeOnly(9, 0),
                    Capacity = 50
                }
            ]
        };
        db.DonationCampaigns.Add(campaign);

        // Existing donor who donated 30 days before apptDate (< 84 days)
        db.Donors.Add(new Donor
        {
            CitizenId = "079099000003",
            FullName = "Tran Van Recent",
            DateOfBirth = new DateOnly(1995, 1, 1),
            Gender = "Nam",
            PhoneNumber = "0901110003",
            LastDonationDate = apptDate.AddDays(-30),
            TotalDonations = 1
        });
        await db.SaveChangesAsync();

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Danh sách đăng ký");
        // Row 5: under 18
        ws.Cell(5, 1).Value = 1;
        ws.Cell(5, 2).Value = "Nguyen Underage";
        ws.Cell(5, 3).Value = "079099000001";
        ws.Cell(5, 4).Value = "01/01/2010";
        ws.Cell(5, 5).Value = "Nam";
        ws.Cell(5, 6).Value = "0901110001";
        ws.Cell(5, 10).Value = "07:30 - 09:00";
        ws.Cell(5, 11).Value = "15/12/2026";

        // Row 6: over 60
        ws.Cell(6, 1).Value = 2;
        ws.Cell(6, 2).Value = "Le Senior";
        ws.Cell(6, 3).Value = "079099000002";
        ws.Cell(6, 4).Value = "01/01/1960";
        ws.Cell(6, 5).Value = "Nữ";
        ws.Cell(6, 6).Value = "0901110002";
        ws.Cell(6, 10).Value = "07:30 - 09:00";
        ws.Cell(6, 11).Value = "15/12/2026";

        // Row 7: existing donor < 84 days
        ws.Cell(7, 1).Value = 3;
        ws.Cell(7, 2).Value = "Tran Van Recent";
        ws.Cell(7, 3).Value = "079099000003";
        ws.Cell(7, 4).Value = "01/01/1995";
        ws.Cell(7, 5).Value = "Nam";
        ws.Cell(7, 6).Value = "0901110003";
        ws.Cell(7, 10).Value = "07:30 - 09:00";
        ws.Cell(7, 11).Value = "15/12/2026";

        // Row 8: valid donor
        ws.Cell(8, 1).Value = 4;
        ws.Cell(8, 2).Value = "Pham Hop Le";
        ws.Cell(8, 3).Value = "079099000004";
        ws.Cell(8, 4).Value = "01/01/1998";
        ws.Cell(8, 5).Value = "Nữ";
        ws.Cell(8, 6).Value = "0901110004";
        ws.Cell(8, 10).Value = "07:30 - 09:00";
        ws.Cell(8, 11).Value = "15/12/2026";

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;

        var formFile = new FormFile(ms, 0, ms.Length, "file", "import.xlsx");
        var service = new DonorImportService(db);

        var res = await service.ImportDonorsAsync(campaign.CampaignId, formFile);

        Assert.Equal(4, res.TotalRows);
        Assert.Equal(3, res.ErrorsCount);
        Assert.Equal(1, res.SuccessCount);
        Assert.Equal(1, res.CreatedDonorsCount);
        Assert.Equal(1, res.CreatedAppointmentsCount);
        Assert.Equal(1, await db.DonationAppointments.CountAsync());
        Assert.Contains(res.Errors, e => e.CitizenId == "079099000001" && e.ErrorMessage.Contains("18 - 60"));
        Assert.Contains(res.Errors, e => e.CitizenId == "079099000002" && e.ErrorMessage.Contains("18 - 60"));
        Assert.Contains(res.Errors, e => e.CitizenId == "079099000003" && e.ErrorMessage.Contains("84 ngày"));
    }

    [Theory]
    [InlineData(CampaignStatus.DRAFT)]
    [InlineData(CampaignStatus.PENDING_APPROVAL)]
    [InlineData(CampaignStatus.COMPLETED)]
    [InlineData(CampaignStatus.CANCELLED)]
    public async Task ImportDonorsAsync_Throws400_WhenCampaignNotApprovedOrInProgress(CampaignStatus status)
    {
        await using var db = TestDbContextFactory.Create();
        var campaign = new DonationCampaign
        {
            CampaignName = "Status Gate Test",
            LocationName = "BV 175",
            CampaignType = CampaignType.EVENT,
            StartDate = new DateOnly(2026, 12, 15),
            EndDate = new DateOnly(2026, 12, 16),
            TargetDonations = 50,
            Status = status,
            CreatedBy = Guid.NewGuid()
        };
        db.DonationCampaigns.Add(campaign);
        await db.SaveChangesAsync();

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Danh sách đăng ký");
        ws.Cell(5, 2).Value = "Test User";
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;

        var formFile = new FormFile(ms, 0, ms.Length, "file", "import.xlsx");
        var service = new DonorImportService(db);

        var ex = await Assert.ThrowsAsync<HuyetMach175.SharedKernel.Exceptions.HttpException>(() =>
            service.ImportDonorsAsync(campaign.CampaignId, formFile));

        Assert.Equal(StatusCodes.Status400BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task ImportDonorsAsync_RejectsInvalidPhoneRegexAndDuplicatePhonePerRow()
    {
        await using var db = TestDbContextFactory.Create();
        var apptDate = new DateOnly(2026, 12, 15);
        var campaign = new DonationCampaign
        {
            CampaignName = "Phone Validation Test",
            LocationName = "BV 175",
            CampaignType = CampaignType.EVENT,
            StartDate = apptDate,
            EndDate = apptDate.AddDays(1),
            TargetDonations = 100,
            Status = CampaignStatus.IN_PROGRESS,
            CreatedBy = Guid.NewGuid(),
            Slots =
            [
                new DonationCampaignSlot
                {
                    StartTime = new TimeOnly(7, 30),
                    EndTime = new TimeOnly(9, 0),
                    Capacity = 50
                }
            ]
        };
        db.DonationCampaigns.Add(campaign);

        // Existing donor in DB holding phone 0905555555
        db.Donors.Add(new Donor
        {
            CitizenId = "079077000099",
            FullName = "Existing Phone Owner",
            DateOfBirth = new DateOnly(1992, 5, 5),
            Gender = "Nam",
            PhoneNumber = "0905555555"
        });
        await db.SaveChangesAsync();

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Danh sách đăng ký");

        // Row 5: Invalid phone (11 digits / not matching ^0\d{9}$)
        ws.Cell(5, 1).Value = 1;
        ws.Cell(5, 2).Value = "Invalid Phone";
        ws.Cell(5, 3).Value = "079077000001";
        ws.Cell(5, 4).Value = "01/01/1995";
        ws.Cell(5, 5).Value = "Nam";
        ws.Cell(5, 6).Value = "09012345678";
        ws.Cell(5, 10).Value = "07:30 - 09:00";
        ws.Cell(5, 11).Value = "15/12/2026";

        // Row 6: Valid new donor with phone 0906666666
        ws.Cell(6, 1).Value = 2;
        ws.Cell(6, 2).Value = "Valid Donor";
        ws.Cell(6, 3).Value = "079077000002";
        ws.Cell(6, 4).Value = "01/01/1996";
        ws.Cell(6, 5).Value = "Nữ";
        ws.Cell(6, 6).Value = "0906666666";
        ws.Cell(6, 10).Value = "07:30 - 09:00";
        ws.Cell(6, 11).Value = "15/12/2026";

        // Row 7: Duplicate phone in Excel file (0906666666)
        ws.Cell(7, 1).Value = 3;
        ws.Cell(7, 2).Value = "Duplicate File Phone";
        ws.Cell(7, 3).Value = "079077000003";
        ws.Cell(7, 4).Value = "01/01/1997";
        ws.Cell(7, 5).Value = "Nam";
        ws.Cell(7, 6).Value = "0906666666";
        ws.Cell(7, 10).Value = "07:30 - 09:00";
        ws.Cell(7, 11).Value = "15/12/2026";

        // Row 8: Duplicate phone in DB (0905555555)
        ws.Cell(8, 1).Value = 4;
        ws.Cell(8, 2).Value = "Duplicate Db Phone";
        ws.Cell(8, 3).Value = "079077000004";
        ws.Cell(8, 4).Value = "01/01/1998";
        ws.Cell(8, 5).Value = "Nữ";
        ws.Cell(8, 6).Value = "0905555555";
        ws.Cell(8, 10).Value = "07:30 - 09:00";
        ws.Cell(8, 11).Value = "15/12/2026";

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;

        var formFile = new FormFile(ms, 0, ms.Length, "file", "import-phone.xlsx");
        var service = new DonorImportService(db);

        var res = await service.ImportDonorsAsync(campaign.CampaignId, formFile);

        Assert.Equal(4, res.TotalRows);
        Assert.Equal(1, res.SuccessCount);
        Assert.Equal(3, res.ErrorsCount);
        Assert.Contains(res.Errors, e => e.CitizenId == "079077000001");
        Assert.Contains(res.Errors, e => e.CitizenId == "079077000003" && e.ErrorMessage.Contains("Excel"));
        Assert.Contains(res.Errors, e => e.CitizenId == "079077000004" && e.ErrorMessage.Contains("hệ thống"));
    }
}
