namespace Dfo.Domain;

/// <summary>Allowed project statuses, stored and serialized as the exact display strings the frontend uses.</summary>
public static class ProjectStatuses
{
    public const string NewLaunch = "New Launch";
    public const string UnderConstruction = "Under Construction";
    public const string ReadyToMove = "Ready to Move";
    public const string Delivered = "Delivered";
    public static readonly string[] All = [NewLaunch, UnderConstruction, ReadyToMove, Delivered];
    public static bool IsValid(string? s) => s is not null && All.Contains(s);
}

public class Project
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";
    public string NameAr { get; set; } = "";
    public string Developer { get; set; } = "";
    public string Location { get; set; } = "";
    public string ExactAddress { get; set; } = "";
    public string CompoundArea { get; set; } = "";
    public string Status { get; set; } = ProjectStatuses.NewLaunch;
    public decimal StartingPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public string Summary { get; set; } = "";
    public string SummaryAr { get; set; } = "";
    public string Description { get; set; } = "";
    public string DescriptionAr { get; set; } = "";
    public string Image { get; set; } = "";
    public string DeliveryDate { get; set; } = "";
    public decimal TotalAreaAcres { get; set; }
    public bool Featured { get; set; }

    // Nested structures stored as JSON (same approach as Property.AmenitiesJson).
    public string DeveloperInfoJson { get; set; } = "{}";
    public string GalleryJson { get; set; } = "[]";
    public string UnitTypesJson { get; set; } = "[]";
    public string AmenitiesJson { get; set; } = "[]";
    public string PaymentPlansJson { get; set; } = "[]";

    // Master plan PDF lives on disk (Storage:PrivatePath/projects); only metadata is in the DB.
    public string? MasterPlanPath { get; set; }
    public string? MasterPlanFileName { get; set; }
    public long? MasterPlanSizeBytes { get; set; }
    public DateTime? MasterPlanUploadedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class ProjectInquiry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProjectId { get; set; }
    public string? UserId { get; set; }
    public string ProjectName { get; set; } = "";
    public string DeveloperName { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string InterestedUnitType { get; set; } = "";
    public string PreferredContactMethod { get; set; } = "phone";
    public string Message { get; set; } = "";
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
}
