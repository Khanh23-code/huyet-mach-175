using Microsoft.EntityFrameworkCore;
using HuyetMach175.Api.Data.Entities;

namespace HuyetMach175.Api.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<DonationCampaign> DonationCampaigns => Set<DonationCampaign>();
    public DbSet<DonationCampaignSlot> DonationCampaignSlots => Set<DonationCampaignSlot>();
    public DbSet<Donor> Donors => Set<Donor>();
    public DbSet<DonationAppointment> DonationAppointments => Set<DonationAppointment>();
    public DbSet<PreScreeningSurvey> PreScreeningSurveys => Set<PreScreeningSurvey>();
    public DbSet<DonationSession> DonationSessions => Set<DonationSession>();
    public DbSet<BagLot> BagLots => Set<BagLot>();
    public DbSet<TransportHandoverRecord> TransportHandoverRecords => Set<TransportHandoverRecord>();

    public DbSet<BloodComponentType> BloodComponentTypes => Set<BloodComponentType>();
    public DbSet<StorageLocation> StorageLocations => Set<StorageLocation>();
    public DbSet<StorageTemperatureLog> StorageTemperatureLogs => Set<StorageTemperatureLog>();
    public DbSet<ColdChainExcursionIncident> ColdChainExcursionIncidents => Set<ColdChainExcursionIncident>();
    public DbSet<BloodBag> BloodBags => Set<BloodBag>();
    public DbSet<BloodTestResult> BloodTestResults => Set<BloodTestResult>();
    public DbSet<BloodDisposalRecord> BloodDisposalRecords => Set<BloodDisposalRecord>();
    public DbSet<BloodDisposalItem> BloodDisposalItems => Set<BloodDisposalItem>();
    public DbSet<BloodBagStatusLog> BloodBagStatusLogs => Set<BloodBagStatusLog>();
    public DbSet<StockCountSession> StockCountSessions => Set<StockCountSession>();
    public DbSet<StockCountItem> StockCountItems => Set<StockCountItem>();
    public DbSet<ComponentPoolMapping> ComponentPoolMappings => Set<ComponentPoolMapping>();
    public DbSet<LabelPrintLog> LabelPrintLogs => Set<LabelPrintLog>();

    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<PatientBloodSample> PatientBloodSamples => Set<PatientBloodSample>();
    public DbSet<PatientImmunohematologyTest> PatientImmunohematologyTests => Set<PatientImmunohematologyTest>();
    public DbSet<CrossmatchTest> CrossmatchTests => Set<CrossmatchTest>();

    public DbSet<BloodRequest> BloodRequests => Set<BloodRequest>();
    public DbSet<BloodRequestItem> BloodRequestItems => Set<BloodRequestItem>();
    public DbSet<BloodAllocation> BloodAllocations => Set<BloodAllocation>();
    public DbSet<BloodHandoverSession> BloodHandoverSessions => Set<BloodHandoverSession>();
    public DbSet<BloodHandoverSessionItem> BloodHandoverSessionItems => Set<BloodHandoverSessionItem>();
    public DbSet<BloodReturnBatch> BloodReturnBatches => Set<BloodReturnBatch>();
    public DbSet<BloodReturn> BloodReturns => Set<BloodReturn>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
