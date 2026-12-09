namespace HuyetMach175.Modules.Donation.Services;

public sealed record SurveyQuestionDefinition(
    int Order,
    string Key,
    string ExcelHeader,
    string ScreenLabel,
    bool IsRisk,
    bool HardStopQualified = false);

public static class SurveyQuestionCatalog
{
    public static readonly IReadOnlyList<SurveyQuestionDefinition> Questions =
    [
        new(1, "q1_previous_donation",
            "1. Đã từng hiến máu chưa?",
            "Anh/chị đã từng hiến máu chưa?",
            IsRisk: false),
        new(2, "q2_chronic_diseases",
            "2. Bệnh mãn tính/nặng (tim mạch, huyết áp, tiểu đường, ung thư, gan, thận, máu...)?",
            "Anh/chị từng mắc các bệnh mãn tính hoặc nặng (Tim mạch, huyết áp, tiểu đường, ung thư, gan, thận, máu...)?",
            IsRisk: true),
        new(3, "q3_last_12_months",
            "3. Trong 12 tháng gần đây: Sốt rét, giang mai, lao, phẫu thuật, truyền máu, tiêm vắc-xin dại?",
            "Trong 12 tháng gần đây: Có mắc sốt rét, giang mai, lao, phẫu thuật, được truyền máu, hoặc tiêm vắc-xin phòng dại?",
            IsRisk: true),
        new(4, "q4_last_6_months",
            "4. Trong 06 tháng gần đây: Xăm mình, bấm lỗ tai/mũi, châm cứu, nội soi, tiếp xúc máu/sống chung viêm gan B?",
            "Trong 06 tháng gần đây: Có xăm mình, bấm lỗ tai/mũi, châm cứu, nội soi, tiếp xúc máu người khác, hoặc sống chung với người bị viêm gan B?",
            IsRisk: true),
        new(5, "q5_last_14_days",
            "5. Trong 14 ngày gần đây: Cảm cúm, sốt, ho, đau họng, tiêu chảy, mới khỏi bệnh?",
            "Trong 14 ngày gần đây: Có bị cảm cúm, sốt, ho, đau họng, tiêu chảy, hoặc mới khỏi bệnh?",
            IsRisk: true),
        new(6, "q6_last_7_days",
            "6. Trong 07 ngày gần đây: Dùng kháng sinh, kháng viêm, Aspirin, Corticoid hoặc tiêm vắc-xin?",
            "Trong 07 ngày gần đây: Có dùng thuốc kháng sinh, thuốc kháng viêm, Aspirin, Corticoid hoặc tiêm vắc-xin?",
            IsRisk: true),
        new(7, "q7_infectious_risk",
            "7. Xét nghiệm HIV, Viêm gan B/C (+) hoặc quan hệ không an toàn, tiêm chích ma túy?",
            "Anh/chị có xét nghiệm HIV, Viêm gan B/C dương tính hoặc có hành vi quan hệ tình dục không an toàn, tiêm chích ma túy?",
            IsRisk: true,
            HardStopQualified: true),
        new(8, "q8_unexplained_symptoms",
            "8. Sụt cân nhanh không rõ nguyên nhân, nổi hạch kéo dài, xuất huyết bất thường?",
            "Gần đây có bị sụt cân nhanh không rõ nguyên nhân, nổi hạch kéo dài, xuất huyết bất thường?",
            IsRisk: true),
        new(9, "q9_female_specific",
            "9. (Nữ) Đang mang thai, nuôi con dưới 12 tháng tuổi hoặc đang kỳ kinh nguyệt?",
            "(Dành riêng cho Nữ) Hiện có đang mang thai, nuôi con dưới 12 tháng tuổi, hoặc đang trong kỳ kinh nguyệt?",
            IsRisk: true,
            HardStopQualified: true)
    ];

    public static readonly string[] Keys = Questions.Select(q => q.Key).ToArray();
}
