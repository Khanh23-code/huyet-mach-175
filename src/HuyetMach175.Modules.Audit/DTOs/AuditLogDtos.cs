using System.Text.Json.Serialization;
using HuyetMach175.Api.Data.Enums;

namespace HuyetMach175.Modules.Audit.DTOs;

public class AuditPagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 0;
}

public class AuditLogFilterDto
{
    public string? TableName { get; set; }
    public ActionType? ActionType { get; set; }
    public Guid? PerformedBy { get; set; }
    public Guid? RecordId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class AuditLogDto
{
    [JsonPropertyName("logId")]
    public Guid LogId { get; set; }

    [JsonPropertyName("tableName")]
    public string TableName { get; set; } = string.Empty;

    [JsonPropertyName("recordId")]
    public Guid RecordId { get; set; }

    [JsonPropertyName("actionType")]
    public string ActionType { get; set; } = string.Empty;

    [JsonPropertyName("oldState")]
    public string? OldState { get; set; }

    [JsonPropertyName("newState")]
    public string NewState { get; set; } = "{}";

    [JsonPropertyName("performedBy")]
    public Guid? PerformedBy { get; set; }

    [JsonPropertyName("performedByName")]
    public string? PerformedByName { get; set; }

    [JsonPropertyName("performedByUsername")]
    public string? PerformedByUsername { get; set; }

    [JsonPropertyName("ipAddress")]
    public string? IpAddress { get; set; }

    [JsonPropertyName("changeReason")]
    public string? ChangeReason { get; set; }

    [JsonPropertyName("correlationId")]
    public string? CorrelationId { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; }
}

public class BagStatusLogFilterDto
{
    public string? Barcode { get; set; }
    public Guid? BagId { get; set; }
    public BagStatus? FromStatus { get; set; }
    public BagStatus? ToStatus { get; set; }
    public Guid? PerformedBy { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class BagStatusAuditLogDto
{
    [JsonPropertyName("logId")]
    public Guid LogId { get; set; }

    [JsonPropertyName("bagId")]
    public Guid BagId { get; set; }

    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [JsonPropertyName("bloodGroup")]
    public string BloodGroup { get; set; } = string.Empty;

    [JsonPropertyName("fromStatus")]
    public string FromStatus { get; set; } = string.Empty;

    [JsonPropertyName("toStatus")]
    public string ToStatus { get; set; } = string.Empty;

    [JsonPropertyName("performedById")]
    public Guid? PerformedById { get; set; }

    [JsonPropertyName("performedByName")]
    public string? PerformedByName { get; set; }

    [JsonPropertyName("auditLogId")]
    public Guid? AuditLogId { get; set; }

    [JsonPropertyName("notes")]
    public string? Notes { get; set; }

    [JsonPropertyName("reasonCode")]
    public string? ReasonCode { get; set; }

    [JsonPropertyName("temperature")]
    public decimal? Temperature { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; }
}
