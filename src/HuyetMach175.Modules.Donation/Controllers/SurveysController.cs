using HuyetMach175.Modules.Donation.DTOs.Common;
using HuyetMach175.Modules.Donation.DTOs.Surveys;
using HuyetMach175.Modules.Donation.Services;
using HuyetMach175.SharedKernel.Authorization;
using HuyetMach175.SharedKernel.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HuyetMach175.Modules.Donation.Controllers;

[ApiController]
[Route("api/surveys")]
[Authorize]
[Tags("Donation.Surveys")]
public class SurveysController : ControllerBase
{
    private readonly ISurveysService _surveysService;

    public SurveysController(ISurveysService surveysService)
    {
        _surveysService = surveysService;
    }

    [HttpGet("queue")]
    [HasPermission("SCREENING_VIEW")]
    [EndpointSummary("Lấy danh sách hàng chờ khám sàng lọc trong ngày")]
    [EndpointDescription(
        "Lấy danh sách các lịch hẹn đã tiếp nhận (`CHECKED_IN`) trong ngày kèm trạng thái khám sàng lọc tương ứng để hiển thị cột hàng chờ trên giao diện Bác sĩ.\n\n" +
        "**Quy tắc nghiệp vụ:**\n" +
        "- Nếu không truyền `date`, hệ thống mặc định lấy ngày hiện tại.\n" +
        "- Khi lọc `screeningStatus = PENDING`, hệ thống bao gồm cả các lịch hẹn đã `CHECKED_IN` nhưng chưa điền bảng hỏi trực tuyến (ví dụ khách vãng lai Walk-in) và các lịch hẹn đã điền bảng hỏi đang chờ Bác sĩ khám.\n" +
        "- Danh sách được sắp xếp theo thứ tự thời gian Check-in tăng dần (FIFO - người đến trước được khám trước).\n" +
        "- Hỗ trợ tìm kiếm nhanh (`search`) theo họ tên, CCCD, số điện thoại hoặc mã QR.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **SCREENING_VIEW** (các vai trò như CLIN, DON, MGT, BBNK).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về danh sách hàng chờ khám sàng lọc phân trang.\n" +
        "- 400 BadRequest: Tham số phân trang không hợp lệ.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền truy cập SCREENING_VIEW.")]
    [ProducesResponseType(typeof(PagedResult<SurveyQueueItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetScreeningQueue([FromQuery] SurveyQueueFilterDto filter)
    {
        var result = await _surveysService.GetScreeningQueueAsync(filter);
        return Ok(result);
    }

    [HttpGet("appointment/{appointmentId:guid}")]
    [HasPermission("SURVEY_VIEW,SCREENING_VIEW")]
    [EndpointSummary("Xem chi tiết hồ sơ sàng lọc và bảng hỏi theo mã lịch hẹn")]
    [EndpointDescription(
        "Trả về toàn bộ hồ sơ sàng lọc khi Bác sĩ bấm vào một người hiến trong hàng chờ, bao gồm:\n" +
        "- **Thông tin tóm tắt Người hiến (`donor`):** Họ tên, mã người hiến (`donorCode`), CCCD, ngày sinh, tuổi, giới tính, nhóm máu, số lần hiến, ngày hiến gần nhất và trạng thái đủ 84 ngày (`isEligible84Days`).\n" +
        "- **Phần 1 (Bảng hỏi trực tuyến):** Nội dung câu trả lời JSON (`surveyAnswers`), điểm nguy cơ (`riskScore`), cờ cảnh báo (`hasRisk`), thời điểm nộp (`surveySubmittedAt`).\n" +
        "- **Phần 2 (Chỉ số sinh tồn & lâm sàng):** Cân nặng, huyết áp tâm thu/tâm trương, mạch, nồng độ Hemoglobin, thân nhiệt, kết quả test nhanh HBsAg và ghi chú lâm sàng.\n" +
        "- **Phần 3 (Kết luận sàng lọc):** Bác sĩ khám, trạng thái sàng lọc (`PENDING`, `QUALIFIED`, `DEFERRED`, `UNQUALIFIED`), lý do tạm hoãn/từ chối, thể tích máu chỉ định (`targetVolumeMl`) và thời điểm khám.\n\n" +
        "**Lưu ý:** Nếu người hiến đã `CHECKED_IN` nhưng chưa khai bảng hỏi trực tuyến (chưa có bản ghi trong bảng `pre_screening_surveys`), API vẫn trả về `200 OK` với thông tin người hiến và trạng thái sàng lọc mặc định `PENDING` để Bác sĩ có thể nhập trực tiếp trên form khám.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **SURVEY_VIEW** (các vai trò như CLIN, DON, MGT).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Trả về chi tiết hồ sơ sàng lọc của lịch hẹn.\n" +
        "- 400 BadRequest: ID lịch hẹn không hợp lệ (không đúng định dạng UUID hoặc rỗng).\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền truy cập SURVEY_VIEW.\n" +
        "- 404 NotFound: Không tìm thấy lịch hẹn với ID chỉ định.")]
    [ProducesResponseType(typeof(SurveyDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSurveyByAppointmentId([FromRoute] Guid appointmentId)
    {
        var result = await _surveysService.GetSurveyByAppointmentIdAsync(appointmentId);
        return Ok(result);
    }

    [HttpPost("online")]
    [HasPermission("SURVEY_EDIT")]
    [EndpointSummary("Nộp bảng hỏi tiền sử sức khỏe trực tuyến")]
    [EndpointDescription(
        "Người hiến máu nộp kết quả bảng hỏi tiền sử sức khỏe trực tuyến tại nhà qua ứng dụng Mobile (hoặc nhân viên hỗ trợ nhập tại quầy tiếp đón).\n\n" +
        "**Quy tắc nghiệp vụ:**\n" +
        "- Kiểm tra lịch hẹn (`appointmentId`) tồn tại, chưa bị hủy và chưa quá hạn khám.\n" +
        "- Duyệt qua các câu trả lời trong `surveyAnswers` (các câu từ q2 đến q9).\n" +
        "- Nếu có bất kỳ câu nào là `true` -> Hệ thống tự động tính điểm `riskScore` tương ứng và gắn cờ cảnh báo `hasRisk = true`.\n" +
        "- Nếu tất cả đều `false` -> `riskScore = 0`, `hasRisk = false`.\n" +
        "- Lưu vào bảng `pre_screening_surveys`, cập nhật `survey_submitted_at = CURRENT_TIMESTAMP`, giữ nguyên `screening_status = PENDING`.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **SURVEY_EDIT**.\n\n" +
        "**Mẫu Request Body:**\n" +
        "```json\n" +
        "{\n" +
        "  \"appointmentId\": \"3fa85f64-5717-4562-b3fc-2c963f66afa6\",\n" +
        "  \"surveyAnswers\": {\n" +
        "    \"q1_previous_donation\": true,\n" +
        "    \"q2_chronic_diseases\": false,\n" +
        "    \"q3_last_12_months\": false,\n" +
        "    \"q4_last_6_months\": false,\n" +
        "    \"q5_last_14_days\": false,\n" +
        "    \"q6_last_7_days\": false,\n" +
        "    \"q7_infectious_risk\": false,\n" +
        "    \"q8_unexplained_symptoms\": false,\n" +
        "    \"q9_female_specific\": false\n" +
        "  }\n" +
        "}\n" +
        "```\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Nộp bảng khảo sát thành công.\n" +
        "- 400 BadRequest: Dữ liệu không hợp lệ, lịch hẹn bị hủy/quá hạn hoặc đã hoàn tất khám sàng lọc.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền SURVEY_EDIT.\n" +
        "- 404 NotFound: Không tìm thấy lịch hẹn.")]
    [ProducesResponseType(typeof(SubmitOnlineSurveyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitOnlineSurvey([FromBody] SubmitOnlineSurveyRequest request)
    {
        var result = await _surveysService.SubmitOnlineSurveyAsync(request);
        return Ok(result);
    }

    [HttpPut("appointment/{appointmentId:guid}/rapid-test")]
    [HasPermission("SCREENING_EDIT")]
    [EndpointSummary("Nhập chỉ số sinh hiệu và kết quả test nhanh sàng lọc (KTV / Bác sĩ)")]
    [EndpointDescription(
        "Ghi nhận chỉ số sinh tồn (cân nặng, huyết áp, mạch, thân nhiệt), Hemoglobin, nhóm máu sơ bộ và kết quả test nhanh HBsAg trước khi Bác sĩ kết luận.\n\n" +
        "**Quy tắc nghiệp vụ:**\n" +
        "- Giữ nguyên trạng thái sàng lọc là `PENDING` để Bác sĩ (`SCREENING_APPROVE`) thẩm định và đưa ra kết luận cuối cùng.\n" +
        "- Ghi nhận `rapidTestTechnicianId` và `rapidTestedAt`.\n" +
        "- Nếu `rapidHbsAgNegative == false` (HBsAg dương tính), hệ thống tự động gắn cờ **Cấm hiến vĩnh viễn** trên hồ sơ người hiến theo TT 26/2013/TT-BYT.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **SCREENING_EDIT** (`PHLEBOTOMIST`, `SCREENING_DOCTOR`).")]
    [ProducesResponseType(typeof(SurveyDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRapidTest(
        [FromRoute] Guid appointmentId,
        [FromBody] UpdateRapidTestRequest request)
    {
        var technicianId = User.GetUserId();
        var result = await _surveysService.UpdateRapidTestAsync(appointmentId, request, technicianId);
        return Ok(result);
    }

    [HttpPut("appointment/{appointmentId:guid}/clinical")]
    [HasPermission("SCREENING_APPROVE")]
    [EndpointSummary("Cập nhật kết quả khám lâm sàng và kết luận sàng lọc")]
    [EndpointDescription(
        "Bác sĩ ghi nhận các chỉ số sinh tồn và đưa ra kết luận sàng lọc cuối cùng (Đạt tiêu chuẩn, Tạm hoãn hoặc Không đạt). Hỗ trợ truyền kèm surveyAnswers nếu là khách vãng lai chưa làm khảo sát online trước đó.\n\n" +
        "**Quy tắc nghiệp vụ:**\n" +
        "- Lấy doctorId từ JWT Token và cập nhật screenedAt = CURRENT_TIMESTAMP.\n" +
        "- Cập nhật các chỉ số sinh tồn và kết luận vào bảng pre_screening_surveys. Nếu có surveyAnswers, tự động tính toán hasRisk, riskScore và lưu đồng thời.\n" +
        "- Nếu screeningStatus == QUALIFIED: Bắt buộc test nhanh HBsAg âm tính và phải chỉ định thể tích máu (targetVolumeMl). Hệ thống tự động tạo mới/cập nhật bản ghi trong donation_sessions với trạng thái WAITING_COLLECTION để chuyển sang phòng lấy máu.\n" +
        "- Nếu screeningStatus != QUALIFIED: Bắt buộc nhập lý do (deferralReason), đóng quy trình khám và không tạo phiên hiến máu trong donation_sessions.\n\n" +
        "**Yêu cầu quyền truy cập:** Bearer Token với quyền **SCREENING_APPROVE** (vai trò Bác sĩ Khám sàng lọc).\n\n" +
        "**HTTP Response:**\n" +
        "- 200 OK: Cập nhật kết quả khám lâm sàng thành công.\n" +
        "- 400 BadRequest: Dữ liệu không hợp lệ, người hiến chưa check-in hoặc vi phạm an toàn y tế.\n" +
        "- 401 Unauthorized: Chưa đăng nhập hoặc token không hợp lệ.\n" +
        "- 403 Forbidden: Không có quyền SCREENING_APPROVE.\n" +
        "- 404 NotFound: Không tìm thấy lịch hẹn.")]
    [ProducesResponseType(typeof(ClinicalScreeningResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateClinicalScreening(
        [FromRoute] Guid appointmentId,
        [FromBody] UpdateClinicalScreeningRequest request)
    {
        var doctorId = User.GetUserId();
        var result = await _surveysService.UpdateClinicalScreeningAsync(appointmentId, request, doctorId);
        return Ok(result);
    }
}