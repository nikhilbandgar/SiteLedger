using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteLedger.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddEquipmentAndMachineryPhase5 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Equipments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipmentCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    MakeModel = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    RegistrationNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    OwnershipType = table.Column<int>(type: "integer", nullable: false),
                    RentalVendorId = table.Column<Guid>(type: "uuid", nullable: true),
                    RentalVendorName = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    PurchaseDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PurchaseCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    HourlyRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DailyRentalRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CurrentSiteId = table.Column<Guid>(type: "uuid", nullable: true),
                    CurrentMeterHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    LastServiceDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NextServiceDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NextServiceDueHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Equipments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Equipments_sites_CurrentSiteId",
                        column: x => x.CurrentSiteId,
                        principalTable: "sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentDeployments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeployedFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    DeployedTo = table.Column<DateOnly>(type: "date", nullable: true),
                    OperatorName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    DailyRateSnapshot = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RecordedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentDeployments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EquipmentDeployments_Equipments_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EquipmentDeployments_sites_SiteId",
                        column: x => x.SiteId,
                        principalTable: "sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentMaintenanceLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: true),
                    MaintenanceType = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ServiceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CompletedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    MeterHoursAtService = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    NextDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NextDueHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    WorkshopOrVendor = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    Cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Description = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentMaintenanceLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EquipmentMaintenanceLogs_Equipments_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EquipmentMaintenanceLogs_sites_SiteId",
                        column: x => x.SiteId,
                        principalTable: "sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentUsageLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    LogDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartMeterHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    EndMeterHours = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    RunningHours = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    IdleHours = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    FuelLiters = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    FuelRatePerLiter = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    FuelCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    UsageOrRentalCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    OperatorName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    WorkDescription = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RecordedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentUsageLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EquipmentUsageLogs_Equipments_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EquipmentUsageLogs_sites_SiteId",
                        column: x => x.SiteId,
                        principalTable: "sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentDeployments_CompanyId_EquipmentId_DeployedFrom",
                table: "EquipmentDeployments",
                columns: new[] { "CompanyId", "EquipmentId", "DeployedFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentDeployments_CompanyId_SiteId_DeployedTo",
                table: "EquipmentDeployments",
                columns: new[] { "CompanyId", "SiteId", "DeployedTo" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentDeployments_EquipmentId",
                table: "EquipmentDeployments",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentDeployments_SiteId",
                table: "EquipmentDeployments",
                column: "SiteId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentMaintenanceLogs_CompanyId_EquipmentId_ServiceDate",
                table: "EquipmentMaintenanceLogs",
                columns: new[] { "CompanyId", "EquipmentId", "ServiceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentMaintenanceLogs_CompanyId_Status",
                table: "EquipmentMaintenanceLogs",
                columns: new[] { "CompanyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentMaintenanceLogs_EquipmentId",
                table: "EquipmentMaintenanceLogs",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentMaintenanceLogs_SiteId",
                table: "EquipmentMaintenanceLogs",
                column: "SiteId");

            migrationBuilder.CreateIndex(
                name: "IX_Equipments_CompanyId_CurrentSiteId_Status",
                table: "Equipments",
                columns: new[] { "CompanyId", "CurrentSiteId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Equipments_CompanyId_EquipmentCode",
                table: "Equipments",
                columns: new[] { "CompanyId", "EquipmentCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Equipments_CurrentSiteId",
                table: "Equipments",
                column: "CurrentSiteId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUsageLogs_CompanyId_EquipmentId_LogDate",
                table: "EquipmentUsageLogs",
                columns: new[] { "CompanyId", "EquipmentId", "LogDate" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUsageLogs_CompanyId_SiteId_LogDate",
                table: "EquipmentUsageLogs",
                columns: new[] { "CompanyId", "SiteId", "LogDate" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUsageLogs_EquipmentId",
                table: "EquipmentUsageLogs",
                column: "EquipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUsageLogs_SiteId",
                table: "EquipmentUsageLogs",
                column: "SiteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EquipmentDeployments");

            migrationBuilder.DropTable(
                name: "EquipmentMaintenanceLogs");

            migrationBuilder.DropTable(
                name: "EquipmentUsageLogs");

            migrationBuilder.DropTable(
                name: "Equipments");
        }
    }
}
