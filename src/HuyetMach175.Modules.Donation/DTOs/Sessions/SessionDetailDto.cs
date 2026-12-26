using System.Text.Json.Serialization;

namespace HuyetMach175.Modules.Donation.DTOs.Sessions;

public class SessionDetailDto
{
    [JsonPropertyName("sessionId")]
    public Guid SessionId { get; set; }

    [JsonPropertyName("appointmentId")]
    public Guid AppointmentId { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("targetVolumeMl")]
    public string TargetVolumeMl { get; set; } = string.Empty;

    [JsonPropertyName("actualVolumeMl")]
    public int? ActualVolumeMl { get; set; }

    [JsonPropertyName("collectionIncident")]
    public string? CollectionIncident { get; set; }

    [JsonPropertyName("phlebotomistId")]
    public Guid? PhlebotomistId { get; set; }

    [JsonPropertyName("phlebotomistName")]
    public string? PhlebotomistName { get; set; }

    [JsonPropertyName("completedAt")]
    public DateTime? CompletedAt { get; set; }

    [JsonPropertyName("needleInAt")]
    public DateTime? NeedleInAt { get; set; }

    [JsonPropertyName("needleOutAt")]
    public DateTime? NeedleOutAt { get; set; }

    [JsonPropertyName("collectionDurationSeconds")]
    public int? CollectionDurationSeconds { get; set; }

    [JsonPropertyName("isSlowCollectionWarning")]
    public bool IsSlowCollectionWarning { get; set; }

    [JsonPropertyName("sampleTubeVerified")]
    public bool SampleTubeVerified { get; set; }

    [JsonPropertyName("sampleTubeVerifiedAt")]
    public DateTime? SampleTubeVerifiedAt { get; set; }

    [JsonPropertyName("postDonationReactionSeverity")]
    public string? PostDonationReactionSeverity { get; set; }

    [JsonPropertyName("postDonationReaction")]
    public string? PostDonationReaction { get; set; }

    [JsonPropertyName("restConfirmedAt")]
    public DateTime? RestConfirmedAt { get; set; }

    [JsonPropertyName("restConfirmedByName")]
    public string? RestConfirmedByName { get; set; }

    [JsonPropertyName("certificateIssuedAt")]
    public DateTime? CertificateIssuedAt { get; set; }

    [JsonPropertyName("transportHandoverId")]
    public Guid? TransportHandoverId { get; set; }

    [JsonPropertyName("transportHandoverCode")]
    public string? TransportHandoverCode { get; set; }

    [JsonPropertyName("campaignName")]
    public string? CampaignName { get; set; }

    [JsonPropertyName("bloodBagBarcode")]
    public string? BloodBagBarcode { get; set; }

    [JsonPropertyName("bloodBag")]
    public SessionBloodBagDto? BloodBag { get; set; }

    [JsonPropertyName("donor")]
    public SessionDonorDto Donor { get; set; } = new();

    [JsonPropertyName("screeningSummary")]
    public SessionScreeningSummaryDto ScreeningSummary { get; set; } = new();
}

public class SessionDonorDto
{
    [JsonPropertyName("donorId")]
    public Guid DonorId { get; set; }

    [JsonPropertyName("donorCode")]
    public string DonorCode { get; set; } = string.Empty;

    [JsonPropertyName("fullName")]
    public string FullName { get; set; } = string.Empty;

    [JsonPropertyName("citizenId")]
    public string CitizenId { get; set; } = string.Empty;

    [JsonPropertyName("gender")]
    public string Gender { get; set; } = string.Empty;

    [JsonPropertyName("bloodType")]
    public string? BloodType { get; set; }

    [JsonPropertyName("rhFactor")]
    public string? RhFactor { get; set; }
}

public class SessionScreeningSummaryDto
{
    [JsonPropertyName("weightKg")]
    public decimal? WeightKg { get; set; }

    [JsonPropertyName("bloodPressure")]
    public string? BloodPressure { get; set; }

    [JsonPropertyName("pulse")]
    public int? Pulse { get; set; }

    [JsonPropertyName("hemoglobinLevel")]
    public decimal? HemoglobinLevel { get; set; }

    [JsonPropertyName("clinicalNotes")]
    public string? ClinicalNotes { get; set; }

    [JsonPropertyName("doctorName")]
    public string? DoctorName { get; set; }

    [JsonPropertyName("screenedAt")]
    public DateTime? ScreenedAt { get; set; }
}

public class SessionBloodBagDto
{
    [JsonPropertyName("bagId")] public Guid BagId { get; set; }
    [JsonPropertyName("barcode")] public string Barcode { get; set; } = string.Empty;
    [JsonPropertyName("bloodGroup")] public string BloodGroup { get; set; } = string.Empty;
    [JsonPropertyName("volumeMl")] public int VolumeMl { get; set; }
    [JsonPropertyName("collectedAt")] public DateTime CollectedAt { get; set; }
    [JsonPropertyName("expiredAt")] public DateTime ExpiredAt { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("bagLotId")] public Guid? BagLotId { get; set; }
    [JsonPropertyName("bagLotNumber")] public string? BagLotNumber { get; set; }
    [JsonPropertyName("bagType")] public string? BagType { get; set; }
    [JsonPropertyName("anticoagulantType")] public string? AnticoagulantType { get; set; }
}